using EverythingApp.Models;
using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>Een samenstelling in de lijst links (Access: Artikelsamenstellingen_Open).</summary>
public record SamenstellingKop(int ArtikelId, string Code, string Omschrijving, int AantalOnderdelen, DateTime? Gewijzigd);

/// <summary>
/// Een knoop in de boom (Access: AssemblyTree via de procedure GetArtikelTree). De wortel heeft RegelId 0.
/// Kostprijs: bij een gewoon onderdeel de vastgestelde kostprijs, bij een samenstelling de som van zijn onderdelen.
/// </summary>
public class SamenstellingKnoop
{
    public int RegelId { get; set; }                    // ArtikelSamenstellingID; 0 = de samenstelling zelf
    public int OuderArtikelId { get; set; }             // ArtikelParentID
    public int ArtikelId { get; set; }
    public int Niveau { get; set; }
    public double Aantal { get; set; } = 1;
    public string Code { get; set; } = "";
    public string Omschrijving { get; set; } = "";
    public string Opmerking { get; set; } = "";
    public bool IsSamenstelling { get; set; }
    public bool InventorImport { get; set; }            // vet in Access
    public bool ContentCenter { get; set; }             // Content Center-onderdeel volgens de laatste import uit Inventor (24-12-2026)
    public decimal? Kostprijs { get; set; }
    public List<SamenstellingKnoop> Kinderen { get; set; } = new();
    public bool Kringloop { get; set; }                 // de samenstelling bevat zichzelf (boom afgebroken)

    public decimal Totaal => (decimal)Aantal * (Kostprijs ?? 0);
}

/// <summary>
/// Access-formulier ArtikelSamenstellingen: de hele stuklijst van een artikel als boom. Wijzigen van regels gaat via
/// IArtikelRepository (BewaarSamenstellingregelAsync enz.), zodat Artikelen ▸ Samenstelling en dit scherm hetzelfde doen.
/// </summary>
public interface ISamenstellingRepository
{
    bool Beschikbaar { get; }

    /// <summary>Artikelen met het vinkje Samenstelling of met onderdelen.</summary>
    Task<List<SamenstellingKop>> LijstAsync(string? zoek, int max);

    /// <summary>De volledige boom onder een artikel (max. 12 niveaus, kringlopen afgebroken).</summary>
    Task<SamenstellingKnoop?> BoomAsync(int artikelId);

    /// <summary>In hoeveel samenstellingen dit artikel als onderdeel voorkomt.</summary>
    Task<int> GebruiktInAsync(int artikelId);

    /// <summary>Bewerking 1-3, materiaal en de Vault-versie uit de laatste Inventor-export, per artikel (Excel-export van de
    /// samenstelling, wens Peter 22-12-2026).</summary>
    Task<Dictionary<int, SamenstellingExtra>> ExtraAsync(IEnumerable<int> artikelIds)
        => Task.FromResult(new Dictionary<int, SamenstellingExtra>());

    /// <summary>De artikelen die in een samenstelling als Content Center-onderdeel staan (24-12-2026); leeg zonder de kolom.</summary>
    Task<HashSet<int>> ContentCenterArtikelenAsync() => Task.FromResult(new HashSet<int>());
}

/// <summary>Kolommen van ArtikelSamenstelling die er pas na een script zijn. Alleen "ja" wordt onthouden.</summary>
public static class SamenstellingKolommen
{
    private static bool _contentCenter;

    /// <summary>Staat de kolom ContentCenter er (ArtikelSamenstelling_ContentCenter_MariaDB.sql, 24-12-2026)?</summary>
    public static async Task<bool> ContentCenterAsync(MySqlConnection cn, MySqlTransaction? tx = null)
    {
        if (_contentCenter) return true;
        await using var cmd = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'ArtikelSamenstelling' AND COLUMN_NAME = 'ContentCenter'", cn, tx);
        return _contentCenter = Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
    }
}

public record SamenstellingExtra(string Bewerking1, string Bewerking2, string Bewerking3, string Materiaal, string VaultVersie);

public class GeenSamenstellingRepository : ISamenstellingRepository
{
    public bool Beschikbaar => false;
    public Task<List<SamenstellingKop>> LijstAsync(string? zoek, int max) => Task.FromResult(new List<SamenstellingKop>());
    public Task<SamenstellingKnoop?> BoomAsync(int artikelId) => Task.FromResult<SamenstellingKnoop?>(null);
    public Task<int> GebruiktInAsync(int artikelId) => Task.FromResult(0);
}

public class MySqlSamenstellingRepository : ISamenstellingRepository
{
    private readonly string _cs;
    public MySqlSamenstellingRepository(string connectionString) => _cs = connectionString;
    public bool Beschikbaar => true;

    private async Task<MySqlConnection> OpenAsync()
    {
        var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        return cn;
    }

    private static string S(MySqlDataReader r, int i) => r.IsDBNull(i) ? "" : r.GetValue(i).ToString() ?? "";
    private static bool B(MySqlDataReader r, int i) => !r.IsDBNull(i) && Convert.ToInt64(r.GetValue(i)) != 0;

