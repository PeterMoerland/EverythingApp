using MySqlConnector;
using EverythingApp.Models;

namespace EverythingApp.Services;

public interface IOrderBatchRepository
{
    bool Beschikbaar { get; }

    /// <summary>De batch, eventueel gefilterd op leverancier en/of werkorder.</summary>
    Task<List<OrderBatchRegel>> GetRegelsAsync(int? leverancierId, int? orderId);

    /// <summary>Het artikel zoals de scanner het nodig heeft, of null als het niet bestaat.</summary>
    Task<ScanArtikel?> GetScanArtikelAsync(int artikelId);

    /// <summary>
    /// Zet een artikel in de batch. Een samenstelling wordt — net als in Access —
    /// uiteengelegd in zijn onderdelen, elk met zijn eigen voorkeursleverancier.
    /// Geeft terug hoeveel regels er zijn toegevoegd.
    /// </summary>
    Task<int> VoegToeAsync(int artikelId, int aantal, int orderId, int? doorWerknemerId,
                           bool viaScanner, string opmerking);

    Task ZetAantalAsync(int orderBatchId, int aantal);
    Task ZetOpmerkingAsync(int orderBatchId, string opmerking);
    /// <summary>Een regel op een andere werkorder zetten (verzoek Stein 26-11-2026).</summary>
    Task ZetWerkorderAsync(int orderBatchId, int orderId);
    Task VerwijderAsync(int orderBatchId);
    Task VerwijderAsync(IEnumerable<int> orderBatchIds);

    /// <summary>
    /// Regels zonder leverancier de voorkeursleverancier geven die het artikel nu heeft (de leverancier wordt bij het
    /// toevoegen vastgelegd; een leverancier die later bij het artikel komt, kwam er tot 22-12-2026 nooit bij; melding
    /// Peter). Geeft het aantal aangevulde regels.
    /// </summary>
    Task<int> VulLeveranciersAanAsync() => Task.FromResult(0);

    /// <summary>De leveranciers van deze artikelen (ArtikelSupplier), per artikel, de voorkeur eerst (keuzelijst in de batch).</summary>
    Task<Dictionary<int, List<BatchLeverancier>>> LeveranciersVanAsync(IEnumerable<int> artikelIds)
        => Task.FromResult(new Dictionary<int, List<BatchLeverancier>>());

    /// <summary>
    /// Een regel een andere leverancier geven. Staat hetzelfde artikel voor die leverancier en werkorder al in de batch,
    /// dan gaan de twee samen: het aantal komt erbij, de opmerkingen worden samengevoegd en deze regel vervalt (wens
    /// Peter 22-12-2026). Geeft het id van de regel die overblijft.
    /// </summary>
    Task<int> ZetLeverancierAsync(int orderBatchId, int? leverancierId) => Task.FromResult(orderBatchId);

    /// <summary>Maakdeel, materiaal en bewerkingen van een artikel (venster Leverancier toevoegen, wens Peter 22-12-2026).</summary>
    Task<BatchArtikelInfo?> ArtikelInfoAsync(int artikelId) => Task.FromResult<BatchArtikelInfo?>(null);

    /// <summary>
    /// De voorraadorders (VoorraadOrders) waarop ingekocht mag worden, met de BV van hun project; de voorraadorder uit
    /// General_settings eerst, dan de standaard. Hierop komt bij een inkooporder wat door het afronden op hele
    /// verpakkingen te veel besteld wordt (OrderBatchBestellen, wens Peter 23-12-2026).
    /// </summary>
    Task<List<VoorraadWerkorder>> VoorraadWerkordersAsync() => Task.FromResult(new List<VoorraadWerkorder>());
}

/// <summary>Een voorraadorder als werkorder: de BV van zijn project (0 = onbekend) en de naam uit VoorraadOrders.</summary>
public record VoorraadWerkorder(int WerkorderId, int Bv, string Naam);

/// <summary>Wat het venster Leverancier toevoegen over het artikel laat zien.</summary>
public record BatchArtikelInfo(bool Maakdeel, string Materiaal, string Bewerkingen, double? PlaatdikteMm);

/// <summary>Een leverancier van een artikel, voor de keuzelijst in de orderbatch.</summary>
public record BatchLeverancier(int LeverancierId, string Naam, decimal StuksPerVe, decimal PrijsPerStuk, bool Voorkeur);

