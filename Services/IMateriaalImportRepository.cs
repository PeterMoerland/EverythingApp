using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>
/// De materiaallijst vullen vanuit Inventor en SEE Electrical (stap 2 van projectmaterialen, 5-12-2026). Een import is
/// eerst een concept: je ziet het verschil met de versie die nu op de lijst staat, koppelt of negeert wat geen artikel
/// heeft, en keurt goed. Dan vervangen de nieuwe regels die van de vorige versie van dezelfde bron en naam; handmatige
/// regels en andere imports blijven staan. Tabellen uit Materiaallijst_Import_MariaDB.sql.
/// </summary>
public interface IMateriaalImportRepository
{
    /// <summary>Staan de importtabellen er (en die van de lijst zelf)?</summary>
    Task<bool> AanwezigAsync();
    /// <summary>De concepten en de goedgekeurde imports van een werkorder.</summary>
    Task<List<MateriaalImport>> ImportsAsync(int werkorderId);
    /// <summary>
    /// Een concept maken uit de regels van de bron. Een concept dat er al stond voor dezelfde bron en naam wordt vervangen.
    /// Regels zonder artikel worden op hun code gezocht (alias, artikelcode, code fabrikant); wat in de vorige versie
    /// genegeerd was, is dat weer; de factor komt van de vorige versie. Geeft het nummer van de import.
    /// </summary>
    Task<int> MaakConceptAsync(int werkorderId, string bron, string naam, int? exportId, IReadOnlyList<ImportBronRegel> regels, int? door);
    Task<MateriaalConcept?> ConceptAsync(int importId);
    Task ZetFactorAsync(int importId, double factor);
    /// <summary>Alle regels met deze code in het concept aan een artikel hangen.</summary>
    Task KoppelAsync(int importId, string code, int artikelId);
    /// <summary>Een code negeren of weer mee laten tellen; code null = alles wat nog geen artikel heeft negeren.</summary>
    Task NegeerAsync(int importId, string? code, bool negeer);
    /// <summary>Het concept op de lijst zetten; kan pas als elke regel een artikel heeft of genegeerd is.</summary>
    Task GoedkeurenAsync(int importId, int? door);
    Task GooiWegAsync(int importId);
    /// <summary>Een goedgekeurde import van de lijst halen: zijn regels vervallen.</summary>
    Task TrekInAsync(int importId);
}

public class GeenMateriaalImportRepository : IMateriaalImportRepository
{
    public Task<bool> AanwezigAsync() => Task.FromResult(false);
    public Task<List<MateriaalImport>> ImportsAsync(int werkorderId) => Task.FromResult(new List<MateriaalImport>());
    public Task<int> MaakConceptAsync(int werkorderId, string bron, string naam, int? exportId, IReadOnlyList<ImportBronRegel> regels, int? door) => throw new InvalidOperationException("Er is geen database.");
    public Task<MateriaalConcept?> ConceptAsync(int importId) => Task.FromResult<MateriaalConcept?>(null);
    public Task ZetFactorAsync(int importId, double factor) => Task.CompletedTask;
    public Task KoppelAsync(int importId, string code, int artikelId) => Task.CompletedTask;
    public Task NegeerAsync(int importId, string? code, bool negeer) => Task.CompletedTask;
    public Task GoedkeurenAsync(int importId, int? door) => Task.CompletedTask;
    public Task GooiWegAsync(int importId) => Task.CompletedTask;
    public Task TrekInAsync(int importId) => Task.CompletedTask;
}

/// <summary>
/// Lokaal testen zonder te schrijven (Materiaal__Geheugen=true): imports en hun regels alleen in het geheugen, de
/// goedgekeurde regels gaan naar de geheugenlijst. Artikelen zoeken op code en de namen worden echt gelezen.
/// </summary>
public class GeheugenMateriaalImportRepository : IMateriaalImportRepository
{
    private sealed class Imp { public int Id, WerkorderId, Versie, Status; public string Bron = "", Naam = ""; public double Factor = 1; public DateTime Op = DateTime.Now; public List<Reg> Regels = new(); }
    private sealed class Reg { public int Id; public int? ArtikelId, HerkomstArtikelId; public string Code = "", Omschrijving = "", Herkomst = ""; public double Aantal; public bool Genegeerd; }

