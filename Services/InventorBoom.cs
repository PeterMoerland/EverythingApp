using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>
/// Een export uit Inventor: een regel in de hoofdtabel InventorAssemblyExport (sinds 26-11-2026; elke export blijft
/// bewaard). Artikel = code en omschrijving van de hoofdsamenstelling, Samenstelling = de bestandsnaam in Inventor.
/// </summary>
public record InventorExport(int Id, int? ArtikelId, string Artikel, string Samenstelling, string Commentaar, int Regels,
                             string Door, DateTime? Op, string Computer, string Uitgave, int? DoorId = null)
{
    /// <summary>Gebruikt (11-12-2026): het aantal regels in artikelsamenstellingen dat deze export als bron heeft
    /// (ArtikelSamenstelling.InventorAssemblyExportID) en in hoeveel samenstellingen. 0 = nog niet geïmporteerd, of
    /// intussen vervangen door een latere export.</summary>
    public int GebruiktRegels { get; init; }
    public int GebruiktIn { get; init; }
    public bool Gebruikt => GebruiktRegels > 0;
}

/// <summary>Een regel van de boom. <see cref="Ouder"/> = het volgnummer van de regel erboven (leeg = de samenstelling zelf).</summary>
public record InventorRegel(int Volgnummer, int? Ouder, int Niveau, int Aantal, int? ArtikelId, bool Samenstelling,
                            string Partnummer, string Omschrijving, string Materiaal, bool? InVault, int? VaultVersie,
                            string ArtikelCode, string ArtikelOmschrijving,
                            int Id = 0, DateTime? Gemaakt = null, DateTime? Bijgewerkt = null)
{
    /// <summary>Het artikel komt niet uit de export zelf maar uit de aliaslijst (MDEalias): de naam van het part is een alias van dat artikel.</summary>
    public bool ViaAlias { get; init; }

    /// <summary>De alias hoort bij dit materiaal (MDEalias.Materiaal, 8-12-2026): naam én materiaal uit Inventor passen.
    /// Zo'n alias gaat voor op het artikel uit de export en op een alias zonder materiaal.</summary>
    public bool AliasMateriaal { get; init; }

    /// <summary>Het bestand in Inventor: GUID + bestandsnaam (kolom InventorReference, sinds 30-11-2026). Leeg bij een
    /// virtuele component, een bestand dat niet te lezen was, of een oudere export.</summary>
    public string Referentie { get; init; } = "";

    /// <summary>Een Content Center-onderdeel (kolom isContentCenter van de add-in, 24-12-2026). Leeg = onbekend: een
    /// oudere export, of een bestand dat niet te lezen was.</summary>
    public bool? ContentCenter { get; init; }

    /// <summary>Deze regel is zelf genegeerd (dummy, wens gebruiker 1-12-2026): de regel uit InventorNegeer.</summary>
    public InventorNegeerRegel? Negeer { get; init; }

    /// <summary>De regel hangt onder een genegeerde samenstelling: de naam daarvan.</summary>
    public string? DummyVia { get; init; }

    /// <summary>Telt niet mee: niet rood in de boom en niet in de artikelsamenstelling.</summary>
    public bool Dummy => Negeer is not null || DummyVia is not null;
}

/// <summary>
/// Een eerdere bestelregel met dezelfde code, om bij een nieuw artikel de omschrijving, de leverancier en de prijs
/// over te nemen (wens gebruiker 1-12-2026). <see cref="Prijs"/> = wat er per eenheid betaald is (na korting).
/// </summary>
public record EerderBesteld(int OrderId, DateTime? Datum, int LeverancierId, string Leverancier, string Partnummer,
                            string Omschrijving, decimal Aantal, string Eenheid, decimal Prijs);

/// <summary>
/// De samenstellingen die uit Inventor zijn geëxporteerd (knop Stuklijst van de Inventor-add-in), om te bekijken in
/// Artikelen ▸ Inventor-boom (wens gebruiker 25-11-2026). Twee tabellen (26-11-2026): InventorAssemblyExport = een
/// regel per export (wie, wanneer, welke samenstelling, commentaar) en InventorAssemblyTree = de boom, met
/// InventorAssemblyExportID als verwijzing. Alleen lezen: artikelsamenstellingen hieruit maken komt later.
/// </summary>
public class InventorBoom
{
    private readonly string? _cs;
    public InventorBoom(IConfiguration config) => _cs = config.GetConnectionString("MDE");

