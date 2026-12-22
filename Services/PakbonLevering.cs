using System.Text.RegularExpressions;
using EverythingApp.Models;
using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>
/// Orders tussen MDE en MPR, stap 2: leveren (voorstel 21-12-2026, besluiten Peter). Script PakbonLeveren_MariaDB.sql.
///   - Serienummers op de pakbon: per pakbonregel de geleverde exemplaren (PakbonItemProducten). Verplicht bij een regel
///     waarvan het artikel een producttype heeft (ProductNameExtra.ArtikelID). Het exemplaar krijgt de klant als eigenaar,
///     status Geleverd en een regel in de historie; de stand van daarvoor wordt bewaard om terug te zetten bij wissen.
///   - Uitboeken: een regel met herkomst "uit voorraad" boekt het aantal uit op de plek met de meeste voorraad bij de BV van
///     de verkooporder (LokatieBoom.Bv). Te weinig = waarschuwen en toch leveren; geen plek bij die BV = niet uitgeboekt,
///     met een waarschuwing. De mutatie staat in PakbonItemVoorraad (terugboeken bij wissen).
///   - Pakbon op Verzonden bij een order uit een PO van een eigen BV: de besteller hoort dat hij onderweg is, met de
///     serienummers. Ontvangst vult de pakbon en de aantallen dan al in (<see cref="OntvangstVoorstelAsync"/>).
///   - Verkoopfactuur aan een eigen BV: bij die BV vanzelf een inkoopfactuur, gekoppeld aan de PO('s) (<see cref="InkoopfactuurAsync"/>).
/// Geldt voor elke klant; alleen de melding, het invullen van Ontvangst en de inkoopfactuur zijn specifiek voor de eigen BV's.
/// Zonder het script doet deze klasse niets (<see cref="AanwezigAsync"/>).
/// </summary>
public class PakbonLevering
{
    public const string MeldingOnderweg = "onderweg";
    /// <summary>VoorraadMutatieEvent 3 = Orderpicking (PICKING).</summary>
    private const int EventPicking = 3;
    private const int StoreTypeInkoopfactuur = 1;

    private readonly string? _cs;
    private readonly IProductRepository _producten;
    private readonly ILokatieRepository _lokaties;
    private readonly IMeldingRepository _meldingen;
    private readonly IFactuurRepository _inkoopfacturen;
    private readonly FilestoreService _filestore;
    private readonly ExemplaarVoorraad _voorraad;
    private readonly ILogger<PakbonLevering> _log;
    private bool _aanwezig;
    private readonly bool _alleenLezen;

    public PakbonLevering(IConfiguration config, IProductRepository producten, ILokatieRepository lokaties, IMeldingRepository meldingen,
                          IFactuurRepository inkoopfacturen, FilestoreService filestore, ExemplaarVoorraad voorraad, ILogger<PakbonLevering> log)
    {
        _voorraad = voorraad;
        _cs = config.GetConnectionString("MDE");
        // Lokaal testen met pakbonnen of verkooporders in het geheugen: hun id's bestaan niet in de database, dus hier
        // niets schrijven (lezen mag wel).
        _alleenLezen = config.GetValue<bool>("Pakbon:Geheugen") || config.GetValue<bool>("Verkoop:Geheugen");
        _producten = producten; _lokaties = lokaties; _meldingen = meldingen;
        _inkoopfacturen = inkoopfacturen; _filestore = filestore; _log = log;
    }

    private bool Database => !string.IsNullOrWhiteSpace(_cs) && !_cs!.Contains("REPLACE_");

    private async Task<MySqlConnection> OpenAsync()
    {
        var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        return cn;
    }

    private static string S(MySqlDataReader r, int i) => r.IsDBNull(i) ? "" : (r.GetValue(i).ToString() ?? "").Trim();
    private static int? IN(MySqlDataReader r, int i) => r.IsDBNull(i) ? null : Convert.ToInt32(r.GetValue(i));
    private static string Kort(string s, int max) => s.Length > max ? s[..max] : s;

    /// <summary>PakbonLeveren_MariaDB.sql gedraaid? Pas onthouden als het zo is.</summary>
    public async Task<bool> AanwezigAsync()
    {
        if (_aanwezig) return true;
        if (!Database) return false;
        try
        {
            await using var cn = await OpenAsync();
            await using var cmd = new MySqlCommand(
                "SELECT (SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() " +
                "         AND TABLE_NAME IN ('PakbonItemProducten', 'PakbonItemVoorraad')) " +
                "     + (SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() " +
                "         AND ((TABLE_NAME = 'Pakbonnen' AND COLUMN_NAME = 'BvID') OR (TABLE_NAME = 'FacturenInkomend' AND COLUMN_NAME = 'VerkoopFactuurID')))", cn);
            _aanwezig = Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 4;
        }
        catch { }
        return _aanwezig;
    }

    // ================================================================ exemplaren

    public record Exemplaar(int Id, string Serienummer, string Status);