    private readonly GeheugenMateriaalLijstRepository _lijst;
    private readonly MySqlMateriaalLijstRepository _echtLijst;
    private readonly MySqlMateriaalImportRepository _echt;
    private readonly List<Imp> _imports = new();
    private int _volgend = 1, _volgendeRegel = 1;

    public GeheugenMateriaalImportRepository(GeheugenMateriaalLijstRepository lijst, MySqlMateriaalLijstRepository echtLijst, MySqlMateriaalImportRepository echt)
        => (_lijst, _echtLijst, _echt) = (lijst, echtLijst, echt);

    public Task<bool> AanwezigAsync() => Task.FromResult(true);

    private static MateriaalImport Kop(Imp i) => new(i.Id, i.WerkorderId, i.Bron, i.Naam, i.Versie, i.Factor, i.Status, i.Op, "jou (proef)",
                                                     i.Regels.Count, i.Regels.Count(r => r.ArtikelId is null && !r.Genegeerd));

    private static bool Zelfde(Imp a, int werkorder, string bron, string naam)
        => a.WerkorderId == werkorder && a.Bron == bron && string.Equals(a.Naam, naam, StringComparison.OrdinalIgnoreCase);

    public Task<List<MateriaalImport>> ImportsAsync(int werkorderId)
    {
        lock (_imports)
            return Task.FromResult(_imports.Where(i => i.WerkorderId == werkorderId && i.Status < 2).OrderBy(i => i.Bron).ThenBy(i => i.Naam).ThenBy(i => i.Versie).Select(Kop).ToList());
    }

    public async Task<int> MaakConceptAsync(int werkorderId, string bron, string naam, int? exportId, IReadOnlyList<ImportBronRegel> regels, int? door)
    {
        var gevonden = await _echt.ZoekOpCodeAsync(regels.Where(r => r.ArtikelId is null).Select(r => r.Code));
        lock (_imports)
        {
            _imports.RemoveAll(i => Zelfde(i, werkorderId, bron, naam) && i.Status == 0);
            var vorige = _imports.LastOrDefault(i => Zelfde(i, werkorderId, bron, naam) && i.Status == 1);
            var genegeerd = vorige?.Regels.Where(r => r.Genegeerd).Select(r => r.Code).ToHashSet(StringComparer.OrdinalIgnoreCase) ?? new();
            var imp = new Imp
            {
                Id = _volgend++, WerkorderId = werkorderId, Bron = bron, Naam = naam, Factor = vorige?.Factor ?? 1,
                Versie = _imports.Where(i => Zelfde(i, werkorderId, bron, naam)).Select(i => i.Versie).DefaultIfEmpty(0).Max() + 1,
                Regels = regels.Select(r => new Reg
                {
                    Id = _volgendeRegel++, ArtikelId = r.ArtikelId ?? (gevonden.TryGetValue(r.Code, out var a) ? a : null), Code = r.Code,
                    Omschrijving = r.Omschrijving, Aantal = r.Aantal, Herkomst = r.Herkomst, HerkomstArtikelId = r.HerkomstArtikelId,
                    Genegeerd = genegeerd.Contains(r.Code),
                }).ToList(),
            };
            _imports.Add(imp);
            return imp.Id;
        }
    }