/// <summary>Doet niets — demo-modus zonder live database.</summary>
public class GeenOrderBatchRepository : IOrderBatchRepository
{
    public bool Beschikbaar => false;
    public Task<List<OrderBatchRegel>> GetRegelsAsync(int? leverancierId, int? orderId)
        => Task.FromResult(new List<OrderBatchRegel>());
    public Task<ScanArtikel?> GetScanArtikelAsync(int artikelId) => Task.FromResult<ScanArtikel?>(null);
    public Task<int> VoegToeAsync(int artikelId, int aantal, int orderId, int? doorWerknemerId,
                                  bool viaScanner, string opmerking) => Task.FromResult(0);
    public Task ZetAantalAsync(int orderBatchId, int aantal) => Task.CompletedTask;
    public Task ZetOpmerkingAsync(int orderBatchId, string opmerking) => Task.CompletedTask;
    public Task ZetWerkorderAsync(int orderBatchId, int orderId) => Task.CompletedTask;
    public Task VerwijderAsync(int orderBatchId) => Task.CompletedTask;
    public Task VerwijderAsync(IEnumerable<int> orderBatchIds) => Task.CompletedTask;
}

/// <summary>
/// De orderbatch uit de tabel OrderBatch: het wachtlijstje van alles wat besteld
/// moet worden, tot er inkooporders van worden gemaakt.
/// </summary>
public class MySqlOrderBatchRepository : IOrderBatchRepository
{
    private readonly string _cs;

    public MySqlOrderBatchRepository(string connectionString) => _cs = connectionString;

    public bool Beschikbaar => true;

    private async Task<MySqlConnection> OpenAsync()
    {
        var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        return cn;
    }

    // ============================================================
    //  Lezen
    // ============================================================
    public async Task<int> VulLeveranciersAanAsync()
    {
        // dezelfde keuze als VoorkeursleverancierAsync: voorkeursleverancier, anders de kleinste verpakking; per regel via
        // ZetLeverancierAsync, zodat een regel die daardoor dubbel wordt samengaat met de andere
        var aanvullen = new List<(int Id, int Leverancier)>();
        await using (var cn = await OpenAsync())
        await using (var cmd = new MySqlCommand(
            "SELECT b.`OrderBatch_ID`, " +
            "      (SELECT s.`SupplierID` FROM `ArtikelSupplier` s WHERE s.`ArtikelID` = b.`Artikel_ID` AND s.`SupplierID` IS NOT NULL " +
            "        ORDER BY COALESCE(s.`PreferedSupplier`, 0) DESC, COALESCE(s.`StuksPerVE`, 1) ASC LIMIT 1) " +
            "  FROM `OrderBatch` b WHERE b.`Supplier_ID` IS NULL", cn))
        await using (var r = await cmd.ExecuteReaderAsync())
            while (await r.ReadAsync())
                if (!r.IsDBNull(1)) aanvullen.Add((r.GetInt32(0), Convert.ToInt32(r.GetValue(1))));
        foreach (var (id, lev) in aanvullen) await ZetLeverancierAsync(id, lev);
        return aanvullen.Count;
    }

    public async Task<List<VoorraadWerkorder>> VoorraadWerkordersAsync()
    {
        var uit = new List<VoorraadWerkorder>();
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT v.`OrderID`, COALESCE(p.`Werkmaatschappij`, 0), COALESCE(v.`Omschrijving`, '') " +
            "  FROM `VoorraadOrders` v " +
            "  JOIN `Workorders` w ON w.`Werkbon-id` = v.`OrderID` " +
            "  LEFT JOIN `Projects` p ON p.`Project-Id` = w.`Project-id` " +
            " WHERE COALESCE(w.`Deleted`, 0) = 0 AND COALESCE(w.`InkoopToegestaan`, 0) <> 0 " +
            " ORDER BY v.`OrderID` = COALESCE((SELECT `VoorraadOrder` FROM `General_settings` LIMIT 1), 0) DESC, " +
            "          COALESCE(v.`Default`, 0) <> 0 DESC, v.`VoorraadOrderID`", cn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            uit.Add(new VoorraadWerkorder(Convert.ToInt32(r.GetValue(0)), Convert.ToInt32(r.GetValue(1)), r.GetString(2)));
        return uit;
    }