    /// <summary>Per artikel het producttype (ProductNameExtra.ArtikelID); artikelen zonder type ontbreken.</summary>
    public async Task<Dictionary<int, int>> ProducttypenAsync(IEnumerable<int> artikelIds)
    {
        var uit = new Dictionary<int, int>();
        var ids = artikelIds.Distinct().ToList();
        if (ids.Count == 0 || !await AanwezigAsync()) return uit;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            $"SELECT `ArtikelID`, MIN(`ProductNameID`) FROM `ProductNameExtra` WHERE `ArtikelID` IN ({string.Join(",", ids)}) GROUP BY `ArtikelID`", cn);
        try
        {
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) uit[r.GetInt32(0)] = r.GetInt32(1);
        }
        catch (MySqlException) { /* ProductNameExtra ontbreekt: geen producttypen */ }
        return uit;
    }

    private async Task<int?> GeleverdStatusAsync()
    {
        var ids = await _producten.GetStatusIdsMetNaamAsync("GELEVERD");
        return ids.Count > 0 ? ids.Min() : null;
    }

    /// <summary>
    /// Exemplaren van dit type die geleverd kunnen worden: niet gewist, niet ingebouwd, niet afgekeurd, niet al geleverd
    /// (status Geleverd of op een pakbon die niet gewist is), en zonder klant of met deze klant (wens Peter 21-12-2026: een
    /// exemplaar dat voor een andere klant gebouwd is of daar al staat, hoort niet in de keuze). Hoogste serienummer eerst.
    /// </summary>
    public async Task<List<Exemplaar>> VrijeExemplarenAsync(int productNameId, int? klantId)
    {
        var lijst = new List<Exemplaar>();
        if (!await AanwezigAsync()) return lijst;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT p.`ProductenID`, COALESCE(CAST(p.`SerieNummer` AS CHAR), ''), COALESCE(s.`Status`, '') " +
            "  FROM `Producten` p LEFT JOIN `ProductStatus` s ON s.`ProductStatusID` = p.`ProductStatusID` " +
            " WHERE p.`ProductNameID` = @n AND COALESCE(p.`isDeleted`, 0) = 0 AND p.`ParentProductenID` IS NULL " +
            (await _voorraad.AanwezigAsync()
                ? "   AND (p.`KlantID` IS NULL OR p.`KlantID` = @k OR EXISTS (SELECT 1 FROM `ProductVoorraad` v WHERE v.`ProductenID` = p.`ProductenID`)) "
                : "   AND (p.`KlantID` IS NULL OR p.`KlantID` = @k) ") +
            "   AND UPPER(COALESCE(s.`StatusShort`, '')) NOT IN ('FAILED', 'GELEVERD') " +
            "   AND NOT EXISTS (SELECT 1 FROM `PakbonItemProducten` x JOIN `PakbonItem` pi ON pi.`PakbonItemID` = x.`PakbonItemID` " +
            "                   JOIN `Pakbonnen` pb ON pb.`PakbonID` = pi.`PakbonID` AND COALESCE(pb.`Deleted`, 0) = 0 " +
            "                  WHERE x.`ProductenID` = p.`ProductenID`) " +
            " ORDER BY p.`SerieNummer` DESC LIMIT 200", cn);
        cmd.Parameters.AddWithValue("@n", productNameId);
        cmd.Parameters.AddWithValue("@k", (object?)klantId ?? DBNull.Value);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) lijst.Add(new Exemplaar(r.GetInt32(0), S(r, 1), S(r, 2)));
        return lijst;
    }

    // ================================================================ voorraad

    /// <summary>De voorraad van dit artikel op plekken van deze BV, en de plek met de meeste (lokatie, status, aantal).</summary>
    public async Task<(decimal Totaal, (int Lokatie, int? Status, decimal Aantal)? Beste)> VoorraadBijBvAsync(int artikelId, int bvId)
    {
        if (!Database) return (0, null);
        var boom = await _lokaties.BoomAsync();
        var posities = new List<(int Lokatie, int? Status, decimal Aantal)>();
        await using (var cn = await OpenAsync())
        await using (var cmd = new MySqlCommand(
            "SELECT `LocationID`, `VoorraadStatusID`, SUM(`Mutatie`) FROM `VoorraadMutaties` " +
            " WHERE `ArtikelID` = @a AND `LocationID` IS NOT NULL GROUP BY `LocationID`, `VoorraadStatusID` HAVING ABS(SUM(`Mutatie`)) > 0.0005", cn))
        {
            cmd.Parameters.AddWithValue("@a", artikelId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) posities.Add((r.GetInt32(0), IN(r, 1), Convert.ToDecimal(r.GetValue(2))));
        }
        var vanBv = posities.Where(p => boom.Bv(p.Lokatie).Id == bvId).ToList();
        (int Lokatie, int? Status, decimal Aantal)? beste = null;
        foreach (var p in vanBv.Where(p => p.Aantal > 0))
            if (beste is null || p.Aantal > beste.Value.Aantal) beste = p;
        return (vanBv.Sum(p => p.Aantal), beste);
    }

    // ================================================================ leveren (pakbon maken)

    /// <summary>De afzender van de pakbon: de BV van de verkooporder.</summary>
    public async Task ZetBvAsync(int pakbonId, int bvId)
    {
        if (_alleenLezen) return;
        if (!await AanwezigAsync()) return;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand("UPDATE `Pakbonnen` SET `BvID` = @bv WHERE `PakbonID` = @p", cn);
        cmd.Parameters.AddWithValue("@bv", bvId);
        cmd.Parameters.AddWithValue("@p", pakbonId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<int?> BvVanPakbonAsync(int pakbonId)
    {
        if (!await AanwezigAsync()) return null;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand("SELECT `BvID` FROM `Pakbonnen` WHERE `PakbonID` = @p", cn);
        cmd.Parameters.AddWithValue("@p", pakbonId);
        var v = await cmd.ExecuteScalarAsync();
        return v is null or DBNull ? null : Convert.ToInt32(v);
    }

    /// <summary>
    /// Na het aanmaken van een pakbonregel: exemplaren koppelen (eigenaar, status Geleverd, historie) en zo nodig uitboeken.
    /// Geeft een waarschuwing (te weinig voorraad, geen plek) of null.
    /// </summary>
    public async Task<string?> LeverRegelAsync(int pakbonId, int pakbonItemId, int? artikelId, string code, decimal aantal, bool uitVoorraad,
                                               int bvId, IReadOnlyList<int> exemplaren, int klantId, string klant, int? door)
    {
        if (_alleenLezen) return null;
        if (!await AanwezigAsync()) return null;
        string? let = null;

        if (exemplaren.Count > 0)
        {
            var geleverd = await GeleverdStatusAsync();
            var oud = new Dictionary<int, (int? Klant, int? Status)>();
            await using (var cn = await OpenAsync())
            {
                await using (var lees = new MySqlCommand(
                    $"SELECT `ProductenID`, `KlantID`, `ProductStatusID` FROM `Producten` WHERE `ProductenID` IN ({string.Join(",", exemplaren)})", cn))
                await using (var r = await lees.ExecuteReaderAsync())
                    while (await r.ReadAsync()) oud[r.GetInt32(0)] = (IN(r, 1), IN(r, 2));

                await using var tx = await cn.BeginTransactionAsync();
                foreach (var id in exemplaren)
                {
                    var (vk, vs) = oud.TryGetValue(id, out var o) ? o : (null, null);
                    await using (var ins = new MySqlCommand(
                        "INSERT INTO `PakbonItemProducten` (`PakbonItemID`, `ProductenID`, `VorigeKlantID`, `VorigeStatusID`, `Op`, `Door`) " +
                        "VALUES (@i, @p, @vk, @vs, NOW(), @d)", cn, tx))
                    {
                        ins.Parameters.AddWithValue("@i", pakbonItemId);
                        ins.Parameters.AddWithValue("@p", id);
                        ins.Parameters.AddWithValue("@vk", (object?)vk ?? DBNull.Value);
                        ins.Parameters.AddWithValue("@vs", (object?)vs ?? DBNull.Value);
                        ins.Parameters.AddWithValue("@d", (object?)door ?? DBNull.Value);
                        await ins.ExecuteNonQueryAsync();
                    }
                    await using var upd = new MySqlCommand(
                        "UPDATE `Producten` SET `KlantID` = @k" + (geleverd is not null ? ", `ProductStatusID` = @s" : "") + " WHERE `ProductenID` = @p", cn, tx);
                    upd.Parameters.AddWithValue("@k", klantId);
                    upd.Parameters.AddWithValue("@s", (object?)geleverd ?? DBNull.Value);
                    upd.Parameters.AddWithValue("@p", id);
                    await upd.ExecuteNonQueryAsync();
                }
                await tx.CommitAsync();
            }
            foreach (var id in exemplaren)
                try { await _producten.VoegHistorieToeAsync(id, Kort($"Geleverd aan {klant} met PS-{pakbonId}", 250), ProductVelden.HistorieLevensloop, door); }
                catch (Exception ex) { _log.LogWarning(ex, "Historie exemplaar {Id} niet geschreven", id); }
            if (geleverd is null) let = "De status Geleverd ontbreekt in ProductStatus; de exemplaren houden hun status.";
            // de voorraad van de exemplaren zelf (stonden ze op voorraad, dan -1 op hun plek); dan niet nog eens het artikel uitboeken
            if (await _voorraad.AanwezigAsync())
            {
                foreach (var id in exemplaren)
                    if (await _voorraad.BijwerkenAsync(id, door) is { } w && w.StartsWith("Let op")) let = Samen(let, w);
                return let;
            }
        }

        if (uitVoorraad && artikelId is int a && aantal > 0)
        {
            var (totaal, beste) = await VoorraadBijBvAsync(a, bvId);
            if (beste is not { } plek)
                return Samen(let, $"{code}: geen voorraadplek met dit artikel bij deze BV; niet uitgeboekt.");
            await using var cn = await OpenAsync();
            await using var tx = await cn.BeginTransactionAsync();
            int mutatie;
            await using (var cmd = new MySqlCommand(
                "INSERT INTO `VoorraadMutaties` (`ArtikelID`, `Mutatie`, `MutatieOp`, `MutatieDoor`, `VoorraadMutatieEventID`, `LocationID`, `VoorraadStatusID`) " +
                "VALUES (@a, @m, NOW(), @d, @e, @l, @s); SELECT LAST_INSERT_ID();", cn, tx))
            {
                cmd.Parameters.AddWithValue("@a", a);
                cmd.Parameters.AddWithValue("@m", -(double)aantal);
                cmd.Parameters.AddWithValue("@d", (object?)door ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@e", EventPicking);
                cmd.Parameters.AddWithValue("@l", plek.Lokatie);
                cmd.Parameters.AddWithValue("@s", (object?)plek.Status ?? DBNull.Value);
                mutatie = Convert.ToInt32(await cmd.ExecuteScalarAsync());
            }
            await using (var cmd = new MySqlCommand(
                "INSERT INTO `PakbonItemVoorraad` (`PakbonItemID`, `VoorraadMutatiesID`, `Op`, `Door`) VALUES (@i, @m, NOW(), @d)", cn, tx))
            {
                cmd.Parameters.AddWithValue("@i", pakbonItemId);
                cmd.Parameters.AddWithValue("@m", mutatie);
                cmd.Parameters.AddWithValue("@d", (object?)door ?? DBNull.Value);
                await cmd.ExecuteNonQueryAsync();
            }
            await tx.CommitAsync();
            if (plek.Aantal < aantal)
                let = Samen(let, $"{code}: op de plek stonden er {plek.Aantal:0.###} (bij de BV {totaal:0.###}); de voorraad daar is nu negatief.");
        }
        return let;
    }

    private static string? Samen(string? a, string? b) => a is null ? b : b is null ? a : a + " " + b;

    // ================================================================ serienummers lezen

    /// <summary>Per pakbonregel de serienummers (voor de afdruk en het scherm).</summary>
    public async Task<Dictionary<int, List<string>>> SerienummersVanPakbonAsync(int pakbonId)
    {
        var uit = new Dictionary<int, List<string>>();
        if (!await AanwezigAsync()) return uit;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT x.`PakbonItemID`, COALESCE(CAST(p.`SerieNummer` AS CHAR), CONCAT('#', p.`ProductenID`)) " +
            "  FROM `PakbonItemProducten` x JOIN `PakbonItem` pi ON pi.`PakbonItemID` = x.`PakbonItemID` " +
            "  JOIN `Producten` p ON p.`ProductenID` = x.`ProductenID` " +
            " WHERE pi.`PakbonID` = @p ORDER BY x.`PakbonItemID`, p.`SerieNummer`", cn);
        cmd.Parameters.AddWithValue("@p", pakbonId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            if (!uit.TryGetValue(r.GetInt32(0), out var l)) uit[r.GetInt32(0)] = l = new();
            l.Add(S(r, 1));
        }
        return uit;
    }

    /// <summary>Per verkooporderregel de geleverde serienummers (pakbonnen die niet gewist zijn), voor de factuurtekst.</summary>
    public async Task<Dictionary<int, List<string>>> SerienummersVanRegelsAsync(IEnumerable<int> regelIds)
    {
        var uit = new Dictionary<int, List<string>>();
        var ids = regelIds.Distinct().ToList();
        if (ids.Count == 0 || !await AanwezigAsync()) return uit;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT k.`RegelID`, COALESCE(CAST(p.`SerieNummer` AS CHAR), CONCAT('#', p.`ProductenID`)) " +
            "  FROM `VerkoopOrderKoppelingen` k " +
            "  JOIN `PakbonItem` pi ON pi.`PakbonItemID` = k.`DoelID` " +
            "  JOIN `Pakbonnen` pb ON pb.`PakbonID` = pi.`PakbonID` AND COALESCE(pb.`Deleted`, 0) = 0 " +
            "  JOIN `PakbonItemProducten` x ON x.`PakbonItemID` = pi.`PakbonItemID` " +
            "  JOIN `Producten` p ON p.`ProductenID` = x.`ProductenID` " +
            $" WHERE k.`Soort` = 'pakbon' AND k.`RegelID` IN ({string.Join(",", ids)}) ORDER BY k.`RegelID`, p.`SerieNummer`", cn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            if (!uit.TryGetValue(r.GetInt32(0), out var l)) uit[r.GetInt32(0)] = l = new();
            l.Add(S(r, 1));
        }
        return uit;
    }

    // ================================================================ wissen

    /// <summary>
    /// Pakbon gewist: exemplaren terug naar hun vorige eigenaar en status (historie erbij), uitgeboekte voorraad terug.
    /// Geeft een korte tekst voor de melding, of null als er niets was.
    /// </summary>
    public async Task<string?> TerugdraaienAsync(int pakbonId, int? door)
    {
        if (_alleenLezen) return null;
        if (!await AanwezigAsync()) return null;
        var exemplaren = new List<(int LinkId, int Product, int? Klant, int? Status)>();
        var mutaties = new List<(int LinkId, int Mutatie)>();
        await using var cn = await OpenAsync();
        await using (var cmd = new MySqlCommand(
            "SELECT x.`PakbonItemProductID`, x.`ProductenID`, x.`VorigeKlantID`, x.`VorigeStatusID` FROM `PakbonItemProducten` x " +
            "  JOIN `PakbonItem` pi ON pi.`PakbonItemID` = x.`PakbonItemID` WHERE pi.`PakbonID` = @p", cn))
        {
            cmd.Parameters.AddWithValue("@p", pakbonId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) exemplaren.Add((r.GetInt32(0), r.GetInt32(1), IN(r, 2), IN(r, 3)));
        }
        await using (var cmd = new MySqlCommand(
            "SELECT v.`PakbonItemVoorraadID`, v.`VoorraadMutatiesID` FROM `PakbonItemVoorraad` v " +
            "  JOIN `PakbonItem` pi ON pi.`PakbonItemID` = v.`PakbonItemID` WHERE pi.`PakbonID` = @p", cn))
        {
            cmd.Parameters.AddWithValue("@p", pakbonId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) mutaties.Add((r.GetInt32(0), r.GetInt32(1)));
        }
        if (exemplaren.Count == 0 && mutaties.Count == 0) return null;

        await using (var tx = await cn.BeginTransactionAsync())
        {
            foreach (var e in exemplaren)
            {
                await using (var upd = new MySqlCommand(
                    "UPDATE `Producten` SET `KlantID` = @k, `ProductStatusID` = COALESCE(@s, `ProductStatusID`) WHERE `ProductenID` = @p", cn, tx))
                {
                    upd.Parameters.AddWithValue("@k", (object?)e.Klant ?? DBNull.Value);
                    upd.Parameters.AddWithValue("@s", (object?)e.Status ?? DBNull.Value);
                    upd.Parameters.AddWithValue("@p", e.Product);
                    await upd.ExecuteNonQueryAsync();
                }
                await using var del = new MySqlCommand("DELETE FROM `PakbonItemProducten` WHERE `PakbonItemProductID` = @id", cn, tx);
                del.Parameters.AddWithValue("@id", e.LinkId);
                await del.ExecuteNonQueryAsync();
            }
            foreach (var m in mutaties)
            {
                // tegenboeking op dezelfde plek en status
                await using (var terug = new MySqlCommand(
                    "INSERT INTO `VoorraadMutaties` (`ArtikelID`, `Mutatie`, `MutatieOp`, `MutatieDoor`, `VoorraadMutatieEventID`, `LocationID`, `VoorraadStatusID`) " +
                    "SELECT `ArtikelID`, -`Mutatie`, NOW(), @d, `VoorraadMutatieEventID`, `LocationID`, `VoorraadStatusID` " +
                    "  FROM `VoorraadMutaties` WHERE `VoorraadMutatiesID` = @m", cn, tx))
                {
                    terug.Parameters.AddWithValue("@d", (object?)door ?? DBNull.Value);
                    terug.Parameters.AddWithValue("@m", m.Mutatie);
                    await terug.ExecuteNonQueryAsync();
                }
                await using var del = new MySqlCommand("DELETE FROM `PakbonItemVoorraad` WHERE `PakbonItemVoorraadID` = @id", cn, tx);
                del.Parameters.AddWithValue("@id", m.LinkId);
                await del.ExecuteNonQueryAsync();
            }
            await tx.CommitAsync();
        }
        foreach (var e in exemplaren)
        {
            try { await _producten.VoegHistorieToeAsync(e.Product, $"Pakbon PS-{pakbonId} gewist: levering teruggedraaid", ProductVelden.HistorieLevensloop, door); }
            catch { }
            await _voorraad.BijwerkenAsync(e.Product, door);      // weer gereed en vrij = weer op voorraad
        }
        var delen = new List<string>();
        if (exemplaren.Count > 0) delen.Add($"{exemplaren.Count} exemplaar{(exemplaren.Count == 1 ? "" : "en")} weer vrij");
        if (mutaties.Count > 0) delen.Add($"{mutaties.Count} regel{(mutaties.Count == 1 ? "" : "s")} terug in de voorraad");
        return string.Join(", ", delen) + ".";
    }

    // ================================================================ verzonden en ontvangst bij de andere BV

    /// <summary>De PO's van een eigen BV waar deze pakbon (via de verkooporder) bij hoort, met de besteller.</summary>
    private async Task<List<(int Po, int? Besteller, string Ordernummer, string Bv)>> PosVanPakbonAsync(MySqlConnection cn, int pakbonId)
    {
        var uit = new List<(int, int?, string, string)>();
        await using var cmd = new MySqlCommand(
            "SELECT DISTINCT o.`InkoopOrderID`, b.`Created by`, o.`Ordernummer`, COALESCE(NULLIF(TRIM(bv.`Afkorting`), ''), bv.`name`, '') " +
            "  FROM `PakbonItem` pi " +
            "  JOIN `VerkoopOrderKoppelingen` k ON k.`DoelID` = pi.`PakbonItemID` AND k.`Soort` = 'pakbon' " +
            "  JOIN `VerkoopOrderRegels` g ON g.`RegelID` = k.`RegelID` " +
            "  JOIN `VerkoopOrders` o ON o.`VerkoopOrderID` = g.`VerkoopOrderID` " +
            "  JOIN `Orders` b ON b.`Order-id` = o.`InkoopOrderID` " +
            "  LEFT JOIN `Relations` bv ON bv.`id_supplier` = o.`BvID` " +
            " WHERE pi.`PakbonID` = @p AND o.`InkoopOrderID` IS NOT NULL", cn);
        cmd.Parameters.AddWithValue("@p", pakbonId);
        try
        {
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) uit.Add((r.GetInt32(0), IN(r, 1), S(r, 2), S(r, 3)));
        }
        catch (MySqlException) { /* zonder stap 1 geen InkoopOrderID */ }
        return uit;
    }

    /// <summary>Pakbon op Verzonden: de besteller van de PO hoort dat hij onderweg is. Geeft een zin voor de melding, of null.</summary>
    public async Task<string?> MeldVerzondenAsync(int pakbonId, int? door)
    {
        if (_alleenLezen) return null;
        if (!await AanwezigAsync()) return null;
        await using var cn = await OpenAsync();
        var pos = await PosVanPakbonAsync(cn, pakbonId);
        if (pos.Count == 0) return null;
        var sn = (await SerienummersVanPakbonAsync(pakbonId)).Values.SelectMany(x => x).ToList();
        var n = 0;
        foreach (var (po, besteller, vo, bv) in pos)
        {
            if (besteller is not int wie || wie == door) continue;
            var tekst = $"PS-{pakbonId} van {bv} is onderweg voor PO-{po} ({vo})" + (sn.Count > 0 ? $", serienummer{(sn.Count == 1 ? "" : "s")} {string.Join(", ", sn)}" : "") +
                        ". Teken hem af bij Ontvangst als hij binnen is.";
            try { await _meldingen.MaakAsync(wie, MeldingOnderweg, po, Kort(tekst, 500)); n++; }
            catch (Exception ex) { _log.LogWarning(ex, "Melding onderweg PS-{P} niet gemaakt", pakbonId); }
        }
        return n > 0 ? " De besteller bij de andere BV krijgt een melding." : null;
    }

    public record OntvangstVoorstel(int PakbonId, string Pakbon, Dictionary<int, double> PerRegel, List<string> Serienummers, string Bv);

    /// <summary>
    /// Voor Ontvangst: de oudste pakbon van een eigen BV voor deze PO die nog niet afgetekend is (geen OrderItemsDelivered
    /// met dat pakbonnummer), met per inkoopregel het aantal. Null als er geen is.
    /// </summary>
    public async Task<OntvangstVoorstel?> OntvangstVoorstelAsync(int orderId)
    {
        if (!await AanwezigAsync()) return null;
        var per = new Dictionary<int, Dictionary<int, double>>();
        var bv = "";
        await using var cn = await OpenAsync();
        await using (var cmd = new MySqlCommand(
            "SELECT pi.`PakbonID`, g.`OrderitemID`, SUM(pi.`Aantal`), COALESCE(NULLIF(TRIM(r.`Afkorting`), ''), r.`name`, '') " +
            "  FROM `VerkoopOrders` o " +
            "  JOIN `VerkoopOrderRegels` g ON g.`VerkoopOrderID` = o.`VerkoopOrderID` AND g.`OrderitemID` IS NOT NULL " +
            "  JOIN `VerkoopOrderKoppelingen` k ON k.`RegelID` = g.`RegelID` AND k.`Soort` = 'pakbon' " +
            "  JOIN `PakbonItem` pi ON pi.`PakbonItemID` = k.`DoelID` " +
            "  JOIN `Pakbonnen` pb ON pb.`PakbonID` = pi.`PakbonID` AND COALESCE(pb.`Deleted`, 0) = 0 " +
            "  LEFT JOIN `Relations` r ON r.`id_supplier` = o.`BvID` " +
            " WHERE o.`InkoopOrderID` = @po " +
            "   AND NOT EXISTS (SELECT 1 FROM `OrderItemsDelivered` d WHERE d.`Order-id` = @po AND d.`Pakbonnummer` = CONCAT('PS-', pi.`PakbonID`)) " +
            " GROUP BY pi.`PakbonID`, g.`OrderitemID`, r.`Afkorting`, r.`name` ORDER BY pi.`PakbonID`", cn))
        {
            cmd.Parameters.AddWithValue("@po", orderId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                var ps = r.GetInt32(0);
                if (!per.TryGetValue(ps, out var d)) per[ps] = d = new();
                d[r.GetInt32(1)] = Convert.ToDouble(r.GetValue(2));
                bv = S(r, 3);
            }
        }
        if (per.Count == 0) return null;
        var eerste = per.Keys.Min();
        var sn = (await SerienummersVanPakbonAsync(eerste)).Values.SelectMany(x => x).ToList();
        return new OntvangstVoorstel(eerste, "PS-" + eerste, per[eerste], sn, bv);
    }

    /// <summary>
    /// Na aftekenen bij Ontvangst: was het een pakbon van een eigen BV (PS-nnn) voor deze PO, dan krijgen de exemplaren de
    /// historie "Ontvangen" en de werkorder van de PO.
    /// </summary>
    public async Task NaOntvangstAsync(int orderId, string pakbon, int? door)
    {
        if (_alleenLezen) return;
        if (!await AanwezigAsync()) return;
        var m = Regex.Match(pakbon ?? "", @"^\s*PS-(\d+)\s*$", RegexOptions.IgnoreCase);
        if (!m.Success || !int.TryParse(m.Groups[1].Value, out var ps)) return;
        var exemplaren = new List<int>();
        int? werkorder = null;
        string bestellendeBv = "";
        await using (var cn = await OpenAsync())
        {
            if (!(await PosVanPakbonAsync(cn, ps)).Any(p => p.Po == orderId)) return;
            await using (var cmd = new MySqlCommand(
                "SELECT x.`ProductenID` FROM `PakbonItemProducten` x JOIN `PakbonItem` pi ON pi.`PakbonItemID` = x.`PakbonItemID` WHERE pi.`PakbonID` = @p", cn))
            {
                cmd.Parameters.AddWithValue("@p", ps);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync()) exemplaren.Add(r.GetInt32(0));
            }
            await using (var cmd = new MySqlCommand(
                "SELECT o.`Workorder-id`, COALESCE(NULLIF(TRIM(r.`Afkorting`), ''), r.`name`, '') FROM `Orders` o " +
                "  LEFT JOIN `Relations` r ON r.`id_supplier` = o.`BvID` WHERE o.`Order-id` = @o", cn))
            {
                cmd.Parameters.AddWithValue("@o", orderId);
                try
                {
                    await using var r = await cmd.ExecuteReaderAsync();
                    if (await r.ReadAsync()) { werkorder = IN(r, 0); bestellendeBv = S(r, 1); }
                }
                catch (MySqlException) { }
            }
        }
        foreach (var id in exemplaren)
        {
            try
            {
                if (werkorder is int w) await _producten.UpdateVeldAsync(id, "WorkorderID", w);
                await _producten.VoegHistorieToeAsync(id, Kort($"Ontvangen door {(bestellendeBv.Length > 0 ? bestellendeBv : "de klant")} op PO-{orderId} (PS-{ps})", 250),
                                                      ProductVelden.HistorieLevensloop, door);
            }
            catch (Exception ex) { _log.LogWarning(ex, "Ontvangst exemplaar {Id} niet bijgewerkt", id); }
        }
    }

    // ================================================================ inkoopfactuur bij de andere BV

    /// <summary>
    /// Na het versturen van een verkoopfactuur: is de klant een eigen BV, dan bij die BV een inkoopfactuur met hetzelfde
    /// nummer, bedrag en dezelfde PDF, gekoppeld aan de PO('s) van de verkooporder(s). Een keer per factuur
    /// (FacturenInkomend.VerkoopFactuurID). Geeft een zin voor de melding, of null als het niet van toepassing is.
    /// </summary>
    public async Task<string?> InkoopfactuurAsync(int invoiceId, byte[]? pdf, string pdfNaam, int? door)
    {
        if (_alleenLezen) return null;
        if (!await AanwezigAsync()) return null;
        int klant, bv; string nummer, omschrijving; DateTime? datum; decimal ex, btw; int termijn;
        await using var cn = await OpenAsync();
        await using (var cmd = new MySqlCommand(
            "SELECT f.`Customer-id`, f.`Werkmaatschappij`, COALESCE(f.`Invoicenumber`, ''), COALESCE(f.`Description`, ''), f.`Date invoice`, " +
            "       COALESCE(f.`Total ex`, 0), COALESCE(f.`Total btw`, 0), COALESCE(f.`Betalingstermijn`, 30), COALESCE(k.`Werkmaatschappij`, 0) <> 0 " +
            "  FROM `Invoices` f LEFT JOIN `Relations` k ON k.`id_supplier` = f.`Customer-id` WHERE f.`Invoice-id` = @f", cn))
        {
            cmd.Parameters.AddWithValue("@f", invoiceId);
            await using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync() || r.IsDBNull(0) || r.IsDBNull(1)) return null;
            if (Convert.ToInt64(r.GetValue(8)) == 0) return null;                 // klant is geen eigen BV
            klant = r.GetInt32(0); bv = r.GetInt32(1);
            if (klant == bv) return null;
            nummer = S(r, 2); omschrijving = S(r, 3);
            datum = r.IsDBNull(4) ? null : Convert.ToDateTime(r.GetValue(4));
            ex = Convert.ToDecimal(r.GetValue(5)); btw = Convert.ToDecimal(r.GetValue(6)); termijn = Convert.ToInt32(r.GetValue(7));
        }
        await using (var al = new MySqlCommand("SELECT `FacturenInkomend-ID` FROM `FacturenInkomend` WHERE `VerkoopFactuurID` = @f LIMIT 1", cn))
        {
            al.Parameters.AddWithValue("@f", invoiceId);
            if (await al.ExecuteScalarAsync() is not (null or DBNull)) return null;     // al gemaakt (opnieuw versturen)
        }

        // PO('s) via de verkooporderregels op deze factuur, met het bedrag per PO
        var pos = new List<(int Po, decimal Bedrag)>();
        await using (var cmd = new MySqlCommand(
            "SELECT o.`InkoopOrderID`, SUM(ROUND(k.`Aantal` * COALESCE(g.`Verkoopprijs`, 0), 2)) " +
            "  FROM `InvoiceHours` h " +
            "  JOIN `VerkoopOrderKoppelingen` k ON k.`DoelID` = h.`InvoiceHoursID` AND k.`Soort` = 'factuur' " +
            "  JOIN `VerkoopOrderRegels` g ON g.`RegelID` = k.`RegelID` " +
            "  JOIN `VerkoopOrders` o ON o.`VerkoopOrderID` = g.`VerkoopOrderID` " +
            " WHERE h.`InvoiceID` = @f AND o.`InkoopOrderID` IS NOT NULL GROUP BY o.`InkoopOrderID`", cn))
        {
            cmd.Parameters.AddWithValue("@f", invoiceId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) pos.Add((r.GetInt32(0), Convert.ToDecimal(r.GetValue(1))));
        }

        int id;
        await using (var ins = new MySqlCommand(
            "INSERT INTO `FacturenInkomend` SET `Admin` = @admin, `Bedrijf` = @lev, `DatumFactuur` = @datum, `FactuurNummer` = @nr, " +
            "  `Omschrijving` = @oms, `Referentie_MDE` = @ref, `Betalingstermijn_dagen` = @termijn, `BedragExBTW` = @ex, `BTW` = @btw, " +
            "  `PercentageDoorbelasten` = 1, `BetalingOpHold` = 0, `DatumInvoer` = NOW(), `IngevoerdDoor` = @door, " +
            "  `Opmerking` = @opm, `VerkoopFactuurID` = @f, `GUID` = @guid; SELECT LAST_INSERT_ID();", cn))
        {
            ins.Parameters.AddWithValue("@admin", klant);
            ins.Parameters.AddWithValue("@lev", bv);
            ins.Parameters.AddWithValue("@datum", (object?)datum ?? DateTime.Today);
            ins.Parameters.AddWithValue("@nr", Kort(nummer, 45));
            ins.Parameters.AddWithValue("@oms", Kort(omschrijving, 100));
            ins.Parameters.AddWithValue("@ref", Kort(string.Join(", ", pos.Select(p => "PO-" + p.Po)), 45));
            ins.Parameters.AddWithValue("@termijn", termijn);
            ins.Parameters.AddWithValue("@ex", (double)ex);
            ins.Parameters.AddWithValue("@btw", (double)btw);
            ins.Parameters.AddWithValue("@door", (object?)door ?? DBNull.Value);
            ins.Parameters.AddWithValue("@opm", Kort($"Vanzelf gemaakt uit verkoopfactuur {nummer}", 200));
            ins.Parameters.AddWithValue("@f", invoiceId);
            ins.Parameters.AddWithValue("@guid", Guid.NewGuid().ToString("N"));
            id = Convert.ToInt32(await ins.ExecuteScalarAsync());
        }

        var let = new List<string>();
        foreach (var (po, bedrag) in pos)
        {
            try { await _inkoopfacturen.KoppelAsync(id, po, bedrag, door); }
            catch (Exception exc) { let.Add($"PO-{po} niet gekoppeld: {exc.Message}"); }
        }
        if (pdf is { Length: > 0 })
        {
            try
            {
                using var stroom = new MemoryStream(pdf);
                await _filestore.ToevoegenAsync(stroom, pdfNaam, StoreTypeInkoopfactuur, id, door ?? 0);
            }
            catch (Exception exc) { let.Add("PDF niet bij de inkoopfactuur: " + exc.Message); }
        }
        _log.LogInformation("Verkoopfactuur {Nr} (id {F}) als inkoopfactuur {Id} bij BV {Bv}; PO's {Pos}", nummer, invoiceId, id, klant, string.Join(",", pos.Select(p => p.Po)));
        return " Bij de klant-BV staat hij nu als inkoopfactuur klaar" + (pos.Count > 0 ? $", gekoppeld aan {string.Join(", ", pos.Select(p => "PO-" + p.Po))}" : "") + "." +
               (let.Count > 0 ? " Let op: " + string.Join("; ", let) : "");
    }
}