    public async Task<MateriaalConcept?> ConceptAsync(int importId)
    {
        Imp? imp, vorige;
        lock (_imports)
        {
            imp = _imports.FirstOrDefault(i => i.Id == importId);
            if (imp is null) return null;
            vorige = imp.Status == 0 ? _imports.LastOrDefault(i => Zelfde(i, imp.WerkorderId, imp.Bron, imp.Naam) && i.Status == 1) : null;
        }
        var artikelen = await _echtLijst.ArtikelenAsync(imp.Regels.Concat(vorige?.Regels ?? new()).Where(r => r.ArtikelId is not null).Select(r => r.ArtikelId!.Value));
        List<MateriaalImportRegel> Lijst(Imp i) => i.Regels.Select(r =>
        {
            var a = r.ArtikelId is int id ? artikelen.GetValueOrDefault(id) : null;
            return new MateriaalImportRegel(r.Id, r.ArtikelId, r.Code, r.Omschrijving, r.Aantal, r.Herkomst, r.Genegeerd, a?.Code ?? "", a?.Omschrijving ?? "");
        }).ToList();
        var regels = Lijst(imp);
        return new MateriaalConcept
        {
            Import = Kop(imp), Regels = regels, Vorige = vorige is null ? null : Kop(vorige),
            Verschil = MateriaalImporteren.Verschil(vorige is null ? new() : Lijst(vorige), vorige?.Factor ?? 1, regels, imp.Factor),
        };
    }

    private void Bij(int importId, Action<Imp> doe)
    {
        lock (_imports) { if (_imports.FirstOrDefault(i => i.Id == importId && i.Status == 0) is { } i) doe(i); }
    }

    public Task ZetFactorAsync(int importId, double factor)
    {
        if (factor <= 0) throw new InvalidOperationException("Het aantal keer moet groter dan nul zijn.");
        Bij(importId, i => i.Factor = factor);
        return Task.CompletedTask;
    }

    public Task KoppelAsync(int importId, string code, int artikelId)
    {
        Bij(importId, i => { foreach (var r in i.Regels.Where(r => r.ArtikelId is null && r.Code.Equals(code, StringComparison.OrdinalIgnoreCase))) { r.ArtikelId = artikelId; r.Genegeerd = false; } });
        return Task.CompletedTask;
    }

    public Task NegeerAsync(int importId, string? code, bool negeer)
    {
        Bij(importId, i =>
        {
            foreach (var r in i.Regels.Where(r => code is null ? r.ArtikelId is null : r.Code.Equals(code, StringComparison.OrdinalIgnoreCase))) r.Genegeerd = negeer;
        });
        return Task.CompletedTask;
    }

    public async Task GoedkeurenAsync(int importId, int? door)
    {
        Imp imp; List<int> vorige;
        lock (_imports)
        {
            imp = _imports.FirstOrDefault(i => i.Id == importId && i.Status == 0) ?? throw new InvalidOperationException("Dit concept bestaat niet meer.");
            if (imp.Regels.Any(r => r.ArtikelId is null && !r.Genegeerd)) throw new InvalidOperationException(MySqlMateriaalImportRepository.EerstKoppelen);
            vorige = _imports.Where(i => Zelfde(i, imp.WerkorderId, imp.Bron, imp.Naam) && i.Status == 1).Select(i => i.Id).ToList();
        }
        await _lijst.VervangImportAsync(imp.WerkorderId, imp.Id, imp.Bron, vorige,
            imp.Regels.Where(r => r.ArtikelId is not null && !r.Genegeerd).GroupBy(r => (r.ArtikelId!.Value, r.Herkomst))
               .Select(g => (g.Key.Value, g.Sum(x => x.Aantal) * imp.Factor, g.Key.Herkomst)).ToList());
        lock (_imports)
        {
            foreach (var i in _imports.Where(i => vorige.Contains(i.Id))) i.Status = 2;
            imp.Status = 1; imp.Op = DateTime.Now;
        }
    }

    public Task GooiWegAsync(int importId)
    {
        lock (_imports) _imports.RemoveAll(i => i.Id == importId && i.Status == 0);
        return Task.CompletedTask;
    }

    public async Task TrekInAsync(int importId)
    {
        Imp? imp;
        lock (_imports) imp = _imports.FirstOrDefault(i => i.Id == importId && i.Status == 1);
        if (imp is null) return;
        await _lijst.VervangImportAsync(imp.WerkorderId, 0, imp.Bron, new[] { importId }, new List<(int, double, string)>());
        lock (_imports) imp.Status = 2;
    }
}

public class MySqlMateriaalImportRepository : IMateriaalImportRepository
{
    public const string EerstKoppelen = "Koppel of negeer eerst de regels zonder artikel.";
    private const string Script = "Vullen vanuit Inventor en SEE Electrical kan pas na Materiaallijst_Import_MariaDB.sql.";

