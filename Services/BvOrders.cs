using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>
/// Orders tussen de eigen BV's (voorstel "Orders tussen MDE en MPR, stap 1", besluiten Peter 19-12-2026):
///   - een inkooporder bij een leverancier die zelf een BV is (Relations.Werkmaatschappij) wordt bij Besteld vanzelf een
///     verkooporder bij die BV: klant = de BV van de inkooporder, PO klant = "PO-nnn", dezelfde artikelen en aantallen,
///     gevraagde datum = de afgesproken leverdatum van de inkoopregel, prijs uit de prijsafspraak (Prijsafspraken);
///   - wie het recht Verkoop heeft krijgt een melding in de bel en zet per regel de toegezegde datum;
///   - die datum komt op de inkoopregel (IVerkoopOrderRepository.ZetToegezegdAsync) en de besteller krijgt een melding;
///   - na het doorzetten wijzigt de bestelling alleen nog via de leverende BV (Bestellingen zet de regels op slot).
/// Zonder VerkoopOrdersMpr_MariaDB.sql gebeurt er niets.
/// </summary>
public class BvOrders
{
    public const string MeldingNieuw = "verkooporder", MeldingDatum = "levertoezegging";

    private readonly string? _cs;
    private readonly IVerkoopOrderRepository _orders;
    private readonly Prijsafspraken _prijzen;
    private readonly IMeldingRepository _meldingen;
    private readonly ILogger<BvOrders> _log;

    public BvOrders(IConfiguration config, IVerkoopOrderRepository orders, Prijsafspraken prijzen, IMeldingRepository meldingen, ILogger<BvOrders> log)
    {
        _cs = config.GetConnectionString("MDE");
        _orders = orders;
        _prijzen = prijzen;
        _meldingen = meldingen;
        _log = log;
    }

    private bool Database => !string.IsNullOrWhiteSpace(_cs) && !_cs!.Contains("REPLACE_");

    private async Task<MySqlConnection> OpenAsync()
    {
        var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        return cn;
    }

    /// <summary>De kop van een inkooporder: leverancier, of die een eigen BV is, de BV die bestelt en de besteller.</summary>
    public record InkoopKop(int OrderId, int LeverancierId, string Leverancier, bool LeverancierIsBv, int BvId, string Bv, int? BesteldDoor);