    public async Task<List<SamenstellingKop>> LijstAsync(string? zoek, int max)
    {
        var lijst = new List<SamenstellingKop>();
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT a.`ArtikelID`, COALESCE(a.`ArtikelCodeMDE`, ''), COALESCE(a.`OmschrijvingNL`, ''), " +
            "       (SELECT COUNT(*) FROM `ArtikelSamenstelling` s WHERE s.`ArtikelParentID` = a.`ArtikelID`), " +
            "       (SELECT MAX(s.`last_updated`) FROM `ArtikelSamenstelling` s WHERE s.`ArtikelParentID` = a.`ArtikelID`) " +
            "  FROM `Artikelen` a " +
            " WHERE (COALESCE(a.`Samenstelling`, 0) <> 0 OR EXISTS (SELECT 1 FROM `ArtikelSamenstelling` s WHERE s.`ArtikelParentID` = a.`ArtikelID`)) " +
            (string.IsNullOrWhiteSpace(zoek) ? "" :
                "   AND CONCAT_WS(' ', a.`ArtikelID`, a.`ArtikelCodeMDE`, a.`OmschrijvingNL`, a.`ArtikelCodeFactory`) LIKE @z ") +
            $" ORDER BY a.`ArtikelCodeMDE` LIMIT {Math.Clamp(max, 1, 2000)}", cn);
        if (!string.IsNullOrWhiteSpace(zoek)) cmd.Parameters.AddWithValue("@z", "%" + zoek.Trim() + "%");
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            lijst.Add(new SamenstellingKop(r.GetInt32(0), S(r, 1), S(r, 2), Convert.ToInt32(r.GetValue(3)),
                                           r.IsDBNull(4) ? null : Convert.ToDateTime(r.GetValue(4))));
        return lijst;
    }

    public async Task<Dictionary<int, SamenstellingExtra>> ExtraAsync(IEnumerable<int> artikelIds)
    {
        var ids = artikelIds.Where(i => i > 0).Distinct().ToList();
        var uit = new Dictionary<int, SamenstellingExtra>();
        if (ids.Count == 0) return uit;
        var lijst = string.Join(",", ids);
        await using var cn = await OpenAsync();
        var vault = new Dictionary<int, string>();
        try
        {
            // de Vault-versie van de nieuwste exportregel met dat artikel
            await using var cmd = new MySqlCommand(
                "SELECT t.`ArtikelID`, t.`VaultVersion` FROM `InventorAssemblyTree` t " +
                "  JOIN (SELECT `ArtikelID`, MAX(`InventorAssemblyTreeID`) AS m FROM `InventorAssemblyTree` " +
                "         WHERE `ArtikelID` IN (" + lijst + ") AND `VaultVersion` IS NOT NULL AND `VaultVersion` <> '' GROUP BY `ArtikelID`) x " +
                "    ON x.m = t.`InventorAssemblyTreeID`", cn);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) vault[Convert.ToInt32(r.GetValue(0))] = S(r, 1);
        }
        catch (MySqlException) { }          // zonder exporttabel: geen Vault-versie
        await using (var cmd = new MySqlCommand(
            "SELECT a.`ArtikelID`, COALESCE(b1.`InventorBewerkingsNaam`, ''), COALESCE(b2.`InventorBewerkingsNaam`, ''), " +
            "       COALESCE(b3.`InventorBewerkingsNaam`, ''), COALESCE(a.`Material`, '') " +
            "  FROM `Artikelen` a " +
            "  LEFT JOIN `InventorBewerkingen` b1 ON b1.`InventorBewerkingen_id` = a.`Bewerking1` " +
            "  LEFT JOIN `InventorBewerkingen` b2 ON b2.`InventorBewerkingen_id` = a.`Bewerking2` " +
            "  LEFT JOIN `InventorBewerkingen` b3 ON b3.`InventorBewerkingen_id` = a.`Bewerking3` " +
            " WHERE a.`ArtikelID` IN (" + lijst + ")", cn))
        await using (var r = await cmd.ExecuteReaderAsync())
            while (await r.ReadAsync())
            {
                var id = Convert.ToInt32(r.GetValue(0));
                uit[id] = new SamenstellingExtra(S(r, 1), S(r, 2), S(r, 3), S(r, 4), vault.GetValueOrDefault(id, ""));
            }
        return uit;
    }

    public async Task<SamenstellingKnoop?> BoomAsync(int artikelId)
    {
        await using var cn = await OpenAsync();

        // Alle samenstellingregels zijn er maar ~1.250: in één keer lezen en de boom in het geheugen opbouwen.
        var regels = new Dictionary<int, List<SamenstellingKnoop>>();
        var cc = await SamenstellingKolommen.ContentCenterAsync(cn) ? "COALESCE(s.`ContentCenter`, 0)" : "0";
        await using (var cmd = new MySqlCommand(
            "SELECT s.`ArtikelSamenstellingID`, s.`ArtikelParentID`, s.`ArtikelID`, COALESCE(s.`Aantal`, 0), " +
            "       COALESCE(a.`ArtikelCodeMDE`, ''), COALESCE(NULLIF(a.`OmschrijvingNL`, ''), s.`Omschrijving`, ''), " +
            "       COALESCE(s.`Opmerking`, ''), COALESCE(a.`Samenstelling`, 0), COALESCE(s.`InventorImport`, 0), a.`VastgesteldeKostprijs`, " + cc +
            "  FROM `ArtikelSamenstelling` s LEFT JOIN `Artikelen` a ON a.`ArtikelID` = s.`ArtikelID` " +
            " WHERE s.`ArtikelParentID` IS NOT NULL AND s.`ArtikelID` IS NOT NULL " +
            " ORDER BY a.`ArtikelCodeMDE`, s.`ArtikelSamenstellingID`", cn))
        await using (var r = await cmd.ExecuteReaderAsync())
            while (await r.ReadAsync())
            {
                var k = new SamenstellingKnoop
                {
                    RegelId = r.GetInt32(0), OuderArtikelId = Convert.ToInt32(r.GetValue(1)), ArtikelId = Convert.ToInt32(r.GetValue(2)),
                    Aantal = Convert.ToDouble(r.GetValue(3)), Code = S(r, 4), Omschrijving = S(r, 5), Opmerking = S(r, 6),
                    IsSamenstelling = B(r, 7), InventorImport = B(r, 8),
                    Kostprijs = r.IsDBNull(9) ? null : Convert.ToDecimal(r.GetValue(9)),
                    ContentCenter = B(r, 10),
                };
                if (!regels.TryGetValue(k.OuderArtikelId, out var lijst)) regels[k.OuderArtikelId] = lijst = new();
                lijst.Add(k);
            }

        SamenstellingKnoop? wortel = null;
        await using (var cmd = new MySqlCommand(
            "SELECT `ArtikelID`, COALESCE(`ArtikelCodeMDE`, ''), COALESCE(`OmschrijvingNL`, ''), COALESCE(`Samenstelling`, 0), " +
            "       `VastgesteldeKostprijs` FROM `Artikelen` WHERE `ArtikelID` = @a", cn))
        {
            cmd.Parameters.AddWithValue("@a", artikelId);
            await using var r = await cmd.ExecuteReaderAsync();
            if (await r.ReadAsync())
                wortel = new SamenstellingKnoop
                {
                    ArtikelId = r.GetInt32(0), Code = S(r, 1), Omschrijving = S(r, 2), IsSamenstelling = true,
                    Kostprijs = r.IsDBNull(4) ? null : Convert.ToDecimal(r.GetValue(4)),
                };
        }
        if (wortel is null) return null;

        // Opbouwen met een pad tegen kringlopen; kinderen krijgen eigen kopieën (een onderdeel kan op meerdere plekken staan).
        void Bouw(SamenstellingKnoop ouder, HashSet<int> pad)
        {
            if (!regels.TryGetValue(ouder.ArtikelId, out var onder)) return;
            ouder.IsSamenstelling = true;
            foreach (var bron in onder)
            {
                var kind = new SamenstellingKnoop
                {
                    RegelId = bron.RegelId, OuderArtikelId = bron.OuderArtikelId, ArtikelId = bron.ArtikelId, Niveau = ouder.Niveau + 1,
                    Aantal = bron.Aantal, Code = bron.Code, Omschrijving = bron.Omschrijving, Opmerking = bron.Opmerking,
                    IsSamenstelling = bron.IsSamenstelling, InventorImport = bron.InventorImport, Kostprijs = bron.Kostprijs,
                    ContentCenter = bron.ContentCenter,
                };
                ouder.Kinderen.Add(kind);
                if (pad.Contains(kind.ArtikelId) || kind.Niveau >= 12) { kind.Kringloop = regels.ContainsKey(kind.ArtikelId); continue; }
                pad.Add(kind.ArtikelId);
                Bouw(kind, pad);
                pad.Remove(kind.ArtikelId);
            }
            // prijs van een samenstelling = som van de onderdelen (zoals Artikelen ▸ Samenstelling)
            if (ouder.Kinderen.Count > 0) ouder.Kostprijs = ouder.Kinderen.Sum(k => k.Totaal);
        }

        Bouw(wortel, new HashSet<int> { wortel.ArtikelId });
        return wortel;
    }

    public async Task<HashSet<int>> ContentCenterArtikelenAsync()
    {
        var uit = new HashSet<int>();
        await using var cn = await OpenAsync();
        if (!await SamenstellingKolommen.ContentCenterAsync(cn)) return uit;
        await using var cmd = new MySqlCommand(
            "SELECT DISTINCT `ArtikelID` FROM `ArtikelSamenstelling` WHERE `ContentCenter` = 1 AND `ArtikelID` IS NOT NULL", cn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) uit.Add(Convert.ToInt32(r.GetValue(0)));
        return uit;
    }

    public async Task<int> GebruiktInAsync(int artikelId)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT COUNT(DISTINCT `ArtikelParentID`) FROM `ArtikelSamenstelling` WHERE `ArtikelID` = @a", cn);
        cmd.Parameters.AddWithValue("@a", artikelId);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }
}