    private readonly string _cs;
    private bool _tabellen;
    public MySqlMateriaalImportRepository(string connectionString) => _cs = connectionString;

    private async Task<MySqlConnection> OpenAsync()
    {
        var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        return cn;
    }

    private async Task<bool> TabellenAsync(MySqlConnection cn)
    {
        if (_tabellen) return true;
        await using var cmd = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() " +
            "   AND TABLE_NAME IN ('MateriaalLijst', 'MateriaalRegel', 'MateriaalImport', 'MateriaalImportRegel')", cn);
        _tabellen = Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 4;
        return _tabellen;
    }

    public async Task<bool> AanwezigAsync()
    {
        await using var cn = await OpenAsync();
        return await TabellenAsync(cn);
    }

    private static string S(MySqlDataReader r, int i) => r.IsDBNull(i) ? "" : (r.GetValue(i).ToString() ?? "").Trim();
    private static string Kort(string s, int max) { s = (s ?? "").Trim(); return s.Length > max ? s[..max] : s; }

    private const string KopSelect =
        "SELECT i.`MateriaalImportID`, i.`WerkorderID`, i.`Bron`, i.`Naam`, i.`Versie`, i.`Factor`, i.`Status`, COALESCE(i.`GoedgekeurdOp`, i.`AangemaaktOp`), " +
        "       COALESCE(w.`NaamVoluit`, ''), " +
        "       (SELECT COUNT(*) FROM `MateriaalImportRegel` r WHERE r.`MateriaalImportID` = i.`MateriaalImportID`), " +
        "       (SELECT COUNT(*) FROM `MateriaalImportRegel` r WHERE r.`MateriaalImportID` = i.`MateriaalImportID` AND r.`ArtikelID` IS NULL AND r.`Genegeerd` = 0) " +
        "  FROM `MateriaalImport` i LEFT JOIN `Werknemers` w ON w.`Werknemer-id` = COALESCE(i.`GoedgekeurdDoor`, i.`AangemaaktDoor`) ";

    private static MateriaalImport Kop(MySqlDataReader r)
        => new(r.GetInt32(0), r.GetInt32(1), S(r, 2), S(r, 3), r.GetInt32(4), Convert.ToDouble(r.GetValue(5)), Convert.ToInt32(r.GetValue(6)),
               r.GetDateTime(7), S(r, 8), Convert.ToInt32(r.GetValue(9)), Convert.ToInt32(r.GetValue(10)));

    public async Task<List<MateriaalImport>> ImportsAsync(int werkorderId)
    {
        var lijst = new List<MateriaalImport>();
        await using var cn = await OpenAsync();
        if (!await TabellenAsync(cn)) return lijst;
        await using var cmd = new MySqlCommand(KopSelect + " WHERE i.`WerkorderID` = @w AND i.`Status` IN (0, 1) ORDER BY i.`Bron`, i.`Naam`, i.`Versie`", cn);
        cmd.Parameters.AddWithValue("@w", werkorderId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) lijst.Add(Kop(r));
        return lijst;
    }

    /// <summary>
    /// Artikelen zoeken op een code uit de bron: eerst de aliaslijst (MDEalias), dan de artikelcode, dan de code van de
    /// fabrikant; de laatste twee alleen als er precies één artikel met die code is. Alleen lezen.
    /// </summary>
    public async Task<Dictionary<string, int>> ZoekOpCodeAsync(IEnumerable<string> codes)
    {
        var uit = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var alle = codes.Select(c => (c ?? "").Trim()).Where(c => c.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (alle.Count == 0) return uit;
        await using var cn = await OpenAsync();
        string[] vragen =
        {
            "SELECT m.`Alias`, MAX(m.`MDE_ID`), 1 FROM `MDEalias` m JOIN `Artikelen` a ON a.`ArtikelID` = m.`MDE_ID` WHERE m.`Alias` IN ({0}) GROUP BY m.`Alias`",
            "SELECT a.`ArtikelCodeMDE`, MIN(a.`ArtikelID`), COUNT(*) FROM `Artikelen` a WHERE a.`ArtikelCodeMDE` IN ({0}) GROUP BY a.`ArtikelCodeMDE`",
            "SELECT a.`ArtikelCodeFactory`, MIN(a.`ArtikelID`), COUNT(*) FROM `Artikelen` a WHERE a.`ArtikelCodeFactory` IN ({0}) GROUP BY a.`ArtikelCodeFactory`",
        };
        foreach (var vraag in vragen)
            foreach (var groep in alle.Where(c => !uit.ContainsKey(c)).ToList().Chunk(300))
            {
                await using var cmd = new MySqlCommand(string.Format(vraag, string.Join(",", groep.Select((_, i) => "@p" + i))), cn);
                for (var i = 0; i < groep.Length; i++) cmd.Parameters.AddWithValue("@p" + i, groep[i]);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                    if (!r.IsDBNull(0) && !r.IsDBNull(1) && Convert.ToInt64(r.GetValue(2)) == 1) uit.TryAdd(S(r, 0), Convert.ToInt32(r.GetValue(1)));
            }
        return uit;
    }

    private static async Task<(int Id, double Factor)?> VorigeAsync(MySqlConnection cn, MySqlTransaction? tx, int werkorderId, string bron, string naam)
    {
        await using var cmd = new MySqlCommand(
            "SELECT `MateriaalImportID`, `Factor` FROM `MateriaalImport` WHERE `WerkorderID` = @w AND `Bron` = @b AND `Naam` = @n AND `Status` = 1 " +
            " ORDER BY `Versie` DESC LIMIT 1", cn, tx);
        cmd.Parameters.AddWithValue("@w", werkorderId);
        cmd.Parameters.AddWithValue("@b", bron);
        cmd.Parameters.AddWithValue("@n", naam);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? (r.GetInt32(0), Convert.ToDouble(r.GetValue(1))) : null;
    }

    public async Task<int> MaakConceptAsync(int werkorderId, string bron, string naam, int? exportId, IReadOnlyList<ImportBronRegel> regels, int? door)
    {
        naam = Kort(naam, 200);
        if (regels.Count == 0) throw new InvalidOperationException("Er staat niets in om op de lijst te zetten.");
        var gevonden = await ZoekOpCodeAsync(regels.Where(r => r.ArtikelId is null).Select(r => r.Code));
        await using var cn = await OpenAsync();
        if (!await TabellenAsync(cn)) throw new InvalidOperationException(Script);
        await using var tx = await cn.BeginTransactionAsync();

        // een concept dat er nog stond voor dezelfde bron en naam gaat weg
        await using (var weg = new MySqlCommand(
            "DELETE r FROM `MateriaalImportRegel` r JOIN `MateriaalImport` i ON i.`MateriaalImportID` = r.`MateriaalImportID` " +
            " WHERE i.`WerkorderID` = @w AND i.`Bron` = @b AND i.`Naam` = @n AND i.`Status` = 0; " +
            "DELETE FROM `MateriaalImport` WHERE `WerkorderID` = @w AND `Bron` = @b AND `Naam` = @n AND `Status` = 0", cn, tx))
        {
            weg.Parameters.AddWithValue("@w", werkorderId);
            weg.Parameters.AddWithValue("@b", bron);
            weg.Parameters.AddWithValue("@n", naam);
            await weg.ExecuteNonQueryAsync();
        }

        var vorige = await VorigeAsync(cn, tx, werkorderId, bron, naam);
        var genegeerd = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (vorige is not null)
        {
            await using var cmd = new MySqlCommand("SELECT DISTINCT `Code` FROM `MateriaalImportRegel` WHERE `MateriaalImportID` = @i AND `Genegeerd` = 1", cn, tx);
            cmd.Parameters.AddWithValue("@i", vorige.Value.Id);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) genegeerd.Add(S(r, 0));
        }

        int id;
        await using (var kop = new MySqlCommand(
            "INSERT INTO `MateriaalImport` (`WerkorderID`, `Bron`, `Naam`, `Versie`, `Factor`, `InventorAssemblyExportID`, `Status`, `AangemaaktOp`, `AangemaaktDoor`) " +
            "SELECT @w, @b, @n, COALESCE(MAX(`Versie`), 0) + 1, @f, @e, 0, NOW(), @door FROM `MateriaalImport` WHERE `WerkorderID` = @w AND `Bron` = @b AND `Naam` = @n; " +
            "SELECT LAST_INSERT_ID();", cn, tx))
        {
            kop.Parameters.AddWithValue("@w", werkorderId);
            kop.Parameters.AddWithValue("@b", bron);
            kop.Parameters.AddWithValue("@n", naam);
            kop.Parameters.AddWithValue("@f", vorige?.Factor ?? 1);
            kop.Parameters.AddWithValue("@e", (object?)exportId ?? DBNull.Value);
            kop.Parameters.AddWithValue("@door", (object?)door ?? DBNull.Value);
            id = Convert.ToInt32(await kop.ExecuteScalarAsync());
        }

        foreach (var groep in regels.Chunk(200))
        {
            var sql = new System.Text.StringBuilder(
                "INSERT INTO `MateriaalImportRegel` (`MateriaalImportID`, `ArtikelID`, `Code`, `Omschrijving`, `Aantal`, `Herkomst`, `HerkomstArtikelID`, `Genegeerd`) VALUES ");
            await using var cmd = new MySqlCommand { Connection = cn, Transaction = tx };
            cmd.Parameters.AddWithValue("@i", id);
            for (var k = 0; k < groep.Length; k++)
            {
                var g = groep[k];
                var code = Kort(g.Code, 100);
                sql.Append(k == 0 ? "" : ", ").Append($"(@i, @a{k}, @c{k}, @o{k}, @n{k}, @h{k}, @ha{k}, @g{k})");
                cmd.Parameters.AddWithValue("@a" + k, (object?)(g.ArtikelId ?? (gevonden.TryGetValue(code, out var a) ? a : null)) ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@c" + k, code);
                cmd.Parameters.AddWithValue("@o" + k, Kort(g.Omschrijving, 200));
                cmd.Parameters.AddWithValue("@n" + k, g.Aantal);
                cmd.Parameters.AddWithValue("@h" + k, Kort(g.Herkomst, 200));
                cmd.Parameters.AddWithValue("@ha" + k, (object?)g.HerkomstArtikelId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@g" + k, genegeerd.Contains(code) ? 1 : 0);
            }
            cmd.CommandText = sql.ToString();
            await cmd.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync();
        return id;
    }

    private static async Task<List<MateriaalImportRegel>> RegelsAsync(MySqlConnection cn, int importId)
    {
        var lijst = new List<MateriaalImportRegel>();
        await using var cmd = new MySqlCommand(
            "SELECT r.`MateriaalImportRegelID`, r.`ArtikelID`, r.`Code`, r.`Omschrijving`, r.`Aantal`, r.`Herkomst`, r.`Genegeerd`, " +
            "       COALESCE(a.`ArtikelCodeMDE`, ''), COALESCE(a.`OmschrijvingNL`, '') " +
            "  FROM `MateriaalImportRegel` r LEFT JOIN `Artikelen` a ON a.`ArtikelID` = r.`ArtikelID` " +
            " WHERE r.`MateriaalImportID` = @i ORDER BY r.`Herkomst`, r.`Code`, r.`MateriaalImportRegelID`", cn);
        cmd.Parameters.AddWithValue("@i", importId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            lijst.Add(new MateriaalImportRegel(r.GetInt32(0), r.IsDBNull(1) ? null : r.GetInt32(1), S(r, 2), S(r, 3), Convert.ToDouble(r.GetValue(4)), S(r, 5),
                                               Convert.ToInt32(r.GetValue(6)) != 0, S(r, 7), S(r, 8)));
        return lijst;
    }

    private static async Task<MateriaalImport?> KopAsync(MySqlConnection cn, int importId)
    {
        await using var cmd = new MySqlCommand(KopSelect + " WHERE i.`MateriaalImportID` = @i", cn);
        cmd.Parameters.AddWithValue("@i", importId);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? Kop(r) : null;
    }

    public async Task<MateriaalConcept?> ConceptAsync(int importId)
    {
        await using var cn = await OpenAsync();
        if (!await TabellenAsync(cn)) return null;
        var kop = await KopAsync(cn, importId);
        if (kop is null) return null;
        var regels = await RegelsAsync(cn, importId);
        MateriaalImport? vorige = null;
        var oud = new List<MateriaalImportRegel>();
        if (kop.Concept && await VorigeAsync(cn, null, kop.WerkorderId, kop.Bron, kop.Naam) is { } v)
        {
            vorige = await KopAsync(cn, v.Id);
            oud = await RegelsAsync(cn, v.Id);
        }
        return new MateriaalConcept { Import = kop, Regels = regels, Vorige = vorige, Verschil = MateriaalImporteren.Verschil(oud, vorige?.Factor ?? 1, regels, kop.Factor) };
    }

    private async Task DoeAsync(string sql, params (string Naam, object? Waarde)[] p)
    {
        await using var cn = await OpenAsync();
        if (!await TabellenAsync(cn)) throw new InvalidOperationException(Script);
        await using var cmd = new MySqlCommand(sql, cn);
        foreach (var (naam, waarde) in p) cmd.Parameters.AddWithValue(naam, waarde ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
    }

    private const string InConcept = " AND `MateriaalImportID` IN (SELECT `MateriaalImportID` FROM `MateriaalImport` WHERE `MateriaalImportID` = @i AND `Status` = 0)";

    public Task ZetFactorAsync(int importId, double factor)
        => factor <= 0 ? throw new InvalidOperationException("Het aantal keer moet groter dan nul zijn.")
         : DoeAsync("UPDATE `MateriaalImport` SET `Factor` = @f WHERE `MateriaalImportID` = @i AND `Status` = 0", ("@f", factor), ("@i", importId));

    public Task KoppelAsync(int importId, string code, int artikelId)
        => DoeAsync("UPDATE `MateriaalImportRegel` SET `ArtikelID` = @a, `Genegeerd` = 0 WHERE `Code` = @c AND `ArtikelID` IS NULL" + InConcept,
                    ("@a", artikelId), ("@c", code), ("@i", importId));

    public Task NegeerAsync(int importId, string? code, bool negeer)
        => code is null
         ? DoeAsync("UPDATE `MateriaalImportRegel` SET `Genegeerd` = @g WHERE `ArtikelID` IS NULL" + InConcept, ("@g", negeer ? 1 : 0), ("@i", importId))
         : DoeAsync("UPDATE `MateriaalImportRegel` SET `Genegeerd` = @g WHERE `Code` = @c" + InConcept, ("@g", negeer ? 1 : 0), ("@c", code), ("@i", importId));

    public async Task GoedkeurenAsync(int importId, int? door)
    {
        await using var cn = await OpenAsync();
        if (!await TabellenAsync(cn)) throw new InvalidOperationException(Script);
        var kop = await KopAsync(cn, importId);
        if (kop is null || !kop.Concept) throw new InvalidOperationException("Dit concept bestaat niet meer, of is al goedgekeurd.");
        if (kop.Open > 0) throw new InvalidOperationException(EerstKoppelen);

        await using var tx = await cn.BeginTransactionAsync();
        async Task Doe(string sql)
        {
            await using var cmd = new MySqlCommand(sql, cn, tx);
            cmd.Parameters.AddWithValue("@i", importId);
            cmd.Parameters.AddWithValue("@w", kop.WerkorderId);
            cmd.Parameters.AddWithValue("@b", kop.Bron);
            cmd.Parameters.AddWithValue("@n", kop.Naam);
            cmd.Parameters.AddWithValue("@f", kop.Factor);
            cmd.Parameters.AddWithValue("@door", (object?)door ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }
        const string Vorige = "(SELECT v.`MateriaalImportID` FROM `MateriaalImport` v WHERE v.`WerkorderID` = @w AND v.`Bron` = @b AND v.`Naam` = @n AND v.`Status` = 1)";

        await Doe("INSERT IGNORE INTO `MateriaalLijst` (`WerkorderID`, `AangemaaktOp`, `AangemaaktDoor`) VALUES (@w, NOW(), @door)");
        // de nieuwe regels: per artikel en herkomst, maal de factor
        await Doe("INSERT INTO `MateriaalRegel` (`WerkorderID`, `ArtikelID`, `Aantal`, `Bron`, `MateriaalImportID`, `Herkomst`, `HerkomstArtikelID`, `AangemaaktOp`, `AangemaaktDoor`) " +
                  "SELECT @w, r.`ArtikelID`, SUM(r.`Aantal`) * @f, @b, @i, r.`Herkomst`, MAX(r.`HerkomstArtikelID`), NOW(), @door " +
                  "  FROM `MateriaalImportRegel` r JOIN `Artikelen` a ON a.`ArtikelID` = r.`ArtikelID` " +
                  " WHERE r.`MateriaalImportID` = @i AND r.`Genegeerd` = 0 GROUP BY r.`ArtikelID`, r.`Herkomst` HAVING SUM(r.`Aantal`) > 0");
        // op een bevroren lijst: de prijs van vandaag ...
        await Doe("UPDATE `MateriaalRegel` m JOIN `Artikelen` a ON a.`ArtikelID` = m.`ArtikelID` JOIN `MateriaalLijst` l ON l.`WerkorderID` = m.`WerkorderID` " +
                  "   SET m.`PrijsPerStuk` = " + MySqlMateriaalLijstRepository.PrijsNu + ", m.`PrijsOp` = NOW() " +
                  " WHERE m.`MateriaalImportID` = @i AND l.`PrijsBevrorenOp` IS NOT NULL");
        // ... behalve voor een artikel dat in de vorige versie al stond: dat houdt zijn bevroren prijs
        await Doe("UPDATE `MateriaalRegel` m JOIN (SELECT o.`ArtikelID`, MIN(o.`PrijsOp`) AS op, " +
                  "                                       SUBSTRING_INDEX(GROUP_CONCAT(o.`PrijsPerStuk` ORDER BY o.`PrijsOp`, o.`MateriaalRegelID`), ',', 1) AS prijs " +
                  "                                  FROM `MateriaalRegel` o WHERE o.`MateriaalImportID` IN " + Vorige + " AND o.`Vervallen` = 0 AND o.`PrijsOp` IS NOT NULL " +
                  "                                 GROUP BY o.`ArtikelID`) x ON x.`ArtikelID` = m.`ArtikelID` " +
                  "   SET m.`PrijsPerStuk` = x.prijs, m.`PrijsOp` = x.op WHERE m.`MateriaalImportID` = @i");
        await Doe("UPDATE `MateriaalRegel` SET `Vervallen` = 1, `GewijzigdOp` = NOW(), `GewijzigdDoor` = @door WHERE `Vervallen` = 0 AND `MateriaalImportID` IN " + Vorige);
        await Doe("UPDATE `MateriaalImport` SET `Status` = 2 WHERE `WerkorderID` = @w AND `Bron` = @b AND `Naam` = @n AND `Status` = 1");
        await Doe("UPDATE `MateriaalImport` SET `Status` = 1, `GoedgekeurdOp` = NOW(), `GoedgekeurdDoor` = @door WHERE `MateriaalImportID` = @i");
        await tx.CommitAsync();
    }

    public Task GooiWegAsync(int importId)
        => DoeAsync("DELETE FROM `MateriaalImportRegel` WHERE 1 = 1" + InConcept + "; DELETE FROM `MateriaalImport` WHERE `MateriaalImportID` = @i AND `Status` = 0", ("@i", importId));

    public Task TrekInAsync(int importId)
        => DoeAsync("UPDATE `MateriaalRegel` m JOIN `MateriaalImport` i ON i.`MateriaalImportID` = m.`MateriaalImportID` SET m.`Vervallen` = 1, m.`GewijzigdOp` = NOW() " +
                    " WHERE i.`MateriaalImportID` = @i AND i.`Status` = 1; " +
                    "UPDATE `MateriaalImport` SET `Status` = 2 WHERE `MateriaalImportID` = @i AND `Status` = 1", ("@i", importId));
}