    public bool Beschikbaar => !string.IsNullOrWhiteSpace(_cs) && !_cs!.Contains("REPLACE_");

    private bool _hoofdtabel;

    /// <summary>Staat de hoofdtabel InventorAssemblyExport er (het script van de Inventor-add-in, 26-11-2026)?</summary>
    public async Task<bool> HoofdtabelAanwezigAsync()
    {
        if (_hoofdtabel || !Beschikbaar) return _hoofdtabel;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT (SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'InventorAssemblyExport') " +
            "     + (SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'InventorAssemblyTree' AND COLUMN_NAME = 'InventorAssemblyExportID')", cn);
        return _hoofdtabel = Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 2;
    }

    /// <summary>De exports uit de hoofdtabel, nieuwste eerst.</summary>
    public async Task<List<InventorExport>> ExportsAsync()
    {
        var lijst = new List<InventorExport>();
        if (!await HoofdtabelAanwezigAsync()) return lijst;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        // waar de export gebruikt is: de bronkolom in ArtikelSamenstelling (script van 30-11-2026); zonder de kolom niets
        var gebruik = new Dictionary<int, (int Regels, int In)>();
        try
        {
            await using var g = new MySqlCommand(
                "SELECT `InventorAssemblyExportID`, COUNT(*), COUNT(DISTINCT `ArtikelParentID`) FROM `ArtikelSamenstelling` " +
                " WHERE `InventorAssemblyExportID` IS NOT NULL AND COALESCE(`InventorImport`, 0) <> 0 GROUP BY `InventorAssemblyExportID`", cn);
            await using var gr = await g.ExecuteReaderAsync();
            while (await gr.ReadAsync()) gebruik[Convert.ToInt32(gr.GetValue(0))] = (Convert.ToInt32(gr.GetValue(1)), Convert.ToInt32(gr.GetValue(2)));
        }
        catch (MySqlException ex) when (ex.Number is 1054 or 1146) { }
        await using var cmd = new MySqlCommand(
            "SELECT e.`InventorAssemblyExportID`, e.`ArtikelID`, TRIM(CONCAT_WS(' ', a.`ArtikelCodeMDE`, a.`OmschrijvingNL`)), COALESCE(e.`Samenstelling`, ''), " +
            "       COALESCE(e.`Commentaar`, ''), COALESCE(e.`AantalRegels`, 0), COALESCE(w.`NaamVoluit`, CONCAT_WS(' ', w.`Voornaam`, w.`Achternaam`), ''), " +
            "       e.`CreatedAt`, COALESCE(e.`Computer`, ''), COALESCE(e.`Uitgave`, ''), e.`CreatedBy` " +
            "  FROM `InventorAssemblyExport` e " +
            "  LEFT JOIN `Artikelen` a ON a.`ArtikelID` = e.`ArtikelID` " +
            "  LEFT JOIN `Werknemers` w ON w.`Werknemer-id` = e.`CreatedBy` " +
            " ORDER BY e.`InventorAssemblyExportID` DESC LIMIT 500", cn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            lijst.Add(new InventorExport(r.GetInt32(0), r.IsDBNull(1) ? null : r.GetInt32(1), r.IsDBNull(2) ? "" : r.GetString(2), r.GetString(3), r.GetString(4),
                                         Convert.ToInt32(r.GetValue(5)), r.IsDBNull(6) ? "" : r.GetString(6), r.IsDBNull(7) ? null : r.GetDateTime(7),
                                         r.GetString(8), r.GetString(9), r.IsDBNull(10) ? null : Convert.ToInt32(r.GetValue(10)))
            {
                GebruiktRegels = gebruik.GetValueOrDefault(r.GetInt32(0)).Regels, GebruiktIn = gebruik.GetValueOrDefault(r.GetInt32(0)).In,
            });
        return lijst;
    }

    /// <summary>
    /// Een export wissen, met zijn boom (wens gebruiker 30-11-2026). Alleen de eigen export: de regel moet door deze
    /// werknemer gemaakt zijn, anders een fout. Met <paramref name="ookVanAnderen"/> (Directie, wens Peter 11-12-2026)
    /// mag ook de export van een collega weg. Geeft het aantal gewiste boomregels.
    /// </summary>
    public async Task<int> ExportWissenAsync(int exportId, int werknemerId, bool ookVanAnderen = false)
    {
        if (!Beschikbaar) throw new InvalidOperationException("Er is geen database.");
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var tx = await cn.BeginTransactionAsync();
        await using (var van = new MySqlCommand("SELECT `CreatedBy` FROM `InventorAssemblyExport` WHERE `InventorAssemblyExportID` = @e FOR UPDATE", cn, tx))
        {
            van.Parameters.AddWithValue("@e", exportId);
            var door = await van.ExecuteScalarAsync();
            if (door is null) throw new InvalidOperationException($"Export {exportId} bestaat niet meer.");
            if (!ookVanAnderen && (door is DBNull || Convert.ToInt32(door) != werknemerId)) throw new InvalidOperationException("Je kunt alleen je eigen exports wissen.");
        }
        int regels;
        // de boom eerst zelf weghalen: zo hangt het niet af van de verwijzing in de database (die neemt hem anders ook mee)
        await using (var boom = new MySqlCommand("DELETE FROM `InventorAssemblyTree` WHERE `InventorAssemblyExportID` = @e", cn, tx))
        {
            boom.Parameters.AddWithValue("@e", exportId);
            regels = await boom.ExecuteNonQueryAsync();
        }
        await using (var kop = new MySqlCommand("DELETE FROM `InventorAssemblyExport` WHERE `InventorAssemblyExportID` = @e" + (ookVanAnderen ? "" : " AND `CreatedBy` = @w"), cn, tx))
        {
            kop.Parameters.AddWithValue("@e", exportId);
            kop.Parameters.AddWithValue("@w", werknemerId);
            if (await kop.ExecuteNonQueryAsync() != 1) throw new InvalidOperationException("Wissen is niet gelukt.");   // de transactie wordt dan teruggedraaid
        }
        await tx.CommitAsync();
        return regels;
    }

    /// <summary>De boom van één export, in de volgorde van de boom (ouders voor kinderen).</summary>
    public async Task<List<InventorRegel>> RegelsAsync(int exportId)
    {
        var lijst = new List<InventorRegel>();
        if (!Beschikbaar) return lijst;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        // het bestand uit Inventor (kolom 17), als de kolom er is: daarop wordt een onderdeel genegeerd
        var referentie = await KolomReferentieAsync(cn) ? "COALESCE(t.`InventorReference`, '')" : "''";
        // Content Center-onderdeel (kolom 19), als de add-in die kolom al vult (24-12-2026)
        var contentCenter = await KolomContentCenterAsync(cn) ? "t.`isContentCenter`" : "NULL";
        // Een alias per materiaal (AliasMateriaal_MariaDB.sql, 8-12-2026): "am" = de alias met dezelfde naam en hetzelfde
        // materiaal. Die gaat voor op het ArtikelID in de export (de add-in zocht dat op de naam alleen op) en op de
        // alias zonder materiaal ("al"). Zonder de kolom werkt het zoals voorheen.
        var metMateriaal = await KolomAliasMateriaalAsync(cn);
        var am = metMateriaal
            ? "  LEFT JOIN `MDEalias` am ON COALESCE(t.`Partnumber`, '') <> '' AND COALESCE(t.`Material`, '') <> '' AND am.`MDETranslatorID` = " +
              "       (SELECT MAX(m2.`MDETranslatorID`) FROM `MDEalias` m2 WHERE m2.`Alias` = t.`Partnumber` AND m2.`Materiaal` = t.`Material`) "
            : "";
        var amId = metMateriaal ? "am.`MDE_ID`, " : "";
        var zonderMateriaal = metMateriaal ? " AND COALESCE(m.`Materiaal`, '') = ''" : "";
        await using (var cmd = new MySqlCommand(
            // Een regel zonder ArtikelID waarvan de naam (Partnumber) als alias bij een artikel staat, telt als dat artikel
            // (kolom 16 = via de alias). De export zelf wordt daarvoor niet gewijzigd.
            "SELECT t.`Volgnummer`, t.`ParentVolgnummer`, COALESCE(t.`Level`, 0), COALESCE(t.`Quantity`, 0), COALESCE(" + amId + "t.`ArtikelID`, al.`MDE_ID`), COALESCE(t.`isAssy`, 0), " +
            "       COALESCE(t.`Partnumber`, ''), COALESCE(t.`Description`, ''), COALESCE(t.`Material`, ''), t.`inInVault`, t.`VaultVersion`, " +
            "       COALESCE(a.`ArtikelCodeMDE`, ''), COALESCE(a.`OmschrijvingNL`, ''), t.`InventorAssemblyTreeID`, t.`CreatedAt`, t.`last_updated`, " +
            "       (" + (metMateriaal ? "am.`MDE_ID` IS NOT NULL OR " : "") + "(t.`ArtikelID` IS NULL AND al.`MDE_ID` IS NOT NULL)), " + referentie + ", " +
            (metMateriaal ? "(am.`MDE_ID` IS NOT NULL)" : "0") + ", " + contentCenter +
            "  FROM `InventorAssemblyTree` t " + am +
            "  LEFT JOIN `MDEalias` al ON t.`ArtikelID` IS NULL AND COALESCE(t.`Partnumber`, '') <> '' AND al.`MDETranslatorID` = " +
            "       (SELECT MAX(m.`MDETranslatorID`) FROM `MDEalias` m WHERE m.`Alias` = t.`Partnumber`" + zonderMateriaal + ") " +
            "  LEFT JOIN `Artikelen` a ON a.`ArtikelID` = COALESCE(" + amId + "t.`ArtikelID`, al.`MDE_ID`) " +
            " WHERE t.`InventorAssemblyExportID` = @e ORDER BY t.`Volgnummer`, t.`InventorAssemblyTreeID`", cn))
        {
            cmd.Parameters.AddWithValue("@e", exportId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                lijst.Add(new InventorRegel(
                    r.IsDBNull(0) ? 0 : r.GetInt32(0), r.IsDBNull(1) ? null : r.GetInt32(1), Convert.ToInt32(r.GetValue(2)), Convert.ToInt32(r.GetValue(3)),
                    r.IsDBNull(4) ? null : r.GetInt32(4), Convert.ToInt32(r.GetValue(5)) != 0, r.GetString(6), r.GetString(7), r.GetString(8),
                    r.IsDBNull(9) ? null : Convert.ToInt32(r.GetValue(9)) != 0, r.IsDBNull(10) ? null : r.GetInt32(10), r.GetString(11), r.GetString(12),
                    r.GetInt32(13), r.IsDBNull(14) ? null : r.GetDateTime(14), r.IsDBNull(15) ? null : r.GetDateTime(15))
                    { ViaAlias = Convert.ToInt32(r.GetValue(16)) != 0, Referentie = r.GetString(17).Trim(),
                      AliasMateriaal = Convert.ToInt32(r.GetValue(18)) != 0,
                      ContentCenter = r.IsDBNull(19) ? null : Convert.ToInt32(r.GetValue(19)) != 0 });
        }
        // wat genegeerd is (dummy): zelf, of doordat de regel onder een genegeerde samenstelling hangt
        return InventorNegeren.Bepaal(lijst, await NegeerLijstAsync(cn));
    }

    // ---- onderdelen negeren, "dummy" (wens gebruiker 1-12-2026; tabel InventorNegeer, script InventorNegeer_MariaDB.sql) ----

    private bool _referentie, _negeerTabel;

    /// <summary>Staat de kolom InventorReference in InventorAssemblyTree (script van de Inventor-add-in, 30-11-2026)?</summary>
    private async Task<bool> KolomReferentieAsync(MySqlConnection cn)
    {
        if (_referentie) return true;
        await using var cmd = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'InventorAssemblyTree' AND COLUMN_NAME = 'InventorReference'", cn);
        return _referentie = Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;      // "nee" niet onthouden: het script kan nog gedraaid worden
    }

    private bool _contentCenter;

    /// <summary>Staat de kolom isContentCenter in InventorAssemblyTree (script van de Inventor-add-in, 24-12-2026)?</summary>
    private async Task<bool> KolomContentCenterAsync(MySqlConnection cn)
    {
        if (_contentCenter) return true;
        await using var cmd = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'InventorAssemblyTree' AND COLUMN_NAME = 'isContentCenter'", cn);
        return _contentCenter = Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;      // "nee" niet onthouden: het script kan nog gedraaid worden
    }

    private bool _aliasMateriaal;

    /// <summary>Heeft MDEalias de kolom Materiaal (AliasMateriaal_MariaDB.sql, 8-12-2026)?</summary>
    private async Task<bool> KolomAliasMateriaalAsync(MySqlConnection cn)
    {
        if (_aliasMateriaal) return true;
        await using var cmd = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'MDEalias' AND COLUMN_NAME = 'Materiaal'", cn);
        return _aliasMateriaal = Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;      // "nee" niet onthouden: het script kan nog gedraaid worden
    }

    /// <summary>Kan een alias bij een materiaal horen? Zonder het script kan koppelen per materiaal niet.</summary>
    public async Task<bool> AliasMateriaalAanwezigAsync()
    {
        if (!Beschikbaar) return false;
        if (_aliasMateriaal) return true;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        return await KolomAliasMateriaalAsync(cn);
    }

    private async Task<bool> NegeerTabelAsync(MySqlConnection cn)
    {
        if (_negeerTabel) return true;
        await using var cmd = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'InventorNegeer'", cn);
        return _negeerTabel = Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
    }

    /// <summary>Staat de tabel InventorNegeer er? Zonder kan er niets genegeerd worden; de boom werkt wel.</summary>
    public async Task<bool> NegeerTabelAanwezigAsync()
    {
        if (_negeerTabel || !Beschikbaar) return _negeerTabel;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        return await NegeerTabelAsync(cn);
    }

    /// <summary>Alles wat genegeerd is; leeg zonder de tabel. Het zijn er weinig, dus in één keer.</summary>
    private async Task<List<InventorNegeerRegel>> NegeerLijstAsync(MySqlConnection cn)
    {
        var lijst = new List<InventorNegeerRegel>();
        if (!await NegeerTabelAsync(cn)) return lijst;
        await using var cmd = new MySqlCommand(
            "SELECT n.`InventorNegeerID`, n.`OuderReferentie`, n.`Referentie`, n.`Partnummer`, COALESCE(n.`Reden`, ''), " +
            "       COALESCE(w.`NaamVoluit`, CONCAT_WS(' ', w.`Voornaam`, w.`Achternaam`), ''), n.`Op` " +
            "  FROM `InventorNegeer` n LEFT JOIN `Werknemers` w ON w.`Werknemer-id` = n.`Door` " +
            " ORDER BY n.`InventorNegeerID`", cn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            lijst.Add(new InventorNegeerRegel(r.GetInt32(0), r.GetString(1).Trim(), r.GetString(2).Trim(), r.GetString(3).Trim(), r.GetString(4),
                                              r.IsDBNull(5) ? "" : r.GetString(5), r.IsDBNull(6) ? null : r.GetDateTime(6)));
        return lijst;
    }

    /// <summary>
    /// Een onderdeel negeren: onder één samenstelling (<paramref name="ouderReferentie"/>) of overal (leeg). De sleutel
    /// is het bestand uit Inventor (<paramref name="referentie"/>); zonder bestand de naam. Staat hij er al precies zo
    /// in, dan gebeurt er niets. Geeft de melding voor de gebruiker.
    /// </summary>
    public async Task<string> NegeerAsync(string ouderReferentie, string referentie, string partnummer, string? reden, int? door)
    {
        ouderReferentie = (ouderReferentie ?? "").Trim();
        referentie = (referentie ?? "").Trim();
        partnummer = (partnummer ?? "").Trim();
        reden = (reden ?? "").Trim();
        if (referentie.Length == 0 && partnummer.Length == 0)
            throw new InvalidOperationException("Deze regel heeft geen bestand en geen naam; er is niets om hem aan te herkennen.");
        if (referentie.Length > 200 || ouderReferentie.Length > 200) throw new InvalidOperationException("Het bestandskenmerk uit Inventor is langer dan 200 tekens.");
        if (partnummer.Length > 100)
        {
            if (referentie.Length == 0) throw new InvalidOperationException("De naam is langer dan 100 tekens en past niet in de lijst.");
            partnummer = partnummer[..100];        // met een bestand is de naam alleen ter informatie
        }
        if (reden.Length > 250) reden = reden[..250];
        if (!Beschikbaar) throw new InvalidOperationException("Er is geen database.");

        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        if (!await NegeerTabelAsync(cn)) throw new InvalidOperationException("De tabel InventorNegeer ontbreekt nog: draai eerst InventorNegeer_MariaDB.sql.");

        var waar = ouderReferentie.Length == 0 ? "in elke samenstelling" : "onder deze samenstelling";
        await using (var al = new MySqlCommand(
            "SELECT COUNT(*) FROM `InventorNegeer` WHERE `OuderReferentie` = @o AND `Referentie` = @r AND (@r <> '' OR `Partnummer` = @p)", cn))
        {
            al.Parameters.AddWithValue("@o", ouderReferentie);
            al.Parameters.AddWithValue("@r", referentie);
            al.Parameters.AddWithValue("@p", partnummer);
            if (Convert.ToInt32(await al.ExecuteScalarAsync()) > 0) return $"\"{partnummer}\" was {waar} al genegeerd.";
        }
        await using var cmd = new MySqlCommand(
            "INSERT INTO `InventorNegeer` (`OuderReferentie`, `Referentie`, `Partnummer`, `Reden`, `Door`, `Op`) VALUES (@o, @r, @p, @reden, @d, NOW())", cn);
        cmd.Parameters.AddWithValue("@o", ouderReferentie);
        cmd.Parameters.AddWithValue("@r", referentie);
        cmd.Parameters.AddWithValue("@p", partnummer);
        cmd.Parameters.AddWithValue("@reden", reden.Length > 0 ? (object)reden : DBNull.Value);
        cmd.Parameters.AddWithValue("@d", (object?)door ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
        return $"\"{partnummer}\" wordt {waar} genegeerd (dummy). Herstellen: klik op het ovaal.";
    }

    /// <summary>Een genegeerd onderdeel herstellen: de regel uit InventorNegeer wissen. Geeft false als hij er al niet meer was.</summary>
    public async Task<bool> HerstelAsync(int negeerId)
    {
        if (!Beschikbaar) throw new InvalidOperationException("Er is geen database.");
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        if (!await NegeerTabelAsync(cn)) return false;
        await using var cmd = new MySqlCommand("DELETE FROM `InventorNegeer` WHERE `InventorNegeerID` = @id", cn);
        cmd.Parameters.AddWithValue("@id", negeerId);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private bool? _plaatjes;

    /// <summary>
    /// De plaatjes van alle regels van een export in één keer (voor de miniaturen in de boom): regelnummer -> JPEG.
    /// Leeg als de export geen plaatjes heeft of de kolom Thumbnail er nog niet is.
    /// </summary>
    public async Task<Dictionary<int, byte[]>> PlaatjesAsync(int exportId)
    {
        var uit = new Dictionary<int, byte[]>();
        if (!Beschikbaar) return uit;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        if (_plaatjes != true)
        {
            await using var kolom = new MySqlCommand(
                "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'InventorAssemblyTree' AND COLUMN_NAME = 'Thumbnail'", cn);
            if (Convert.ToInt32(await kolom.ExecuteScalarAsync()) == 0) return uit;
            _plaatjes = true;
        }
        await using var cmd = new MySqlCommand(
            "SELECT `InventorAssemblyTreeID`, `Thumbnail` FROM `InventorAssemblyTree` WHERE `InventorAssemblyExportID` = @e AND `Thumbnail` IS NOT NULL", cn);
        cmd.Parameters.AddWithValue("@e", exportId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            if (r.GetValue(1) is byte[] { Length: > 0 } b) uit[r.GetInt32(0)] = b;
        return uit;
    }

    /// <summary>
    /// Het plaatje van een regel (kolom Thumbnail van InventorAssemblyTree: een JPEG van hooguit 256 px die de
    /// Inventor-add-in sinds 29-11-2026 meegeeft). Null als de regel geen plaatje heeft of de kolom er nog niet is.
    /// Bewust een eigen query per regel: in de lijst van de boom gaat het plaatje niet mee.
    /// </summary>
    public async Task<byte[]?> PlaatjeAsync(int regelId)
    {
        if (!Beschikbaar || _plaatjes == false) return null;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        if (_plaatjes is null)
        {
            await using var kolom = new MySqlCommand(
                "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'InventorAssemblyTree' AND COLUMN_NAME = 'Thumbnail'", cn);
            var erIs = Convert.ToInt32(await kolom.ExecuteScalarAsync()) > 0;
            if (erIs) _plaatjes = true;      // "nee" niet onthouden: het script kan nog gedraaid worden
            else return null;
        }
        await using var cmd = new MySqlCommand("SELECT `Thumbnail` FROM `InventorAssemblyTree` WHERE `InventorAssemblyTreeID` = @id", cn);
        cmd.Parameters.AddWithValue("@id", regelId);
        return await cmd.ExecuteScalarAsync() as byte[];
    }

    /// <summary>
    /// Bestelregels waar deze tekst in het bestelnummer of de omschrijving staat, nieuwste eerst; geannuleerde orders
    /// (status 7) doen niet mee. De prijs is het regeltotaal gedeeld door het aantal, anders de brutoprijs. Alleen lezen.
    /// </summary>
    public async Task<List<EerderBesteld>> EerderBesteldAsync(string zoek, int max = 8)
    {
        var lijst = new List<EerderBesteld>();
        zoek = (zoek ?? "").Trim();
        if (zoek.Length < 2 || !Beschikbaar) return lijst;
        // in een LIKE zijn %, _ en de backslash stuurtekens
        var patroon = "%" + zoek.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT i.`Order-id`, COALESCE(o.`Ordered date`, o.`Creation date`), COALESCE(o.`Supplier`, 0), COALESCE(r.`name`, ''), " +
            "       COALESCE(i.`Partnumber`, ''), COALESCE(i.`Description`, ''), COALESCE(i.`Quantity ordered`, 0), COALESCE(v.`Units`, ''), " +
            "       COALESCE(i.`Grossprice per VE`, 0), COALESCE(i.`Totalprice`, 0) " +
            "  FROM `Orderitems` i " +
            "  JOIN `Orders` o ON o.`Order-id` = i.`Order-id` " +
            "  LEFT JOIN `Relations` r ON r.`id_supplier` = o.`Supplier` " +
            "  LEFT JOIN `VE` v ON v.`VE-ID` = i.`VE-id` " +
            " WHERE (i.`Partnumber` LIKE @p OR i.`Description` LIKE @p) AND COALESCE(o.`Status`, 0) <> 7 " +
            "   AND COALESCE(i.`ToBeDeleted`, 0) = 0 " +
            " ORDER BY (i.`Partnumber` = @x) DESC, i.`Orderitem-id` DESC LIMIT @max", cn);
        cmd.Parameters.AddWithValue("@p", patroon);
        cmd.Parameters.AddWithValue("@x", zoek);
        cmd.Parameters.AddWithValue("@max", max);
        await using var rd = await cmd.ExecuteReaderAsync();
        while (await rd.ReadAsync())
        {
            var aantal = Convert.ToDecimal(rd.GetValue(6));
            var bruto = Convert.ToDecimal(rd.GetValue(8));
            var totaal = Convert.ToDecimal(rd.GetValue(9));
            var prijs = aantal > 0 && totaal > 0 ? Math.Round(totaal / aantal, 4) : bruto;
            lijst.Add(new EerderBesteld(Convert.ToInt32(rd.GetValue(0)), rd.IsDBNull(1) ? null : rd.GetDateTime(1), Convert.ToInt32(rd.GetValue(2)),
                                        rd.GetString(3), rd.GetString(4), rd.GetString(5), aantal, Convert.ToString(rd.GetValue(7)) ?? "", prijs));
        }
        return lijst;
    }

    /// <summary>
    /// De naam van een part uit Inventor als alias bij een artikel zetten (tabel MDEalias, BronToevoeging 'INV', zoals
    /// de oude koppeling in Access). Staat de alias al bij dit artikel, dan gebeurt er niets; staat hij bij een ander
    /// artikel, dan een fout (een alias hoort bij één artikel). Geeft de melding voor de gebruiker.
    /// Met <paramref name="materiaal"/> geldt de alias alleen voor dat materiaal uit Inventor (8-12-2026); dezelfde naam
    /// mag dan per materiaal bij een ander artikel staan (DIN 912 - M4x16: staal en RVS).
    /// </summary>
    public async Task<string> AliasToevoegenAsync(int artikelId, string alias, int? door, string? materiaal = null)
    {
        alias = (alias ?? "").Trim();
        materiaal = string.IsNullOrWhiteSpace(materiaal) ? null : materiaal.Trim();
        if (materiaal is { Length: > 100 }) throw new InvalidOperationException("Het materiaal is langer dan 100 tekens en past niet in de aliaslijst.");
        var voor = materiaal is null ? "" : $" voor materiaal {materiaal}";
        if (alias.Length == 0) throw new InvalidOperationException("Deze regel heeft geen naam om als alias te gebruiken.");
        if (alias.Length > 100) throw new InvalidOperationException("De naam is langer dan 100 tekens en past niet in de aliaslijst.");
        if (!Beschikbaar) throw new InvalidOperationException("Er is geen database.");
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using (var bestaat = new MySqlCommand("SELECT COUNT(*) FROM `Artikelen` WHERE `ArtikelID` = @a", cn))
        {
            bestaat.Parameters.AddWithValue("@a", artikelId);
            if (Convert.ToInt32(await bestaat.ExecuteScalarAsync()) == 0) throw new InvalidOperationException($"Artikel {artikelId} bestaat niet.");
        }
        var kolom = await KolomAliasMateriaalAsync(cn);
        if (materiaal is not null && !kolom)
            throw new InvalidOperationException("Een alias per materiaal kan nog niet: draai eerst het script AliasMateriaal_MariaDB.sql op de database.");
        // dezelfde naam mag er per materiaal één keer staan; een alias zonder materiaal vergelijkt alleen met die zonder
        var zelfde = !kolom ? "" : materiaal is null ? " AND COALESCE(`Materiaal`, '') = ''" : " AND `Materiaal` = @m";
        await using (var al = new MySqlCommand("SELECT `MDE_ID` FROM `MDEalias` WHERE `Alias` = @x" + zelfde + " ORDER BY (`MDE_ID` = @a) DESC LIMIT 1", cn))
        {
            al.Parameters.AddWithValue("@x", alias);
            al.Parameters.AddWithValue("@a", artikelId);
            if (materiaal is not null) al.Parameters.AddWithValue("@m", materiaal);
            var gevonden = await al.ExecuteScalarAsync();
            if (gevonden is not null and not DBNull)
            {
                var bij = Convert.ToInt32(gevonden);
                if (bij == artikelId) return $"\"{alias}\" stond al als alias{voor} bij dit artikel.";
                throw new InvalidOperationException($"\"{alias}\" staat al als alias{voor} bij artikel {bij}. Haal die eerst weg als hij daar niet hoort.");
            }
        }
        await using var cmd = new MySqlCommand(materiaal is null
            ? "INSERT INTO `MDEalias` (`MDE_ID`, `Alias`, `ToegevoegdDoor`, `ToegevoegdOp`, `BronToevoeging`) VALUES (@a, @x, @d, NOW(), 'INV')"
            : "INSERT INTO `MDEalias` (`MDE_ID`, `Alias`, `Materiaal`, `ToegevoegdDoor`, `ToegevoegdOp`, `BronToevoeging`) VALUES (@a, @x, @m, @d, NOW(), 'INV')", cn);
        cmd.Parameters.AddWithValue("@a", artikelId);
        cmd.Parameters.AddWithValue("@x", alias);
        if (materiaal is not null) cmd.Parameters.AddWithValue("@m", materiaal);
        cmd.Parameters.AddWithValue("@d", (object?)door ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
        return $"\"{alias}\" is als alias{voor} toegevoegd.";
    }
}