    public async Task<BatchArtikelInfo?> ArtikelInfoAsync(int artikelId)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT COALESCE(a.`Maakdeel`, 0), COALESCE(a.`Material`, ''), " +
            "       COALESCE((SELECT GROUP_CONCAT(b.`InventorBewerkingsNaam` ORDER BY FIELD(b.`InventorBewerkingen_id`, a.`Bewerking1`, a.`Bewerking2`, a.`Bewerking3`) SEPARATOR ', ') " +
            "                   FROM `InventorBewerkingen` b WHERE b.`InventorBewerkingen_id` IN (a.`Bewerking1`, a.`Bewerking2`, a.`Bewerking3`)), ''), " +
            "       a.`PlaatdikteInMm` " +
            "  FROM `Artikelen` a WHERE a.`ArtikelID` = @a", cn);
        cmd.Parameters.AddWithValue("@a", artikelId);
        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return null;
        return new BatchArtikelInfo(Convert.ToInt64(r.GetValue(0)) != 0, Convert.ToString(r.GetValue(1)) ?? "", Convert.ToString(r.GetValue(2)) ?? "",
                                    r.IsDBNull(3) ? null : Convert.ToDouble(r.GetValue(3)));
    }

    public async Task<Dictionary<int, List<BatchLeverancier>>> LeveranciersVanAsync(IEnumerable<int> artikelIds)
    {
        var ids = artikelIds.Distinct().ToList();
        var uit = new Dictionary<int, List<BatchLeverancier>>();
        if (ids.Count == 0) return uit;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT s.`ArtikelID`, s.`SupplierID`, COALESCE(r.`name`, CONCAT('#', s.`SupplierID`)), COALESCE(s.`StuksPerVE`, 1), " +
            "       COALESCE(s.`PrijsPerVE`, 0), COALESCE(s.`Korting`, 0), COALESCE(s.`PreferedSupplier`, 0) " +
            "  FROM `ArtikelSupplier` s LEFT JOIN `Relations` r ON r.`id_supplier` = s.`SupplierID` " +
            " WHERE s.`SupplierID` IS NOT NULL AND s.`ArtikelID` IN (" + string.Join(",", ids) + ") " +
            " ORDER BY s.`ArtikelID`, COALESCE(s.`PreferedSupplier`, 0) = 0, COALESCE(s.`StuksPerVE`, 1), r.`name`", cn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var artikel = Convert.ToInt32(r.GetValue(0));
            var stuks = Convert.ToDecimal(r.GetValue(3));
            var prijsVe = Convert.ToDecimal(r.GetValue(4));
            var korting = Convert.ToDecimal(r.GetValue(5));
            var perStuk = (stuks == 0 ? prijsVe : prijsVe / stuks) * (1 - korting);
            if (!uit.TryGetValue(artikel, out var lijst)) uit[artikel] = lijst = new();
            var lev = Convert.ToInt32(r.GetValue(1));
            if (lijst.Any(l => l.LeverancierId == lev)) continue;          // dezelfde leverancier twee keer bij een artikel: één keer tonen
            lijst.Add(new BatchLeverancier(lev, Convert.ToString(r.GetValue(2)) ?? "", stuks, Math.Round(perStuk, 4),
                                           Convert.ToInt64(r.GetValue(6)) != 0));
        }
        return uit;
    }

    public async Task<int> ZetLeverancierAsync(int orderBatchId, int? leverancierId)
    {
        await using var cn = await OpenAsync();
        await using var tx = await cn.BeginTransactionAsync();
        int artikel, aantal; int? order; string opm;
        await using (var lees = new MySqlCommand(
            "SELECT `Artikel_ID`, `Order_Id`, COALESCE(`Aantal`, 0), COALESCE(`Opmerking`, '') FROM `OrderBatch` WHERE `OrderBatch_ID` = @id FOR UPDATE", cn, tx))
        {
            lees.Parameters.AddWithValue("@id", orderBatchId);
            await using var r = await lees.ExecuteReaderAsync();
            if (!await r.ReadAsync()) throw new InvalidOperationException("Deze regel staat niet meer in de batch.");
            artikel = Convert.ToInt32(r.GetValue(0));
            order = r.IsDBNull(1) ? null : Convert.ToInt32(r.GetValue(1));
            aantal = Convert.ToInt32(r.GetValue(2));
            opm = Convert.ToString(r.GetValue(3)) ?? "";
        }

        // dezelfde combinatie artikel, leverancier en werkorder al in de batch?
        int? ander = null; string anderOpm = "";
        await using (var zoek = new MySqlCommand(
            "SELECT `OrderBatch_ID`, COALESCE(`Opmerking`, '') FROM `OrderBatch` " +
            " WHERE `Artikel_ID` = @a AND `OrderBatch_ID` <> @id " +
            "   AND (`Order_Id` = @o OR (@o IS NULL AND `Order_Id` IS NULL)) " +
            "   AND (`Supplier_ID` = @s OR (@s IS NULL AND `Supplier_ID` IS NULL)) " +
            " ORDER BY `OrderBatch_ID` LIMIT 1 FOR UPDATE", cn, tx))
        {
            zoek.Parameters.AddWithValue("@a", artikel);
            zoek.Parameters.AddWithValue("@id", orderBatchId);
            zoek.Parameters.AddWithValue("@o", (object?)order ?? DBNull.Value);
            zoek.Parameters.AddWithValue("@s", (object?)leverancierId ?? DBNull.Value);
            await using var r = await zoek.ExecuteReaderAsync();
            if (await r.ReadAsync()) { ander = r.GetInt32(0); anderOpm = Convert.ToString(r.GetValue(1)) ?? ""; }
        }

        int blijft;
        if (ander is int a2)
        {
            var samen = string.Join(" · ", new[] { anderOpm.Trim(), opm.Trim() }.Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase));
            if (samen.Length > 200) samen = samen[..200];
            await using (var op = new MySqlCommand(
                "UPDATE `OrderBatch` SET `Aantal` = COALESCE(`Aantal`, 0) + @n, `Opmerking` = @opm WHERE `OrderBatch_ID` = @id", cn, tx))
            {
                op.Parameters.AddWithValue("@n", aantal);
                op.Parameters.AddWithValue("@opm", samen);
                op.Parameters.AddWithValue("@id", a2);
                await op.ExecuteNonQueryAsync();
            }
            await using (var weg = new MySqlCommand("DELETE FROM `OrderBatch` WHERE `OrderBatch_ID` = @id", cn, tx))
            {
                weg.Parameters.AddWithValue("@id", orderBatchId);
                await weg.ExecuteNonQueryAsync();
            }
            blijft = a2;
        }
        else
        {
            await using var zet = new MySqlCommand("UPDATE `OrderBatch` SET `Supplier_ID` = @s WHERE `OrderBatch_ID` = @id", cn, tx);
            zet.Parameters.AddWithValue("@s", (object?)leverancierId ?? DBNull.Value);
            zet.Parameters.AddWithValue("@id", orderBatchId);
            await zet.ExecuteNonQueryAsync();
            blijft = orderBatchId;
        }
        await tx.CommitAsync();
        return blijft;
    }

    public async Task<List<OrderBatchRegel>> GetRegelsAsync(int? leverancierId, int? orderId)
    {
        var lijst = new List<OrderBatchRegel>();

        var waar = new List<string>();
        if (leverancierId is not null) waar.Add("b.`Supplier_ID` = @lev");
        if (orderId is not null) waar.Add("b.`Order_Id` = @order");

        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT b.`OrderBatch_ID`, b.`Aantal`, b.`Artikel_ID`, b.`Supplier_ID`, b.`Order_Id`, " +
            "       COALESCE(b.`Opmerking`, ''), b.`ToegevoegdOp`, COALESCE(b.`ViaScanner`, 0), " +
            "       COALESCE(a.`ArtikelCodeMDE`, ''), COALESCE(a.`OmschrijvingNL`, ''), " +
            "       a.`VastgesteldeKostprijs`, " +
            "       COALESCE(s.`name`, ''), COALESCE(w.`NaamVoluit`, ''), " +
            "       COALESCE(a.`Maakdeel`, 0), COALESCE(a.`Material`, ''), " +
            "       COALESCE((SELECT GROUP_CONCAT(bw.`InventorBewerkingsNaam` ORDER BY FIELD(bw.`InventorBewerkingen_id`, a.`Bewerking1`, a.`Bewerking2`, a.`Bewerking3`) SEPARATOR ', ') " +
            "                   FROM `InventorBewerkingen` bw WHERE bw.`InventorBewerkingen_id` IN (a.`Bewerking1`, a.`Bewerking2`, a.`Bewerking3`)), '') " +
            "  FROM `OrderBatch` b " +
            "  LEFT JOIN `Artikelen` a ON a.`ArtikelID` = b.`Artikel_ID` " +
            "  LEFT JOIN `Relations` s ON s.`id_supplier` = b.`Supplier_ID` " +
            "  LEFT JOIN `Werknemers` w ON w.`Werknemer-id` = b.`ToegevoegdDoor` " +
            (waar.Count > 0 ? " WHERE " + string.Join(" AND ", waar) : "") +
            " ORDER BY b.`OrderBatch_ID` DESC", cn);

        if (leverancierId is not null) cmd.Parameters.AddWithValue("@lev", leverancierId.Value);
        if (orderId is not null) cmd.Parameters.AddWithValue("@order", orderId.Value);

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            string S(int i) => r.IsDBNull(i) ? "" : r.GetValue(i).ToString() ?? "";
            int? I(int i) => r.IsDBNull(i) ? null : Convert.ToInt32(r.GetValue(i));

            var regel = new OrderBatchRegel
            {
                Id = r.GetInt32(0),
                Aantal = I(1) ?? 0,
                ArtikelId = I(2) ?? 0,
                LeverancierId = I(3),
                OrderId = I(4),
                Opmerking = S(5),
                ToegevoegdOp = r.IsDBNull(6) ? null : Convert.ToDateTime(r.GetValue(6)),
                ViaScanner = !r.IsDBNull(7) && Convert.ToInt64(r.GetValue(7)) != 0,
                Code = S(8),
                Omschrijving = S(9),
                StuksPrijs = r.IsDBNull(10) ? null : Convert.ToDecimal(r.GetValue(10)),
                Leverancier = S(11),
                ToegevoegdDoor = S(12),
                Maakdeel = !r.IsDBNull(13) && Convert.ToInt64(r.GetValue(13)) != 0,
                Materiaal = S(14),
                Bewerkingen = S(15),
            };

            // Het werkordernummer wordt door het scherm ingevuld via de bestaande
            // werkorderquery; de kolomnamen daarvan verschillen per database en
            // die kennis hoort op één plek te blijven.
            lijst.Add(regel);
        }
        return lijst;
    }

    // ============================================================
    //  Het artikel voor de scanner
    // ============================================================
    public async Task<ScanArtikel?> GetScanArtikelAsync(int artikelId)
    {
        await using var cn = await OpenAsync();

        await using var cmd = new MySqlCommand(
            "SELECT COALESCE(a.`ArtikelCodeMDE`, ''), COALESCE(a.`OmschrijvingNL`, ''), " +
            "       COALESCE(a.`Samenstelling`, 0), a.`AantalInVoorraad`, a.`MinimumVoorraad` " +
            "  FROM `Artikelen` a WHERE a.`ArtikelID` = @id", cn);
        cmd.Parameters.AddWithValue("@id", artikelId);

        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return null;

        var artikel = new ScanArtikel
        {
            Id = artikelId,
            Code = r.IsDBNull(0) ? "" : r.GetString(0),
            Omschrijving = r.IsDBNull(1) ? "" : r.GetString(1),
            Samenstelling = !r.IsDBNull(2) && Convert.ToInt64(r.GetValue(2)) != 0,
            Voorraad = r.IsDBNull(3) ? null : Convert.ToDouble(r.GetValue(3)),
            MinimumVoorraad = r.IsDBNull(4) ? null : Convert.ToDouble(r.GetValue(4)),
        };
        await r.CloseAsync();

        var (leverancierId, perVerpakking) = await VoorkeursleverancierAsync(cn, artikelId);
        artikel.LeverancierId = leverancierId;
        artikel.PerVerpakking = perVerpakking;

        if (leverancierId is not null)
        {
            await using var naam = new MySqlCommand(
                "SELECT COALESCE(`name`, '') FROM `Relations` WHERE `id_supplier` = @id", cn);
            naam.Parameters.AddWithValue("@id", leverancierId.Value);
            artikel.Leverancier = (await naam.ExecuteScalarAsync())?.ToString() ?? "";
        }

        return artikel;
    }

    /// <summary>
    /// De leverancier waar dit artikel hoort te worden besteld, met de
    /// verpakkingsgrootte. Zelfde spelregels als GetPreferedSuppier in Access:
    /// de voorkeursleverancier wint; is die er niet, dan de leverancier met de
    /// kleinste verpakking; is er helemaal niets, dan per stuk.
    /// </summary>
    private static async Task<(int? LeverancierId, int PerVerpakking)> VoorkeursleverancierAsync(
        MySqlConnection cn, int artikelId)
    {
        await using var cmd = new MySqlCommand(
            "SELECT `SupplierID`, COALESCE(`StuksPerVE`, 1), COALESCE(`PreferedSupplier`, 0) " +
            "  FROM `ArtikelSupplier` WHERE `ArtikelID` = @id " +
            " ORDER BY COALESCE(`PreferedSupplier`, 0) DESC, COALESCE(`StuksPerVE`, 1) ASC " +
            " LIMIT 1", cn);
        cmd.Parameters.AddWithValue("@id", artikelId);

        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return (null, 1);

        var leverancier = r.IsDBNull(0) ? (int?)null : Convert.ToInt32(r.GetValue(0));
        var per = r.IsDBNull(1) ? 1 : Convert.ToInt32(r.GetValue(1));
        return (leverancier, Math.Max(1, per));
    }

    // ============================================================
    //  Toevoegen
    // ============================================================
    public async Task<int> VoegToeAsync(int artikelId, int aantal, int orderId, int? doorWerknemerId,
                                        bool viaScanner, string opmerking)
    {
        if (aantal <= 0) return 0;

        await using var cn = await OpenAsync();

        // Een samenstelling ga je niet bestellen; zijn onderdelen wel. Net als in
        // Access komt elk onderdeel als eigen regel in de batch, met het aantal
        // vermenigvuldigd en zijn eigen leverancier.
        var isSamenstelling = false;
        await using (var kijk = new MySqlCommand(
            "SELECT COALESCE(`Samenstelling`, 0) FROM `Artikelen` WHERE `ArtikelID` = @id", cn))
        {
            kijk.Parameters.AddWithValue("@id", artikelId);
            var v = await kijk.ExecuteScalarAsync();
            isSamenstelling = v is not null && v is not DBNull && Convert.ToInt64(v) != 0;
        }

        if (!isSamenstelling)
        {
            // De batch houdt bij wat er echt nodig is, per stuk. Afronden op hele verpakkingen gebeurt pas bij het
            // maken van de inkooporder, over alle werkorders samen en voor de leverancier die er dan staat
            // (OrderBatchBestellen; wens Peter 23-12-2026). Tot dan rondde dit hier af, zoals Access.
            await VoegRegelToeAsync(cn, artikelId, aantal, orderId, doorWerknemerId, viaScanner, opmerking);
            return 1;
        }

        var onderdelen = new List<(int ArtikelId, double Aantal)>();
        await using (var lees = new MySqlCommand(
            "SELECT `ArtikelID`, COALESCE(`Aantal`, 1) FROM `ArtikelSamenstelling` " +
            " WHERE `ArtikelParentID` = @id AND `ArtikelID` IS NOT NULL AND `ArtikelID` <> 0", cn))
        {
            lees.Parameters.AddWithValue("@id", artikelId);
            await using var r = await lees.ExecuteReaderAsync();
            while (await r.ReadAsync())
                onderdelen.Add((r.GetInt32(0), r.IsDBNull(1) ? 1 : Convert.ToDouble(r.GetValue(1))));
        }

        var toegevoegd = 0;
        foreach (var (onderdeelId, perStuk) in onderdelen)
        {
            // Naar boven op hele stuks: de kolom Aantal is een geheel getal, en
            // 2,5 meter kabel bestellen als 2 zou te weinig zijn.
            var nodig = (int)Math.Ceiling(perStuk * aantal);
            if (nodig <= 0) continue;

            await VoegRegelToeAsync(cn, onderdeelId, nodig, orderId, doorWerknemerId, viaScanner, opmerking);
            toegevoegd++;
        }
        return toegevoegd;
    }

    /// <summary>
    /// Zet een regel in de batch. Staat hetzelfde artikel er voor dezelfde
    /// leverancier en werkorder al in, dan wordt — net als in Access — het
    /// aantal opgehoogd in plaats van dat er een tweede regel bijkomt. Twee keer
    /// scannen is dus gewoon twee keer bestellen.
    /// </summary>
    private static async Task VoegRegelToeAsync(MySqlConnection cn, int artikelId, int aantal,
                                                int orderId, int? doorWerknemerId, bool viaScanner,
                                                string opmerking)
    {
        var (leverancierId, _) = await VoorkeursleverancierAsync(cn, artikelId);

        await using (var ophogen = new MySqlCommand(
            "UPDATE `OrderBatch` SET `Aantal` = `Aantal` + @aantal " +
            " WHERE `Artikel_ID` = @artikel AND `Order_Id` = @order " +
            "   AND (`Supplier_ID` = @leverancier OR (@leverancier IS NULL AND `Supplier_ID` IS NULL)) " +
            " LIMIT 1", cn))
        {
            ophogen.Parameters.AddWithValue("@aantal", aantal);
            ophogen.Parameters.AddWithValue("@artikel", artikelId);
            ophogen.Parameters.AddWithValue("@order", orderId);
            ophogen.Parameters.AddWithValue("@leverancier", (object?)leverancierId ?? DBNull.Value);

            if (await ophogen.ExecuteNonQueryAsync() > 0) return;
        }

        await using var cmd = new MySqlCommand(
            "INSERT INTO `OrderBatch` " +
            " (`Aantal`, `Artikel_ID`, `Supplier_ID`, `Order_Id`, `Opmerking`, " +
            "  `ToegevoegdDoor`, `ToegevoegdOp`, `ViaScanner`) " +
            "VALUES (@aantal, @artikel, @leverancier, @order, @opmerking, @door, @nu, @scanner)", cn);

        cmd.Parameters.AddWithValue("@aantal", aantal);
        cmd.Parameters.AddWithValue("@artikel", artikelId);
        cmd.Parameters.AddWithValue("@leverancier", (object?)leverancierId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@order", orderId);
        cmd.Parameters.AddWithValue("@opmerking", opmerking.Length > 200 ? opmerking[..200] : opmerking);
        cmd.Parameters.AddWithValue("@door", (object?)doorWerknemerId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@nu", DateTime.Now);
        cmd.Parameters.AddWithValue("@scanner", viaScanner ? 1 : 0);

        await cmd.ExecuteNonQueryAsync();
    }

    // ============================================================
    //  Wijzigen en verwijderen
    // ============================================================
    public async Task ZetAantalAsync(int orderBatchId, int aantal)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "UPDATE `OrderBatch` SET `Aantal` = @a WHERE `OrderBatch_ID` = @id", cn);
        cmd.Parameters.AddWithValue("@a", Math.Max(1, aantal));
        cmd.Parameters.AddWithValue("@id", orderBatchId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task ZetOpmerkingAsync(int orderBatchId, string opmerking)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "UPDATE `OrderBatch` SET `Opmerking` = @o WHERE `OrderBatch_ID` = @id", cn);
        cmd.Parameters.AddWithValue("@o", opmerking.Length > 200 ? opmerking[..200] : opmerking);
        cmd.Parameters.AddWithValue("@id", orderBatchId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task ZetWerkorderAsync(int orderBatchId, int orderId)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "UPDATE `OrderBatch` SET `Order_Id` = @o WHERE `OrderBatch_ID` = @id", cn);
        cmd.Parameters.AddWithValue("@o", orderId);
        cmd.Parameters.AddWithValue("@id", orderBatchId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task VerwijderAsync(int orderBatchId)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "DELETE FROM `OrderBatch` WHERE `OrderBatch_ID` = @id", cn);
        cmd.Parameters.AddWithValue("@id", orderBatchId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task VerwijderAsync(IEnumerable<int> orderBatchIds)
    {
        var ids = orderBatchIds.ToList();
        if (ids.Count == 0) return;

        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "DELETE FROM `OrderBatch` WHERE `OrderBatch_ID` IN (" +
            string.Join(",", ids.Select((_, i) => "@i" + i)) + ")", cn);
        for (var i = 0; i < ids.Count; i++) cmd.Parameters.AddWithValue("@i" + i, ids[i]);
        await cmd.ExecuteNonQueryAsync();
    }
}
