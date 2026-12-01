using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>
/// Een export uit Inventor: een regel in de hoofdtabel InventorAssemblyExport (sinds 26-11-2026; elke export blijft
/// bewaard). Artikel = code en omschrijving van de hoofdsamenstelling, Samenstelling = de bestandsnaam in Inventor.
/// </summary>
public record InventorExport(int Id, int? ArtikelId, string Artikel, string Samenstelling, string Commentaar, int Regels,
                             string Door, DateTime? Op, string Computer, string Uitgave, int? DoorId = null);

/// <summary>Een regel van de boom. <see cref="Ouder"/> = het volgnummer van de regel erboven (leeg = de samenstelling zelf).</summary>
public record InventorRegel(int Volgnummer, int? Ouder, int Niveau, int Aantal, int? ArtikelId, bool Samenstelling,
                            string Partnummer, string Omschrijving, string Materiaal, bool? InVault, int? VaultVersie,
                            string ArtikelCode, string ArtikelOmschrijving,
                            int Id = 0, DateTime? Gemaakt = null, DateTime? Bijgewerkt = null)
{
    /// <summary>Het artikel komt niet uit de export zelf maar uit de aliaslijst (MDEalias): de naam van het part is een alias van dat artikel.</summary>
    public bool ViaAlias { get; init; }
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
                                         r.GetString(8), r.GetString(9), r.IsDBNull(10) ? null : Convert.ToInt32(r.GetValue(10))));
        return lijst;
    }

    /// <summary>
    /// Een export wissen, met zijn boom (wens gebruiker 30-11-2026). Alleen de eigen export: de regel moet door deze
    /// werknemer gemaakt zijn, anders een fout. Geeft het aantal gewiste boomregels.
    /// </summary>
    public async Task<int> ExportWissenAsync(int exportId, int werknemerId)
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
            if (door is DBNull || Convert.ToInt32(door) != werknemerId) throw new InvalidOperationException("Je kunt alleen je eigen exports wissen.");
        }
        int regels;
        // de boom eerst zelf weghalen: zo hangt het niet af van de verwijzing in de database (die neemt hem anders ook mee)
        await using (var boom = new MySqlCommand("DELETE FROM `InventorAssemblyTree` WHERE `InventorAssemblyExportID` = @e", cn, tx))
        {
            boom.Parameters.AddWithValue("@e", exportId);
            regels = await boom.ExecuteNonQueryAsync();
        }
        await using (var kop = new MySqlCommand("DELETE FROM `InventorAssemblyExport` WHERE `InventorAssemblyExportID` = @e AND `CreatedBy` = @w", cn, tx))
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
        await using var cmd = new MySqlCommand(
            // Een regel zonder ArtikelID waarvan de naam (Partnumber) als alias bij een artikel staat, telt als dat artikel
            // (kolom 16 = via de alias). De export zelf wordt daarvoor niet gewijzigd.
            "SELECT t.`Volgnummer`, t.`ParentVolgnummer`, COALESCE(t.`Level`, 0), COALESCE(t.`Quantity`, 0), COALESCE(t.`ArtikelID`, al.`MDE_ID`), COALESCE(t.`isAssy`, 0), " +
            "       COALESCE(t.`Partnumber`, ''), COALESCE(t.`Description`, ''), COALESCE(t.`Material`, ''), t.`inInVault`, t.`VaultVersion`, " +
            "       COALESCE(a.`ArtikelCodeMDE`, ''), COALESCE(a.`OmschrijvingNL`, ''), t.`InventorAssemblyTreeID`, t.`CreatedAt`, t.`last_updated`, " +
            "       (t.`ArtikelID` IS NULL AND al.`MDE_ID` IS NOT NULL) " +
            "  FROM `InventorAssemblyTree` t " +
            "  LEFT JOIN `MDEalias` al ON t.`ArtikelID` IS NULL AND COALESCE(t.`Partnumber`, '') <> '' AND al.`MDETranslatorID` = " +
            "       (SELECT MAX(m.`MDETranslatorID`) FROM `MDEalias` m WHERE m.`Alias` = t.`Partnumber`) " +
            "  LEFT JOIN `Artikelen` a ON a.`ArtikelID` = COALESCE(t.`ArtikelID`, al.`MDE_ID`) " +
            " WHERE t.`InventorAssemblyExportID` = @e ORDER BY t.`Volgnummer`, t.`InventorAssemblyTreeID`", cn);
        cmd.Parameters.AddWithValue("@e", exportId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            lijst.Add(new InventorRegel(
                r.IsDBNull(0) ? 0 : r.GetInt32(0), r.IsDBNull(1) ? null : r.GetInt32(1), Convert.ToInt32(r.GetValue(2)), Convert.ToInt32(r.GetValue(3)),
                r.IsDBNull(4) ? null : r.GetInt32(4), Convert.ToInt32(r.GetValue(5)) != 0, r.GetString(6), r.GetString(7), r.GetString(8),
                r.IsDBNull(9) ? null : Convert.ToInt32(r.GetValue(9)) != 0, r.IsDBNull(10) ? null : r.GetInt32(10), r.GetString(11), r.GetString(12),
                r.GetInt32(13), r.IsDBNull(14) ? null : r.GetDateTime(14), r.IsDBNull(15) ? null : r.GetDateTime(15))
                { ViaAlias = Convert.ToInt32(r.GetValue(16)) != 0 });
        return lijst;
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
    /// </summary>
    public async Task<string> AliasToevoegenAsync(int artikelId, string alias, int? door)
    {
        alias = (alias ?? "").Trim();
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
        await using (var al = new MySqlCommand("SELECT `MDE_ID` FROM `MDEalias` WHERE `Alias` = @x ORDER BY (`MDE_ID` = @a) DESC LIMIT 1", cn))
        {
            al.Parameters.AddWithValue("@x", alias);
            al.Parameters.AddWithValue("@a", artikelId);
            var gevonden = await al.ExecuteScalarAsync();
            if (gevonden is not null and not DBNull)
            {
                var bij = Convert.ToInt32(gevonden);
                if (bij == artikelId) return $"\"{alias}\" stond al als alias bij dit artikel.";
                throw new InvalidOperationException($"\"{alias}\" staat al als alias bij artikel {bij}. Haal die eerst weg als hij daar niet hoort.");
            }
        }
        await using var cmd = new MySqlCommand(
            "INSERT INTO `MDEalias` (`MDE_ID`, `Alias`, `ToegevoegdDoor`, `ToegevoegdOp`, `BronToevoeging`) VALUES (@a, @x, @d, NOW(), 'INV')", cn);
        cmd.Parameters.AddWithValue("@a", artikelId);
        cmd.Parameters.AddWithValue("@x", alias);
        cmd.Parameters.AddWithValue("@d", (object?)door ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
        return $"\"{alias}\" is als alias toegevoegd.";
    }
}