    public async Task<InkoopKop?> KopAsync(int inkoopOrderId)
    {
        if (!Database) return null;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT o.`Order-id`, COALESCE(o.`Supplier`, 0), COALESCE(l.`name`, ''), COALESCE(l.`Werkmaatschappij`, 0) <> 0, " +
            "       COALESCE(o.`BvID`, 5254), COALESCE(b.`name`, ''), o.`Created by` " +
            "  FROM `Orders` o LEFT JOIN `Relations` l ON l.`id_supplier` = o.`Supplier` " +
            "  LEFT JOIN `Relations` b ON b.`id_supplier` = COALESCE(o.`BvID`, 5254) " +
            " WHERE o.`Order-id` = @id", cn);
        cmd.Parameters.AddWithValue("@id", inkoopOrderId);
        try
        {
            await using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync()) return null;
            return new InkoopKop(r.GetInt32(0), Convert.ToInt32(r.GetValue(1)), r.GetString(2).Trim(), Convert.ToInt64(r.GetValue(3)) != 0,
                                 Convert.ToInt32(r.GetValue(4)), r.GetString(5).Trim(), r.IsDBNull(6) ? null : Convert.ToInt32(r.GetValue(6)));
        }
        catch (MySqlException) { return null; }     // bv. kolom BvID ontbreekt nog
    }

    /// <summary>
    /// Is deze inkooporder een bestelling bij een eigen BV, dan maakt dit er (eenmalig) een verkooporder van bij die BV.
    /// Geeft de verkooporder (ook als hij er al was), of null als het geen bestelling bij een eigen BV is of het script
    /// nog niet gedraaid is. Een fout gaat als uitzondering terug, zodat Bestellingen hem kan melden.
    /// </summary>
    public async Task<VerkoopOrder?> DoorzettenAsync(int inkoopOrderId, int? door)
    {
        if (!await _orders.MprAanwezigAsync()) return null;
        var kop = await KopAsync(inkoopOrderId);
        if (kop is null || !kop.LeverancierIsBv || kop.LeverancierId == kop.BvId) return null;
        if (await _orders.VanInkoopAsync(inkoopOrderId) is { } al) return al;

        // de regels van de inkooporder
        var regels = new List<(int Id, decimal Aantal, string Code, string Oms, int? ArtikelId, DateOnly? Datum)>();
        await using (var cn = await OpenAsync())
        await using (var cmd = new MySqlCommand(
            "SELECT `Orderitem-id`, COALESCE(`Quantity ordered`, 0), COALESCE(`Partnumber`, ''), COALESCE(`Description`, ''), " +
            "       `MDE_ID`, `Agreed date of delivery` " +
            "  FROM `Orderitems` WHERE `Order-id` = @id AND COALESCE(`ToBeDeleted`, 0) = 0 AND COALESCE(`Quantity ordered`, 0) <> 0 " +
            " ORDER BY `Orderitem-id`", cn))
        {
            cmd.Parameters.AddWithValue("@id", inkoopOrderId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                regels.Add((r.GetInt32(0), Convert.ToDecimal(r.GetValue(1)), r.GetString(2).Trim(), r.GetString(3).Trim(),
                            r.IsDBNull(4) ? null : Convert.ToInt32(r.GetValue(4)),
                            r.IsDBNull(5) ? null : DateOnly.FromDateTime(Convert.ToDateTime(r.GetValue(5)))));
        }
        if (regels.Count == 0) return null;

        var vroegste = regels.Where(x => x.Datum is not null).Select(x => x.Datum).Min();
        var vo = new VerkoopOrder
        {
            KlantId = kop.BvId, Klant = kop.Bv, BvId = kop.LeverancierId, PoKlant = $"PO-{inkoopOrderId}",
            Omschrijving = $"Bestelling PO-{inkoopOrderId} van {kop.Bv}", Leverdatum = vroegste, InkoopOrderId = inkoopOrderId,
        };
        var voId = await _orders.NieuwAsync(vo, door);
        await _orders.ZetInkoopOrderAsync(voId, inkoopOrderId);

        // prijs uit de prijsafspraak van de leverende BV met de bestellende (anders de berekende prijs voor die klant)
        var prijzen = new Dictionary<int, KlantPrijs>();
        var artikelen = regels.Where(x => x.ArtikelId is not null).Select(x => x.ArtikelId!.Value).ToList();
        if (artikelen.Count > 0 && _prijzen.Beschikbaar)
            try { prijzen = await _prijzen.PrijzenVoorKlantAsync(kop.BvId, artikelen); }
            catch (Exception ex) { _log.LogWarning(ex, "Prijzen voor PO-{Id} niet gelezen", inkoopOrderId); }

        var volgorde = 0;
        var zonderAfspraak = 0;
        foreach (var x in regels)
        {
            KlantPrijs? p = x.ArtikelId is int a && prijzen.TryGetValue(a, out var kp) ? kp : null;
            if (x.ArtikelId is not null && p?.Bron != KlantPrijsBron.Afspraak) zonderAfspraak++;
            await _orders.BewaarRegelAsync(new VerkoopOrderRegel
            {
                OrderId = voId, Volgorde = ++volgorde, ArtikelId = x.ArtikelId, Code = x.Code, Omschrijving = x.Oms, Aantal = x.Aantal,
                Inkoopprijs = p?.Kost, Verkoopprijs = p?.Prijs, GevraagdOp = x.Datum, OrderitemId = x.Id,
                Herkomst = x.ArtikelId is null ? VerkoopOrderStatus.HerkomstDienst : VerkoopOrderStatus.HerkomstVoorraad,
            });
        }

        var nieuw = await _orders.GetAsync(voId);
        _log.LogInformation("PO-{Po} ({Bv}) doorgezet naar {Lev} als {Vo}", inkoopOrderId, kop.Bv, kop.Leverancier, nieuw?.Ordernummer);

        // melding voor wie verkooporders doet (recht Verkoop)
        try
        {
            var tekst = $"Nieuwe order van {kop.Bv}: {nieuw?.Ordernummer} (PO-{inkoopOrderId}), {regels.Count} regel{(regels.Count == 1 ? "" : "s")}. Zet per regel de toegezegde leverdatum."
                        + (zonderAfspraak > 0 ? $" Let op: {zonderAfspraak} artikel{(zonderAfspraak == 1 ? "" : "en")} zonder prijsafspraak." : "");
            foreach (var wie in await _meldingen.WerknemersMetRechtAsync("Verkoop"))
                if (wie != door) await _meldingen.MaakAsync(wie, MeldingNieuw, voId, tekst);
        }
        catch (Exception ex) { _log.LogWarning(ex, "Melding nieuwe order {Vo} niet gemaakt", voId); }
        return nieuw;
    }

    /// <summary>De verkooporder die uit deze inkooporder gemaakt is, of null (ook zonder het script).</summary>
    public Task<VerkoopOrder?> VanInkoopAsync(int inkoopOrderId) => _orders.VanInkoopAsync(inkoopOrderId);

    /// <summary>
    /// De besteller van de inkooporder hoort dat de leverende BV een datum heeft toegezegd of verschoven, of een aantal
    /// heeft gewijzigd of geannuleerd. Niets als de order niet uit een inkooporder komt.
    /// </summary>
    public async Task MeldBestellerAsync(VerkoopOrder vo, string tekst, int? door)
    {
        if (vo.InkoopOrderId is not int po) return;
        try
        {
            var kop = await KopAsync(po);
            if (kop?.BesteldDoor is int wie && wie != door)
                await _meldingen.MaakAsync(wie, MeldingDatum, po, $"PO-{po} ({vo.Ordernummer} bij {kop.Leverancier}): {tekst}");
        }
        catch (Exception ex) { _log.LogWarning(ex, "Melding aan besteller van PO-{Po} niet gemaakt", po); }
    }
}
