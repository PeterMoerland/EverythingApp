using MySqlConnector;
using EverythingApp.Models;

namespace EverythingApp.Services;

public interface IArtikelRepository
{
    bool Beschikbaar { get; }

    /// <summary>
    /// Zoekt op losse steekwoorden: 'PLC NX 1100' levert alleen artikelen waarin
    /// alle drie voorkomen — in de code, de omschrijving, het merk of het groepspad.
    /// </summary>
    /// <param name="groepIds">
    /// Gekozen uit de boom: de groep zelf plus alles eronder. Het pad is als tekst
    /// niet altijd in de tabel terug te vinden, met id's klopt de selectie altijd.
    /// </param>
    /// <param name="nieuwsteEerst">Aflopend op artikelnummer (laatst aangemaakt boven) in plaats van op code.</param>
    /// <param name="alleSoorten">Maakdelen en koopdelen samen; <paramref name="maakdelen"/> telt dan niet (wens gebruiker 30-11-2026).</param>
    Task<List<ArtikelRegel>> ZoekAsync(string? zoek, string? groepspad, bool maakdelen, int max,
                                       IReadOnlyCollection<int>? groepIds = null, bool nieuwsteEerst = false, bool alleSoorten = false,
                                       bool alleenGewist = false);

    /// <summary>
    /// De artikelen met precies deze code (bestelregel, wens gebruiker 23-11-2026): de MDE-code, de fabrikantcode, het
    /// bestelnummer bij een leverancier, of (een getal) het MDE-nummer. Standaard en maakdelen door elkaar; wat we bij <paramref name="leverancierId"/>
    /// kopen staat bovenaan. Alleen lezen.
    /// </summary>
    /// <param name="begin">Niet precies de code, maar alles waarvan een code zo begint (FN3258 vindt FN3258-42-33).</param>
    Task<List<ArtikelRegel>> ZoekOpCodeAsync(string code, int? leverancierId, int max, bool begin = false);

    Task<Artikel?> GetAsync(int artikelId);
    Task<List<ArtikelGroep>> GetGroepenAsync(int artikelId);

    /// <summary>Alle artikelgroepen, met het aantal artikelen erin. Voor de keuzeboom.</summary>
    Task<List<Groepknoop>> GetGroepenBoomAsync();

    /// <summary>
    /// Waar de boomstructuur vandaan kwam. Alleen om te kunnen zien of de juiste
    /// kolom is gevonden; pas gevuld nadat de boom een keer is opgehaald.
    /// </summary>
    string GroepenHerkomst { get; }

    /// <summary>Bewaart de bewerkbare velden van een artikel.</summary>
    Task BewaarArtikelAsync(Artikel artikel, int? doorWerknemerId);

    /// <summary>
    /// Nieuw artikel (zoals het Access-formulier ArtikelNieuw): code MDE, omschrijving,
    /// merk, fabrikantcode en optioneel een artikelgroep. Geeft het nieuwe ArtikelID.
    /// </summary>
    Task<int> NieuwArtikelAsync(string code, string omschrijving, int? merkId, string? fabrikantCode,
                                int? groepId, int? doorWerknemerId);

    /// <summary>Koppelt een artikel aan een groep, of haalt de koppeling weg.</summary>
    Task ZetGroepAsync(int artikelId, int groepId, bool aan);

    /// <summary>Nieuwe artikelgroep, onder <paramref name="ouderId"/> of als hoofdgroep (null). Levert het nieuwe ArtikelGroepID.</summary>
    Task<int> NieuweGroepAsync(string naam, int? ouderId);

    /// <summary>De merken voor het keuzelijstje, op naam gesorteerd.</summary>
    Task<List<(int Id, string Naam)>> GetMerkenAsync();

    /// <summary>Nieuw merk in de merkentabel; bestaat de naam al (hoofdletterongevoelig), dan dat bestaande ID.</summary>
    Task<int> NieuwMerkAsync(string naam);

    /// <summary>Aliassen uit SEE Electrical en Inventor.</summary>
    Task<List<(string Alias, string Bron)>> GetAliassenAsync(int artikelId);

    /// <summary>Een alias van een artikel weghalen (wens gebruiker 30-11-2026). Geeft het aantal verwijderde regels.</summary>
    Task<int> VerwijderAliasAsync(int artikelId, string alias);

    /// <summary>
    /// De onderdelen waaruit een artikel is samengesteld. Een onderdeel dat zelf
    /// een samenstelling is, kan opnieuw met deze methode worden uitgeklapt.
    /// </summary>
    Task<List<Samenstellingregel>> GetSamenstellingAsync(int artikelId);

    /// <summary>Aantal of opmerking van een regel bijwerken, of een nieuwe toevoegen.</summary>
    Task<int> BewaarSamenstellingregelAsync(int parentId, Samenstellingregel regel);

    Task VerwijderSamenstellingregelAsync(int regelId);
    /// <summary>Alle regels uit een Inventor-import (InventorImport) onder dit artikel wissen; handmatige regels blijven
    /// staan, en de samenstellingen dieper in de boom ook. Geeft het aantal gewiste regels (wens Peter 11-12-2026).</summary>
    Task<int> WisInventorRegelsAsync(int parentId);

    /// <summary>Zet de vlag 'samenstelling' van een artikel aan of uit.</summary>
    Task ZetSamenstellingAsync(int artikelId, bool aan);

    /// <summary>
    /// Legt de inkoopprijs van een artikel vast en berekent daaruit de
    /// verkoopprijs met de toeslag uit de algemene instellingen.
    /// </summary>
    Task ZetKostprijsAsync(int artikelId, decimal kostprijs, decimal toeslagProcent);

    // ---- leveranciers en prijzen (ArtikelSupplier) ----
    Task<List<ArtikelLeverancier>> LeveranciersAsync(int artikelId);
    /// <summary>Alle artikelen die we bij deze leverancier kopen, met onze prijs (voor Artikelen ▸ Solar-prijzen). Alleen lezen.</summary>
    Task<List<LeverancierArtikel>> ArtikelenVanLeverancierAsync(int leverancierId);
    /// <summary>Welke van deze artikelcodes bestaan al (hoofdletters tellen niet), met hun artikel. Voor de controle vooraf bij een reeks nieuwe artikelen.</summary>
    Task<Dictionary<string, int>> BestaandeCodesAsync(IReadOnlyCollection<string> codes);
    /// <summary>Nieuw (Id 0) of bijwerken; geeft het id.</summary>
    Task<int> BewaarLeverancierAsync(ArtikelLeverancier l);
    /// <summary>Alleen de brutoprijs per verpakking en de korting (fractie) van een leveranciersregel vervangen (prijslijst van een leverancier).</summary>
    Task ZetLeveranciersprijsAsync(int artikelSupplierId, decimal prijsPerVe, decimal korting);
    /// <summary>Alleen het artikelnummer van de leverancier in een leveranciersregel vervangen (omnummeren naar het nieuwe nummer van de leverancier).</summary>
    Task ZetLeveranciersnummerAsync(int artikelSupplierId, string artikelnummer);
    Task VerwijderLeverancierAsync(int artikelSupplierId);
    /// <summary>Waar een artikel nog gebruikt wordt (bestelregels, voorraad, samenstellingen, offertes, materiaallijsten…),
    /// met het aantal regels per plek. Voor de vraag bij het wissen (wens Peter 11-12-2026).</summary>
    Task<List<(string Waar, int Aantal)>> ArtikelGebruikAsync(int artikelId);
    /// <summary>Of de kolom Gewist er is (Artikelen_Gewist_MariaDB.sql); zonder kan er niet gewist worden.</summary>
    Task<bool> GewistAanwezigAsync();
    /// <summary>Wanneer en door wie een artikel gewist is; null = niet gewist.</summary>
    Task<(DateTime Op, string Door)?> GewistAsync(int artikelId);
    /// <summary>Een artikel de vlag "gewist" geven: het blijft staan met alles wat eraan hangt, maar komt niet meer voor
    /// bij het zoeken en kiezen van artikelen. De artikelcode blijft bezet.</summary>
    Task WisArtikelAsync(int artikelId, int? doorWerknemerId);
    /// <summary>De vlag "gewist" weer weghalen.</summary>
    Task HerstelArtikelAsync(int artikelId);
    /// <summary>Verpakkingseenheden (tabel VE): id en afkorting, bv. 2 = st.</summary>
    Task<List<Keuze>> VerpakkingseenhedenAsync();
    Task<ArtikelLaatstBesteld?> LaatstBesteldAsync(int artikelId);
    /// <summary>Een regel in ArtikelPrijsHistory (Access: LogKostPrijs); prijstype 0 = kostprijs, 1 = verkoopprijs.</summary>
    Task LogPrijsAsync(int artikelId, decimal prijs, string opmerking, int prijsType, int? door);
    /// <summary>Actuele voorraad (view @VoorraadActueel) en besteld tot nu toe (view @OrderItems_BesteldTotaal), zoals Access.</summary>
    Task<(decimal Actueel, decimal Besteld)> VoorraadEnBesteldAsync(int artikelId);
    /// <summary>Alle bestellingen van dit artikel die echt besteld zijn (met besteldatum), nieuwste eerst.</summary>
    Task<List<ArtikelBestelling>> BestelHistorieAsync(int artikelId);

    /// <summary>
    /// De kostprijs zoals die uit de stuklijst volgt: van een samenstelling de som
    /// van de onderdelen, doorgerekend tot onderin. Voor een gewoon artikel is het
    /// gewoon de vastgestelde kostprijs.
    /// </summary>
    Task<decimal> BerekendeKostprijsAsync(int artikelId);
}

/// <summary>Doet niets — demo-modus zonder live database.</summary>
/// <summary>Een leverancier van een artikel met zijn prijs (tabel ArtikelSupplier; Access: subformulier ArtikelSupplier).</summary>
public class ArtikelLeverancier
{
    public int Id { get; set; }                     // ArtikelSupplierID
    public int ArtikelId { get; set; }
    public int LeverancierId { get; set; }          // SupplierID (Relations.id_supplier)
    public string Leverancier { get; set; } = "";
    public string Artikelnummer { get; set; } = ""; // ArtikelNummerSupplier: het bestelnummer bij de leverancier
    public int? VeId { get; set; }                  // VerpakkingsEenheid (VE.VE-ID, als tekst opgeslagen)
    public decimal StuksPerVe { get; set; } = 1;
    public decimal PrijsPerVe { get; set; }
    public decimal Korting { get; set; }            // als fractie: 0,6 = 60 %
    public bool Voorkeur { get; set; }              // PreferedSupplier

    /// <summary>Zoals Access: prijs per VE / stuks per VE × (1 − korting).</summary>
    public decimal PrijsPerStuk => (StuksPerVe == 0 ? PrijsPerVe : PrijsPerVe / StuksPerVe) * (1 - Korting);
}

/// <summary>Eén bestelling van een artikel (Access: rapport ArtikelBestelHistorie).</summary>
/// <see cref="Prijs"/> = wat er per bestelde eenheid betaald is, na korting (regeltotaal / aantal, anders de brutoprijs).
/// <see cref="Geleverd"/> = wat er van deze regel binnen is (OrderItemsDelivered), <see cref="VeId"/> = de eenheid van de regel.
public record ArtikelBestelling(DateTime? Datum, decimal Aantal, string Eenheid, int OrderId, string Werkorder, string Project,
                                string Klant, string BesteldDoor, string Leverancier, int LeverancierId = 0, decimal Prijs = 0,
                                decimal Geleverd = 0, int? VeId = null, string Bestelnummer = "")
{
    /// <summary>Het aantal dat telt voor de prijs: wat geleverd is, anders wat besteld is (wens Peter 8-12-2026).</summary>
    public decimal Telt => Geleverd > 0 ? Geleverd : Aantal;
}

/// <summary>De laatste bestelling van een artikel (view @LaatstBesteldeArtikelen).</summary>
public record ArtikelLaatstBesteld(decimal Aantal, string Leverancier, DateTime? Op, string Door, int? OrderId, string Voor);

public class GeenArtikelRepository : IArtikelRepository
{
    public bool Beschikbaar => false;
    public Task<List<ArtikelRegel>> ZoekOpCodeAsync(string code, int? leverancierId, int max, bool begin = false) => Task.FromResult(new List<ArtikelRegel>());
    public Task<List<ArtikelRegel>> ZoekAsync(string? zoek, string? groepspad, bool maakdelen, int max,
                                              IReadOnlyCollection<int>? groepIds = null, bool nieuwsteEerst = false, bool alleSoorten = false,
                                              bool alleenGewist = false)
        => Task.FromResult(new List<ArtikelRegel>());
    public Task<Artikel?> GetAsync(int artikelId) => Task.FromResult<Artikel?>(null);
    public Task<List<ArtikelGroep>> GetGroepenAsync(int artikelId) => Task.FromResult(new List<ArtikelGroep>());
    public Task<List<Groepknoop>> GetGroepenBoomAsync() => Task.FromResult(new List<Groepknoop>());
    public string GroepenHerkomst => "geen database";
    public Task BewaarArtikelAsync(Artikel artikel, int? doorWerknemerId) => Task.CompletedTask;
    public Task<int> NieuwArtikelAsync(string code, string omschrijving, int? merkId, string? fabrikantCode,
                                       int? groepId, int? doorWerknemerId) => Task.FromResult(0);
    public Task ZetGroepAsync(int artikelId, int groepId, bool aan) => Task.CompletedTask;
    public Task<int> NieuweGroepAsync(string naam, int? ouderId) => Task.FromResult(0);
    public Task<List<(int Id, string Naam)>> GetMerkenAsync() => Task.FromResult(new List<(int, string)>());
    public Task<int> NieuwMerkAsync(string naam) => Task.FromResult(0);
    public Task<List<(string Alias, string Bron)>> GetAliassenAsync(int artikelId)
        => Task.FromResult(new List<(string, string)>());
    public Task<int> VerwijderAliasAsync(int artikelId, string alias) => Task.FromResult(0);
    public Task<List<Samenstellingregel>> GetSamenstellingAsync(int artikelId)
        => Task.FromResult(new List<Samenstellingregel>());
    public Task<int> BewaarSamenstellingregelAsync(int parentId, Samenstellingregel regel) => Task.FromResult(0);
    public Task VerwijderSamenstellingregelAsync(int regelId) => Task.CompletedTask;
    public Task<int> WisInventorRegelsAsync(int parentId) => Task.FromResult(0);
    public Task ZetSamenstellingAsync(int artikelId, bool aan) => Task.CompletedTask;
    public Task ZetKostprijsAsync(int artikelId, decimal kostprijs, decimal toeslagProcent)
        => Task.CompletedTask;
    public Task<List<ArtikelLeverancier>> LeveranciersAsync(int artikelId) => Task.FromResult(new List<ArtikelLeverancier>());
    public Task<List<LeverancierArtikel>> ArtikelenVanLeverancierAsync(int leverancierId) => Task.FromResult(new List<LeverancierArtikel>());
    public Task<Dictionary<string, int>> BestaandeCodesAsync(IReadOnlyCollection<string> codes) => Task.FromResult(new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase));
    public Task<int> BewaarLeverancierAsync(ArtikelLeverancier l) => Task.FromResult(0);
    public Task ZetLeveranciersprijsAsync(int artikelSupplierId, decimal prijsPerVe, decimal korting) => Task.CompletedTask;
    public Task ZetLeveranciersnummerAsync(int artikelSupplierId, string artikelnummer) => Task.CompletedTask;
    public Task VerwijderLeverancierAsync(int artikelSupplierId) => Task.CompletedTask;
    public Task<List<(string Waar, int Aantal)>> ArtikelGebruikAsync(int artikelId) => Task.FromResult(new List<(string, int)>());
    public Task<bool> GewistAanwezigAsync() => Task.FromResult(false);
    public Task<(DateTime Op, string Door)?> GewistAsync(int artikelId) => Task.FromResult<(DateTime, string)?>(null);
    public Task WisArtikelAsync(int artikelId, int? doorWerknemerId) => Task.CompletedTask;
    public Task HerstelArtikelAsync(int artikelId) => Task.CompletedTask;
    public Task<List<Keuze>> VerpakkingseenhedenAsync() => Task.FromResult(new List<Keuze>());
    public Task<ArtikelLaatstBesteld?> LaatstBesteldAsync(int artikelId) => Task.FromResult<ArtikelLaatstBesteld?>(null);
    public Task LogPrijsAsync(int artikelId, decimal prijs, string opmerking, int prijsType, int? door) => Task.CompletedTask;
    public Task<(decimal Actueel, decimal Besteld)> VoorraadEnBesteldAsync(int artikelId) => Task.FromResult((0m, 0m));
    public Task<List<ArtikelBestelling>> BestelHistorieAsync(int artikelId) => Task.FromResult(new List<ArtikelBestelling>());
    public Task<decimal> BerekendeKostprijsAsync(int artikelId) => Task.FromResult(0m);
}

/// <summary>Artikelen en maakdelen uit de tabel Artikelen.</summary>
public class MySqlArtikelRepository : IArtikelRepository
{
    private readonly string _cs;
    private (string Tabel, string Id, string Naam)? _merken;
    private bool _merkenGezocht;
    private Dictionary<int, string>? _merkNamen;
    private string? _eenheidTabel;

    /// <summary>ArtikelEenheidID voor een nieuw artikel (Productie:StandaardArtikelEenheidId; 2 = stuks).</summary>
    private readonly int _standaardEenheidId;

    public MySqlArtikelRepository(string connectionString, int standaardEenheidId = 2)
    {
        _cs = connectionString;
        _standaardEenheidId = standaardEenheidId;
    }

    public bool Beschikbaar => true;

    private async Task<MySqlConnection> OpenAsync()
    {
        var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        return cn;
    }

    // ============================================================
    //  Merken — tabelnaam is niet zeker, dus die zoeken we één keer op
    // ============================================================
    private async Task<(string Tabel, string Id, string Naam)?> MerkTabelAsync()
    {
        if (_merkenGezocht) return _merken;
        _merkenGezocht = true;

        foreach (var (tabel, id, naam) in new[]
        {
            ("Brands", "BrandID", "Brand"),
            ("Brands", "BrandID", "Name"),
            ("Merken", "MerkID", "Merk"),
            ("Merk", "MerkID", "Omschrijving"),
        })
        {
            try
            {
                await using var cn = await OpenAsync();
                await using var cmd = new MySqlCommand($"SELECT `{id}`, `{naam}` FROM `{tabel}` LIMIT 1", cn);
                await cmd.ExecuteScalarAsync();
                return _merken = (tabel, id, naam);
            }
            catch { /* volgende combinatie proberen */ }
        }
        return _merken = null;
    }

    private async Task<Dictionary<int, string>> MerkNamenAsync()
    {
        if (_merkNamen is not null) return _merkNamen;

        var uit = new Dictionary<int, string>();
        var tabel = await MerkTabelAsync();
        if (tabel is null) return _merkNamen = uit;

        try
        {
            await using var cn = await OpenAsync();
            await using var cmd = new MySqlCommand(
                $"SELECT `{tabel.Value.Id}`, `{tabel.Value.Naam}` FROM `{tabel.Value.Tabel}`", cn);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                if (!r.IsDBNull(0)) uit[r.GetInt32(0)] = r.IsDBNull(1) ? "" : r.GetString(1);
        }
        catch { }

        return _merkNamen = uit;
    }

    // ============================================================
    //  Zoeken
    // ============================================================
    public async Task<List<ArtikelRegel>> ZoekAsync(string? zoek, string? groepspad, bool maakdelen, int max,
                                                    IReadOnlyCollection<int>? groepIds = null, bool nieuwsteEerst = false, bool alleSoorten = false,
                                                    bool alleenGewist = false)
    {
        // '#4528' betekent: dít artikelnummer, verder niet zoeken.
        var kort = (zoek ?? "").Trim();
        if (kort.StartsWith("#") && int.TryParse(kort[1..].Trim(), out var direct))
            return await OpNummerAsync(direct);

        var alle = kort
            .Split(new[] { ' ', '\t', ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w.Trim())
            .Where(w => w.Length > 0)
            .ToList();
        // Alleen woorden van twee tekens of meer tellen mee (wens gebruiker 26-11-2026): in "DIN 912 - M8x45" is het
        // losse streepje geen zoekwoord, en daardoor werd er niets gevonden. Bestaat de zoektekst alleen uit losse
        // tekens, dan tellen ze wel.
        var lang = alle.Where(w => w.Length >= 2).ToList();
        var woorden = (lang.Count > 0 ? lang : alle).Take(6).ToList();

        var merk = await MerkTabelAsync();
        // Is de zoektekst alleen een nummer, dan komt het artikel met dat nummer altijd mee, ook als het aan de andere
        // kant van het vinkje Maakdelen staat (Sjoerd 27-11-2026: een samenstelling werd alleen met # ervoor gevonden).
        // Het getal komt uit int.TryParse en kan dus zo in de query.
        var soort = alleSoorten ? "(1 = 1)" : maakdelen ? "(a.`Maakdeel` <> 0)" : "(a.`Maakdeel` = 0 OR a.`Maakdeel` IS NULL)";
        var delen = new List<string>
        {
            int.TryParse(kort, out var alsNummer) && alsNummer > 0 ? $"({soort} OR a.`ArtikelID` = {alsNummer})" : soort,
        };

        // gewiste artikelen doen niet mee, behalve als er juist om gevraagd wordt (11-12-2026)
        if (await GewistAanwezigAsync()) delen.Add(alleenGewist ? "a.`Gewist` IS NOT NULL" : "a.`Gewist` IS NULL");
        else if (alleenGewist) return new List<ArtikelRegel>();

        // Elk woord moet érgens voorkomen; samen dus een AND van OR's.
        for (var i = 0; i < woorden.Count; i++)
        {
            var stukken = new List<string>
            {
                $"a.`ArtikelCodeMDE` LIKE @w{i}",
                $"a.`ArtikelCodeFactory` LIKE @w{i}",
                $"a.`OmschrijvingNL` LIKE @w{i}",
                $"CAST(a.`ArtikelID` AS CHAR) = @g{i}",
            };

            if (merk is not null)
                stukken.Add($"a.`BrandID` IN (SELECT `{merk.Value.Id}` FROM `{merk.Value.Tabel}` " +
                            $"                WHERE `{merk.Value.Naam}` LIKE @w{i})");

            stukken.Add($"EXISTS (SELECT 1 FROM `ArtikelGroepenLink` l " +
                        $"          JOIN `ArtikelGroep` g ON g.`ArtikelGroepID` = l.`GroupID` " +
                        $"         WHERE l.`ArtikelID` = a.`ArtikelID` " +
                        $"           AND (g.`Omschrijving` LIKE @w{i} OR g.`ParentTree` LIKE @w{i}))");

            delen.Add("(" + string.Join(" OR ", stukken) + ")");
        }

        // Filteren op groep: op de gekozen groep en alles eronder (de id's komen uit
        // de boom), of op tekst als iemand het groepsveld zelf invult. LOCATE in
        // plaats van LIKE, want in een LIKE is de backslash uit de paden een
        // stuurteken en valt hij weg.
        var ids = (groepIds ?? Array.Empty<int>()).Where(i => i > 0).Distinct().Take(2000).ToList();
        if (!string.IsNullOrWhiteSpace(groepspad) || ids.Count > 0)
        {
            var voorwaarden = new List<string>();

            // getallen uit onze eigen boom, dus veilig om zo in de query te zetten
            if (ids.Count > 0) voorwaarden.Add("l2.`GroupID` IN (" + string.Join(",", ids) + ")");

            // Spaties rond de scheiders verschillen per rij ('A\B' tegenover 'A \ B'),
            // dus die laten we bij het vergelijken aan beide kanten weg.
            if (!string.IsNullOrWhiteSpace(groepspad))
                voorwaarden.Add("LOCATE(@groep, REPLACE(g2.`ParentTree`, ' ', '')) > 0");

            delen.Add("EXISTS (SELECT 1 FROM `ArtikelGroepenLink` l2 " +
                      "          JOIN `ArtikelGroep` g2 ON g2.`ArtikelGroepID` = l2.`GroupID` " +
                      "         WHERE l2.`ArtikelID` = a.`ArtikelID` " +
                      "           AND (" + string.Join(" OR ", voorwaarden) + "))");
        }

        var lijst = new List<ArtikelRegel>();
        var namen = await MerkNamenAsync();

        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT a.`ArtikelID`, COALESCE(a.`ArtikelCodeMDE`, ''), " +
            "       COALESCE(a.`OmschrijvingNL`, ''), " +
            "       a.`BrandID`, COALESCE(a.`Material`, ''), COALESCE(a.`Maakdeel`, 0), " +
            "       COALESCE((SELECT GROUP_CONCAT(b.`InventorBewerkingsNaam` ORDER BY FIELD(b.`InventorBewerkingen_id`, a.`Bewerking1`, a.`Bewerking2`, a.`Bewerking3`) SEPARATOR ', ') " +
            "                   FROM `InventorBewerkingen` b WHERE b.`InventorBewerkingen_id` IN (a.`Bewerking1`, a.`Bewerking2`, a.`Bewerking3`)), '') " +
            "  FROM `Artikelen` a " +
            " WHERE " + string.Join(" AND ", delen) +
            (nieuwsteEerst ? " ORDER BY a.`ArtikelID` DESC " : " ORDER BY a.`ArtikelCodeMDE` ") +
            $" LIMIT {Math.Clamp(max, 1, 500)}", cn);

        for (var i = 0; i < woorden.Count; i++)
        {
            cmd.Parameters.AddWithValue("@w" + i, "%" + woorden[i] + "%");
            cmd.Parameters.AddWithValue("@g" + i, woorden[i]);
        }
        if (!string.IsNullOrWhiteSpace(groepspad))
            cmd.Parameters.AddWithValue("@groep", groepspad.Replace(" ", ""));

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var merkId = r.IsDBNull(3) ? (int?)null : Convert.ToInt32(r.GetValue(3));
            lijst.Add(new ArtikelRegel(
                r.GetInt32(0),
                r.IsDBNull(1) ? "" : r.GetString(1),
                r.IsDBNull(2) ? "" : r.GetString(2),
                merkId is not null && namen.TryGetValue(merkId.Value, out var m) ? m : "")
            {
                Materiaal = Convert.ToString(r.GetValue(4)) ?? "",
                Maakdeel = Convert.ToInt32(r.GetValue(5)) != 0,
                Bewerkingen = Convert.ToString(r.GetValue(6)) ?? "",
            });
        }
        return lijst;
    }

    public async Task<List<ArtikelRegel>> ZoekOpCodeAsync(string code, int? leverancierId, int max, bool begin = false)
    {
        var op = begin ? "LIKE" : "=";
        var lijst = new List<ArtikelRegel>();
        var c = (code ?? "").Trim();
        if (c.Length == 0) return lijst;
        var namen = await MerkNamenAsync();
        var zonderGewist = await GewistAanwezigAsync();

        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT a.`ArtikelID`, COALESCE(a.`ArtikelCodeMDE`, ''), COALESCE(a.`OmschrijvingNL`, ''), a.`BrandID` " +
            "  FROM `Artikelen` a " +
            $" WHERE (a.`ArtikelCodeMDE` {op} @c OR a.`ArtikelCodeFactory` {op} @c OR a.`ArtikelID` = @id " +
            $"    OR EXISTS (SELECT 1 FROM `ArtikelSupplier` s WHERE s.`ArtikelID` = a.`ArtikelID` AND s.`ArtikelNummerSupplier` {op} @c)) " +
            (zonderGewist ? " AND a.`Gewist` IS NULL " : "") +
            " ORDER BY EXISTS (SELECT 1 FROM `ArtikelSupplier` s2 WHERE s2.`ArtikelID` = a.`ArtikelID` AND s2.`SupplierID` = @l) DESC, " +
            "          a.`ArtikelID` DESC " +
            $" LIMIT {Math.Clamp(max, 1, 200)}", cn);
        cmd.Parameters.AddWithValue("@c", begin ? c.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%" : c);
        // een getal is ook het MDE-nummer (melding gebruiker 23-11-2026: 34567 gaf niets, de code van dat artikel is FN3258-42-33)
        cmd.Parameters.AddWithValue("@id", int.TryParse(c.TrimStart('#'), out var nr) && nr > 0 ? nr : DBNull.Value);
        cmd.Parameters.AddWithValue("@l", (object?)leverancierId ?? DBNull.Value);

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var merkId = r.IsDBNull(3) ? (int?)null : Convert.ToInt32(r.GetValue(3));
            lijst.Add(new ArtikelRegel(r.GetInt32(0), r.GetString(1), r.GetString(2),
                merkId is not null && namen.TryGetValue(merkId.Value, out var m) ? m : ""));
        }
        return lijst;
    }

    /// <summary>Precies één artikel op zijn MDE-nummer, ongeacht maakdeel of niet.</summary>
    private async Task<List<ArtikelRegel>> OpNummerAsync(int artikelId)
    {
        var lijst = new List<ArtikelRegel>();
        var namen = await MerkNamenAsync();

        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT a.`ArtikelID`, COALESCE(a.`ArtikelCodeMDE`, ''), " +
            "       COALESCE(a.`OmschrijvingNL`, ''), " +
            "       a.`BrandID`, COALESCE(a.`Material`, ''), COALESCE(a.`Maakdeel`, 0), " +
            "       COALESCE((SELECT GROUP_CONCAT(b.`InventorBewerkingsNaam` ORDER BY FIELD(b.`InventorBewerkingen_id`, a.`Bewerking1`, a.`Bewerking2`, a.`Bewerking3`) SEPARATOR ', ') " +
            "                   FROM `InventorBewerkingen` b WHERE b.`InventorBewerkingen_id` IN (a.`Bewerking1`, a.`Bewerking2`, a.`Bewerking3`)), '') " +
            "  FROM `Artikelen` a WHERE a.`ArtikelID` = @id", cn);
        cmd.Parameters.AddWithValue("@id", artikelId);

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var merkId = r.IsDBNull(3) ? (int?)null : Convert.ToInt32(r.GetValue(3));
            lijst.Add(new ArtikelRegel(
                r.GetInt32(0),
                r.IsDBNull(1) ? "" : r.GetString(1),
                r.IsDBNull(2) ? "" : r.GetString(2),
                merkId is not null && namen.TryGetValue(merkId.Value, out var m) ? m : "")
            {
                Materiaal = Convert.ToString(r.GetValue(4)) ?? "",
                Maakdeel = Convert.ToInt32(r.GetValue(5)) != 0,
                Bewerkingen = Convert.ToString(r.GetValue(6)) ?? "",
            });
        }
        return lijst;
    }

    // ============================================================
    //  Eén artikel
    // ============================================================
    public async Task<Artikel?> GetAsync(int artikelId)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT a.*, COALESCE(t.`NaamVoluit`, '') AS ToegDoor, COALESCE(g.`NaamVoluit`, '') AS GewDoor " +
            "  FROM `Artikelen` a " +
            "  LEFT JOIN `Werknemers` t ON t.`Werknemer-id` = a.`ToegevoegdDoor` " +
            "  LEFT JOIN `Werknemers` g ON g.`Werknemer-id` = a.`AangepastDoor` " +
            " WHERE a.`ArtikelID` = @id", cn);
        cmd.Parameters.AddWithValue("@id", artikelId);

        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return null;

        // op naam lezen: de vololgorde van de kolommen doet er dan niet toe
        string S(string k) { try { var v = r[k]; return v is DBNull ? "" : v.ToString() ?? ""; } catch { return ""; } }
        int? I(string k) { try { var v = r[k]; return v is DBNull ? null : Convert.ToInt32(v); } catch { return null; } }
        double? D(string k) { try { var v = r[k]; return v is DBNull ? null : Convert.ToDouble(v); } catch { return null; } }
        decimal? M(string k) { try { var v = r[k]; return v is DBNull ? null : Convert.ToDecimal(v); } catch { return null; } }
        DateTime? T(string k) { try { var v = r[k]; return v is DBNull ? null : Convert.ToDateTime(v); } catch { return null; } }
        bool B(string k) { try { var v = r[k]; return v is not DBNull && Convert.ToInt64(v) != 0; } catch { return false; } }

        var merkId = I("BrandID");
        var namen = await MerkNamenAsync();

        var artikel = new Artikel
        {
            Id = artikelId,
            Code = S("ArtikelCodeMDE"),
            CodeFabrikant = S("ArtikelCodeFactory"),
            MerkId = merkId,
            Merk = merkId is not null && namen.TryGetValue(merkId.Value, out var m) ? m : "",

            OmschrijvingNl = S("OmschrijvingNL"),
            OmschrijvingEn = S("OmschrijvingEN"),
            OmschrijvingFr = S("OmschrijvingFR"),
            Opmerking = S("Opmerking"),

            Ean = S("EANcode"),
            OcCodeOmron = S("OCcodeOmron"),

            Samenstelling = B("Samenstelling"),
            Voorraadartikel = B("Stockpart"),
            Standaard = B("Standaard"),
            InventorPart = B("InventorInkoopDeel"),
            IsProduct = B("isProduct"),
            Webshop = B("WebshopArtikelYN"),
            Uitleenbaar = B("Uitleenbaar"),
            CheckNodig = B("CheckNodig"),

            Kostprijs = M("VastgesteldeKostprijs"),
            VerkoopprijsProject = M("Verkoopprijs project"),
            VerkoopprijsWebshop = M("Verkoopprijs webshop"),
            Schattingsprijs = M("SchattingsKostprijsStuk"),

            MinimumVoorraad = D("MinimumVoorraad"),
            Bestelhoeveelheid = D("BestelHoeveelheid"),
            AantalInVoorraad = D("AantalInVoorraad"),
            Gewicht = D("Gewicht"),
            AantalUitgeleend = I("AantalObjectenUitgeleend"),

            Maakdeel = B("Maakdeel"),
            Bewerking1 = I("Bewerking1"),
            Bewerking2 = I("Bewerking2"),
            Bewerking3 = I("Bewerking3"),
            PlaatdikteMm = D("PlaatdikteInMm"),
            Materiaal = S("Material"),
            InventorReferentie = S("InventorReference"),
            InventorBestand = S("InventorFullFilename"),
            InventorInkoopdeel = B("InventorInkoopDeel"),

            Toegevoegd = T("DatumToegevoegd"),
            ToegevoegdDoor = S("ToegDoor"),
            Gewijzigd = T("DatumLaatsteAanpassing"),
            GewijzigdDoor = S("GewDoor"),
        };

        artikel.Eenheid = await EenheidAsync(I("ArtikelEenheidID"));
        return artikel;
    }

    /// <summary>De eenheid ('st', 'm') bij een ArtikelEenheidID.</summary>
    private async Task<string> EenheidAsync(int? id)
    {
        if (id is null) return "";

        foreach (var tabel in new[] { _eenheidTabel, "VE", "ArtikelEenheid", "Eenheden" })
        {
            if (string.IsNullOrWhiteSpace(tabel)) continue;
            try
            {
                await using var cn = await OpenAsync();
                await using var cmd = new MySqlCommand($"SELECT * FROM `{tabel}` LIMIT 500", cn);
                await using var r = await cmd.ExecuteReaderAsync();

                while (await r.ReadAsync())
                {
                    int? rijId = null;
                    string? naam = null;
                    for (var i = 0; i < r.FieldCount; i++)
                    {
                        var kolom = r.GetName(i);
                        if (rijId is null && kolom.Contains("id", StringComparison.OrdinalIgnoreCase)
                            && !r.IsDBNull(i) && int.TryParse(r.GetValue(i).ToString(), out var v)) rijId = v;
                        if (naam is null && (kolom.Equals("Units", StringComparison.OrdinalIgnoreCase)
                                          || kolom.Equals("Eenheid", StringComparison.OrdinalIgnoreCase)
                                          || kolom.Equals("Omschrijving", StringComparison.OrdinalIgnoreCase))
                            && !r.IsDBNull(i)) naam = r.GetValue(i).ToString();
                    }
                    if (rijId == id && naam is not null)
                    {
                        _eenheidTabel = tabel;
                        return naam;
                    }
                }
            }
            catch { }
        }
        return "";
    }

    public async Task<List<ArtikelGroep>> GetGroepenAsync(int artikelId)
    {
        var lijst = new List<ArtikelGroep>();
        try
        {
            await using var cn = await OpenAsync();
            // DISTINCT: een artikel kan twee keer in dezelfde groep staan (2.323 keer op 8-12-2026); dubbel teruggeven
            // liet het artikelscherm vastlopen (dubbele @key).
            await using var cmd = new MySqlCommand(
                "SELECT DISTINCT g.`ArtikelGroepID`, COALESCE(g.`Omschrijving`, ''), COALESCE(g.`ParentTree`, '') " +
                "  FROM `ArtikelGroepenLink` l " +
                "  JOIN `ArtikelGroep` g ON g.`ArtikelGroepID` = l.`GroupID` " +
                " WHERE l.`ArtikelID` = @id " +
                " ORDER BY g.`ParentTree`", cn);
            cmd.Parameters.AddWithValue("@id", artikelId);

            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                lijst.Add(new ArtikelGroep(r.GetInt32(0), r.GetString(1), r.GetString(2)));
        }
        catch { }
        return lijst;
    }

    // ============================================================
    //  De boom met artikelgroepen
    //
    //  Access bouwt deze boom op de kolom die naar de bovenliggende groep wijst.
    //  Die kolom heet niet overal hetzelfde, dus we zoeken hem één keer op. Lukt
    //  dat niet, dan vallen we terug op het pad in 'ParentTree' — minder
    //  betrouwbaar, want dat pad is niet bij elke rij ingevuld.
    // ============================================================
    private string? _ouderKolom;
    private bool _ouderKolomGezocht;

    public string GroepenHerkomst { get; private set; } = "nog niet opgehaald";

    public async Task<List<Groepknoop>> GetGroepenBoomAsync()
    {
        var rijen = new List<(int Id, string Naam, string Pad, int? Ouder, int Aantal)>();
        try
        {
            await using var cn = await OpenAsync();
            var ouderKolom = await OuderKolomAsync(cn);

            await using var cmd = new MySqlCommand(
                "SELECT g.`ArtikelGroepID`, COALESCE(g.`Omschrijving`, ''), COALESCE(g.`ParentTree`, ''), " +
                (ouderKolom is null ? "NULL" : $"g.`{ouderKolom}`") + ", " +
                "       (SELECT COUNT(*) FROM `ArtikelGroepenLink` l WHERE l.`GroupID` = g.`ArtikelGroepID`) " +
                "  FROM `ArtikelGroep` g " +
                " ORDER BY g.`Omschrijving`", cn);

            // De ouderkolom is geraden; blijkt hij geen getal te bevatten, dan telt
            // die rij gewoon als hoofdgroep in plaats van dat de hele boom sneuvelt.
            int? Ouder(MySqlDataReader lezer)
            {
                if (lezer.IsDBNull(3)) return null;
                try { return Convert.ToInt32(lezer.GetValue(3)); } catch { return null; }
            }

            await using var r = (MySqlDataReader)await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                rijen.Add((r.GetInt32(0), r.GetString(1), r.GetString(2),
                           Ouder(r), Convert.ToInt32(r.GetValue(4))));
        }
        catch (Exception ex)
        {
            GroepenHerkomst = "mislukt: " + ex.Message;
            return new List<Groepknoop>();
        }

        // Wijst minstens één rij naar een bestaande andere groep, dan is die kolom
        // de echte boomstructuur en gebruiken we die.
        var bestaat = rijen.Select(x => x.Id).ToHashSet();
        if (rijen.Any(x => x.Ouder is int o && o != x.Id && bestaat.Contains(o)))
        {
            GroepenHerkomst = $"kolom {_ouderKolom}";
            return BoomOpOuder(rijen);
        }

        GroepenHerkomst = _ouderKolom is null
            ? "ParentTree (geen ouderkolom gevonden)"
            : $"ParentTree (kolom {_ouderKolom} verwijst nergens naar)";
        return BoomOpPad(rijen.Select(x => (x.Id, x.Naam, x.Pad, x.Aantal)).ToList());
    }

    /// <summary>
    /// De boom zoals Access hem toont: elke groep hangt onder de groep waar zijn
    /// ouderkolom naar wijst. Wijst hij nergens heen, dan is het een hoofdgroep.
    /// </summary>
    private static List<Groepknoop> BoomOpOuder(List<(int Id, string Naam, string Pad, int? Ouder, int Aantal)> rijen)
    {
        var opId = rijen.ToDictionary(
            x => x.Id,
            x => new Groepknoop { Id = x.Id, Naam = x.Naam.Trim(), Aantal = x.Aantal, OuderId = x.Ouder });

        var wortels = new List<Groepknoop>();
        foreach (var rij in rijen)
        {
            var knoop = opId[rij.Id];
            if (rij.Ouder is int o && o != rij.Id && opId.TryGetValue(o, out var ouder))
                ouder.Kinderen.Add(knoop);
            else
            {
                knoop.OuderId = null;
                wortels.Add(knoop);
            }
        }

        // Een kringetje (A onder B, B onder A) zou nooit bij een wortel uitkomen en
        // dus onzichtbaar blijven. Wat niet bereikbaar is, hangen we bovenin.
        var bereikt = new HashSet<int>();
        void Pad(Groepknoop k, string boven, int diepte)
        {
            if (!bereikt.Add(k.Id)) return;

            k.Pad = boven.Length == 0 ? k.Naam : boven + "\\" + k.Naam;

            // Terugverwijzingen er hier uit halen, niet verderop: knippen in de lijst
            // waar de aanroeper overheen loopt geeft een fout.
            k.Kinderen.RemoveAll(kind => diepte >= 20 || bereikt.Contains(kind.Id));
            k.Kinderen.Sort((a, b) => string.Compare(a.Naam, b.Naam, StringComparison.OrdinalIgnoreCase));

            foreach (var kind in k.Kinderen) Pad(kind, k.Pad, diepte + 1);
        }

        foreach (var w in wortels) Pad(w, "", 0);

        foreach (var rij in rijen)
        {
            if (bereikt.Contains(rij.Id)) continue;

            var los = opId[rij.Id];
            // eerst losmaken van zijn ouder, anders staat hij straks twee keer in de boom
            if (rij.Ouder is int o && opId.TryGetValue(o, out var ouder)) ouder.Kinderen.Remove(los);

            los.OuderId = null;
            wortels.Add(los);
            Pad(los, "", 0);
        }

        wortels.Sort((a, b) => string.Compare(a.Naam, b.Naam, StringComparison.OrdinalIgnoreCase));
        return wortels;
    }

    /// <summary>Terugval: de boom uit de padtekst in 'ParentTree'.</summary>
    private static List<Groepknoop> BoomOpPad(List<(int Id, string Naam, string Pad, int Aantal)> rijen)
    {
        var scheider = Scheider(rijen.Select(x => x.Pad));

        var opPad = new Dictionary<string, Groepknoop>(StringComparer.OrdinalIgnoreCase);
        var wortels = new List<Groepknoop>();

        // Zorgt dat een pad (en alles erboven) in de boom bestaat en geeft die knoop terug.
        Groepknoop Zorg(string pad)
        {
            if (opPad.TryGetValue(pad, out var bestaand)) return bestaand;

            var knip = pad.LastIndexOf(scheider);
            var knoop = new Groepknoop
            {
                Naam = knip < 0 ? pad : pad[(knip + 1)..],
                Pad = pad,
            };
            opPad[pad] = knoop;

            if (knip <= 0) wortels.Add(knoop);   // <= 0: een pad kan niet met de scheider beginnen
            else
            {
                var ouder = Zorg(pad[..knip]);
                ouder.Kinderen.Add(knoop);
            }
            return knoop;
        }

        foreach (var rij in rijen)
        {
            var pad = VolledigPad(rij.Naam, rij.Pad, scheider);
            if (pad.Length == 0) continue;

            var knoop = Zorg(pad);
            knoop.Id = rij.Id;               // deze groep bestaat echt, dus kiesbaar
            knoop.Aantal = rij.Aantal;
        }

        // ouder-id's invullen en alles alfabetisch zetten
        void Netjes(Groepknoop k, int? ouderId)
        {
            k.OuderId = ouderId;
            k.Kinderen.Sort((a, b) => string.Compare(a.Naam, b.Naam, StringComparison.OrdinalIgnoreCase));
            foreach (var kind in k.Kinderen) Netjes(kind, k.Id == 0 ? ouderId : k.Id);
        }

        wortels.Sort((a, b) => string.Compare(a.Naam, b.Naam, StringComparison.OrdinalIgnoreCase));
        foreach (var w in wortels) Netjes(w, null);
        return wortels;
    }

    /// <summary>
    /// De kolom in ArtikelGroep die naar de bovenliggende groep wijst. Welke naam
    /// dat is weten we niet zeker, dus we kijken welke van de gangbare namen echt
    /// bestaat. Vinden we niets, dan blijft het null en valt de boom terug op het pad.
    /// </summary>
    private async Task<string?> OuderKolomAsync(MySqlConnection cn)
    {
        if (_ouderKolomGezocht) return _ouderKolom;
        _ouderKolomGezocht = true;

        var kandidaten = new[]
        {
            "MemberOfGroup",        // zo heet hij in deze database
            "ParentID", "ParentGroupID", "ParentGroepID", "ParentArtikelGroepID",
            "ArtikelGroepParentID", "OuderID", "HoofdGroepID", "HoofdGroep",
            "BovenliggendeGroepID", "Parent", "ParentGroep", "MemberOf",
        };

        try
        {
            // Alleen kolommen met een getal erin: een naam van de bovenliggende
            // groep in plaats van een verwijzing levert geen boom op.
            await using var cmd = new MySqlCommand(
                "SELECT `COLUMN_NAME` FROM `information_schema`.`COLUMNS` " +
                " WHERE `TABLE_SCHEMA` = DATABASE() AND `TABLE_NAME` = 'ArtikelGroep' " +
                "   AND `DATA_TYPE` IN ('int','bigint','smallint','mediumint','tinyint','decimal')", cn);

            var aanwezig = new List<string>();
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) aanwezig.Add(r.GetString(0));

            _ouderKolom = kandidaten.FirstOrDefault(
                k => aanwezig.Any(a => a.Equals(k, StringComparison.OrdinalIgnoreCase)));

            // niets uit de lijst: dan nog één poging op de vorm van de naam
            _ouderKolom ??= aanwezig.FirstOrDefault(
                a => (a.Contains("parent", StringComparison.OrdinalIgnoreCase)
                   || a.Contains("memberof", StringComparison.OrdinalIgnoreCase))
                  && !a.Contains("tree", StringComparison.OrdinalIgnoreCase));
        }
        catch { _ouderKolom = null; }

        return _ouderKolom;
    }

    public async Task<int> NieuweGroepAsync(string naam, int? ouderId)
    {
        naam = (naam ?? "").Trim();
        if (naam.Length == 0) throw new ArgumentException("Geef de groep een naam.");
        if (naam.IndexOfAny(new[] { '\\', '/', '>', '|' }) >= 0) throw new ArgumentException("Een groepsnaam mag geen \\ / > of | bevatten (dat zijn padscheiders).");

        await using var cn = await OpenAsync();
        var ouderKolom = await OuderKolomAsync(cn);

        // ParentTree = het pad bóven de nieuwe groep (zoals Access het bijhoudt):
        // het volledige pad van de ouder, inclusief de naam van de ouder zelf.
        var boom = "";
        if (ouderId is int o)
        {
            await using var ouder = new MySqlCommand(
                "SELECT COALESCE(`Omschrijving`, ''), COALESCE(`ParentTree`, '') FROM `ArtikelGroep` WHERE `ArtikelGroepID` = @id", cn);
            ouder.Parameters.AddWithValue("@id", o);
            await using var r = await ouder.ExecuteReaderAsync();
            if (!await r.ReadAsync()) throw new InvalidOperationException($"Bovenliggende groep #{o} bestaat niet.");
            var ouderNaam = r.GetString(0).Trim();
            var ouderTree = r.GetString(1).Trim();
            var scheider = Scheider(new[] { ouderTree });
            boom = VolledigPad(ouderNaam, ouderTree, scheider);
        }

        // Dezelfde naam op dezelfde plek is bijna altijd een vergissing.
        await using (var dubbel = new MySqlCommand(
            "SELECT `ArtikelGroepID` FROM `ArtikelGroep` WHERE `Omschrijving` = @naam " +
            (ouderKolom is null ? "" : $"AND COALESCE(`{ouderKolom}`, 0) = @ouder ") + "LIMIT 1", cn))
        {
            dubbel.Parameters.AddWithValue("@naam", naam);
            if (ouderKolom is not null) dubbel.Parameters.AddWithValue("@ouder", ouderId ?? 0);
            var bestaat = await dubbel.ExecuteScalarAsync();
            if (bestaat is not null and not DBNull)
                throw new InvalidOperationException($"Er bestaat hier al een groep '{naam}' (#{bestaat}).");
        }

        await using var cmd = new MySqlCommand(
            "INSERT INTO `ArtikelGroep` SET `Omschrijving` = @naam, `ParentTree` = @tree" +
            (ouderKolom is null ? "" : $", `{ouderKolom}` = @ouder"), cn);
        cmd.Parameters.AddWithValue("@naam", naam);
        cmd.Parameters.AddWithValue("@tree", boom);
        if (ouderKolom is not null) cmd.Parameters.AddWithValue("@ouder", (object?)ouderId ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
        return (int)cmd.LastInsertedId;
    }

    /// <summary>Welk teken de niveaus in het pad scheidt; dat verschilt per database.</summary>
    private static char Scheider(IEnumerable<string> paden)
    {
        var kandidaten = new[] { '\\', '/', '>', '|' };
        var tellingen = kandidaten.ToDictionary(c => c, _ => 0);
        foreach (var pad in paden)
            foreach (var c in pad)
                if (tellingen.ContainsKey(c)) tellingen[c]++;

        var beste = tellingen.OrderByDescending(p => p.Value)
                             .ThenBy(p => Array.IndexOf(kandidaten, p.Key))
                             .First();
        return beste.Value > 0 ? beste.Key : '\\';
    }

    /// <summary>
    /// Haalt lege niveaus uit een pad ('a\\\\b' of '\\a') weg. Zonder dit komen er
    /// naamloze takken in de boom te staan.
    /// </summary>
    private static string Normaliseer(string pad, char scheider)
        => string.Join(scheider, pad.Split(scheider)
                                    .Select(d => d.Trim())
                                    .Where(d => d.Length > 0));

    /// <summary>
    /// Het volledige pad van een groep. Sommige rijen hebben hun eigen naam al
    /// achteraan het pad staan, andere niet — beide gevallen komen hier goed uit.
    /// </summary>
    private static string VolledigPad(string naam, string pad, char scheider)
    {
        // ook de naam zelf normaliseren: die kan de scheider bevatten
        naam = Normaliseer(naam, scheider);
        pad = Normaliseer(pad, scheider);

        if (pad.Length == 0) return naam;
        if (naam.Length == 0) return pad;

        var laatste = pad.Split(scheider).Last();
        return laatste.Equals(naam, StringComparison.OrdinalIgnoreCase)
            ? pad
            : pad + scheider + naam;
    }

    /// <summary>
    /// De onderdelen van een samenstelling. De omschrijving komt bij voorkeur uit
    /// het artikel zelf; staat die er niet, dan die van de samenstellingsregel.
    /// 'IsSamenstelling' vertelt of dit onderdeel verder uit te klappen is.
    /// </summary>
    public async Task<List<Samenstellingregel>> GetSamenstellingAsync(int artikelId)
    {
        var regels = await LeesSamenstellingAsync(artikelId);

        // Een onderdeel dat zelf een samenstelling is, krijgt de prijs die uit zijn
        // eigen stuklijst volgt in plaats van zijn vastgestelde kostprijs.
        var gezien = new HashSet<int>();
        foreach (var regel in regels.Where(r => r.IsSamenstelling))
            regel.Kostprijs = await RekenAsync(regel.ArtikelId, gezien, 0);

        return regels;
    }

    private async Task<List<Samenstellingregel>> LeesSamenstellingAsync(int artikelId)
    {
        var lijst = new List<Samenstellingregel>();

        await using var cn = await OpenAsync();
        var cc = await SamenstellingKolommen.ContentCenterAsync(cn) ? "COALESCE(s.`ContentCenter`, 0)" : "0";
        await using var cmd = new MySqlCommand(
            "SELECT s.`ArtikelSamenstellingID`, s.`ArtikelID`, COALESCE(s.`Aantal`, 0), " +
            "       COALESCE(a.`ArtikelCodeMDE`, ''), " +
            "       COALESCE(NULLIF(a.`OmschrijvingNL`, ''), s.`Omschrijving`, ''), " +
            "       COALESCE(s.`Opmerking`, ''), a.`VastgesteldeKostprijs`, " +
            "       (COALESCE(a.`Samenstelling`, 0) <> 0 AND EXISTS (SELECT 1 FROM `ArtikelSamenstelling` o " +
            "                                         WHERE o.`ArtikelParentID` = s.`ArtikelID`)), " +   // alleen uit te klappen als er onderdelen onder staan (22-12-2026)
            "       COALESCE(s.`InventorImport`, 0), " + cc +
            "  FROM `ArtikelSamenstelling` s " +
            "  LEFT JOIN `Artikelen` a ON a.`ArtikelID` = s.`ArtikelID` " +
            " WHERE s.`ArtikelParentID` = @id " +
            " ORDER BY a.`ArtikelCodeMDE`", cn);
        cmd.Parameters.AddWithValue("@id", artikelId);

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            bool B(int i)
            {
                if (r.IsDBNull(i)) return false;
                try { return Convert.ToInt64(r.GetValue(i)) != 0; } catch { return false; }
            }

            lijst.Add(new Samenstellingregel
            {
                Id = r.GetInt32(0),
                ArtikelId = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1)),
                Aantal = r.IsDBNull(2) ? 0 : Convert.ToDouble(r.GetValue(2)),
                Code = r.IsDBNull(3) ? "" : r.GetString(3),
                Omschrijving = r.IsDBNull(4) ? "" : r.GetString(4),
                Opmerking = r.IsDBNull(5) ? "" : r.GetString(5),
                Kostprijs = r.IsDBNull(6) ? null : Convert.ToDecimal(r.GetValue(6)),
                IsSamenstelling = B(7),
                InventorImport = B(8),
                ContentCenter = B(9),
            });
        }
        return lijst;
    }

    // ============================================================
    //  Stuklijst wijzigen
    // ============================================================
    public async Task<int> BewaarSamenstellingregelAsync(int parentId, Samenstellingregel regel)
    {
        const string velden = "`ArtikelParentID` = @parent, `ArtikelID` = @artikel, " +
                              "`Aantal` = @aantal, `Opmerking` = @opm";

        var sql = regel.Id == 0
            ? $"INSERT INTO `ArtikelSamenstelling` SET {velden}"
            : $"UPDATE `ArtikelSamenstelling` SET {velden} WHERE `ArtikelSamenstellingID` = @id";

        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(sql, cn);
        cmd.Parameters.AddWithValue("@parent", parentId);
        cmd.Parameters.AddWithValue("@artikel", regel.ArtikelId);
        cmd.Parameters.AddWithValue("@aantal", regel.Aantal);
        cmd.Parameters.AddWithValue("@opm", (regel.Opmerking ?? "").Length > 250
            ? regel.Opmerking![..250] : regel.Opmerking ?? "");
        if (regel.Id != 0) cmd.Parameters.AddWithValue("@id", regel.Id);

        await cmd.ExecuteNonQueryAsync();
        return regel.Id == 0 ? (int)cmd.LastInsertedId : regel.Id;
    }

    public async Task<int> WisInventorRegelsAsync(int parentId)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "DELETE FROM `ArtikelSamenstelling` WHERE `ArtikelParentID` = @p AND COALESCE(`InventorImport`, 0) <> 0", cn);
        cmd.Parameters.AddWithValue("@p", parentId);
        return await cmd.ExecuteNonQueryAsync();
    }

    public async Task VerwijderSamenstellingregelAsync(int regelId)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "DELETE FROM `ArtikelSamenstelling` WHERE `ArtikelSamenstellingID` = @id", cn);
        cmd.Parameters.AddWithValue("@id", regelId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task ZetSamenstellingAsync(int artikelId, bool aan)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "UPDATE `Artikelen` SET `Samenstelling` = @aan WHERE `ArtikelID` = @id", cn);
        cmd.Parameters.AddWithValue("@aan", aan ? 1 : 0);
        cmd.Parameters.AddWithValue("@id", artikelId);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// Inkoopprijs vastleggen en de verkoopprijs meteen meeschrijven:
    /// verkoop = inkoop × (1 + toeslag/100). Met een toeslag van 43 wordt
    /// € 1.413,20 dus € 2.020,88 — zoals het nu in Access ook uitkomt.
    /// </summary>
    public async Task ZetKostprijsAsync(int artikelId, decimal kostprijs, decimal toeslagProcent)
    {
        var verkoop = Math.Round(kostprijs * (1 + toeslagProcent / 100m), 2);

        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "UPDATE `Artikelen` SET `VastgesteldeKostprijs` = @kost, " +
            "                       `Verkoopprijs project` = @verkoop " +
            " WHERE `ArtikelID` = @id", cn);
        cmd.Parameters.AddWithValue("@kost", kostprijs);
        cmd.Parameters.AddWithValue("@verkoop", verkoop);
        cmd.Parameters.AddWithValue("@id", artikelId);
        await cmd.ExecuteNonQueryAsync();
    }

    // ============================================================
    //  Leveranciers en prijzen (ArtikelSupplier)
    // ============================================================
    public async Task<List<LeverancierArtikel>> ArtikelenVanLeverancierAsync(int leverancierId)
    {
        var lijst = new List<LeverancierArtikel>();
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT s.`ArtikelID`, COALESCE(a.`ArtikelCodeMDE`, ''), COALESCE(a.`OmschrijvingNL`, ''), COALESCE(s.`ArtikelNummerSupplier`, ''), " +
            "       COALESCE(s.`StuksPerVE`, 1), COALESCE(s.`PrijsPerVE`, 0), COALESCE(s.`Korting`, 0), s.`ArtikelSupplierID` " +
            "  FROM `ArtikelSupplier` s JOIN `Artikelen` a ON a.`ArtikelID` = s.`ArtikelID` " +
            " WHERE s.`SupplierID` = @l ORDER BY a.`ArtikelCodeMDE`, s.`ArtikelSupplierID`", cn);
        cmd.Parameters.AddWithValue("@l", leverancierId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var stuks = Convert.ToDecimal(r.GetValue(4));
            lijst.Add(new LeverancierArtikel(r.GetInt32(0), Convert.ToString(r.GetValue(1)) ?? "", Convert.ToString(r.GetValue(2)) ?? "",
                                             (Convert.ToString(r.GetValue(3)) ?? "").Trim(), stuks > 0 ? stuks : 1,
                                             Convert.ToDecimal(r.GetValue(5)), Convert.ToDecimal(r.GetValue(6)), r.GetInt32(7)));
        }
        return lijst;
    }

    public async Task<Dictionary<string, int>> BestaandeCodesAsync(IReadOnlyCollection<string> codes)
    {
        var gevonden = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (codes.Count == 0) return gevonden;
        await using var cn = await OpenAsync();
        foreach (var groep in codes.Chunk(200))        // in groepen: een selectie kan duizenden regels zijn
        {
            await using var cmd = new MySqlCommand { Connection = cn };
            var namen = new List<string>();
            for (var i = 0; i < groep.Length; i++) { namen.Add("@c" + i); cmd.Parameters.AddWithValue("@c" + i, groep[i]); }
            cmd.CommandText = "SELECT `ArtikelCodeMDE`, `ArtikelID` FROM `Artikelen` WHERE `ArtikelCodeMDE` IN (" + string.Join(",", namen) + ")";
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) gevonden.TryAdd((Convert.ToString(r.GetValue(0)) ?? "").Trim(), r.GetInt32(1));
        }
        return gevonden;
    }

    public async Task<List<ArtikelLeverancier>> LeveranciersAsync(int artikelId)
    {
        var lijst = new List<ArtikelLeverancier>();
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT s.`ArtikelSupplierID`, s.`ArtikelID`, s.`SupplierID`, COALESCE(r.`name`, CONCAT('#', s.`SupplierID`)), " +
            "       COALESCE(s.`ArtikelNummerSupplier`, ''), COALESCE(s.`VerpakkingsEenheid`, ''), COALESCE(s.`StuksPerVE`, 1), " +
            "       COALESCE(s.`PrijsPerVE`, 0), COALESCE(s.`Korting`, 0), COALESCE(s.`PreferedSupplier`, 0) " +
            "  FROM `ArtikelSupplier` s LEFT JOIN `Relations` r ON r.`id_supplier` = s.`SupplierID` " +
            " WHERE s.`ArtikelID` = @a ORDER BY COALESCE(s.`PreferedSupplier`, 0) = 0, r.`name`", cn);
        cmd.Parameters.AddWithValue("@a", artikelId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            lijst.Add(new ArtikelLeverancier
            {
                Id = r.GetInt32(0), ArtikelId = r.GetInt32(1), LeverancierId = r.GetInt32(2), Leverancier = Convert.ToString(r.GetValue(3)) ?? "",
                Artikelnummer = Convert.ToString(r.GetValue(4)) ?? "",
                VeId = int.TryParse(Convert.ToString(r.GetValue(5)), out var ve) ? ve : null,
                StuksPerVe = Convert.ToDecimal(r.GetValue(6)), PrijsPerVe = Math.Round(Convert.ToDecimal(r.GetValue(7)), 4),
                Korting = Math.Round(Convert.ToDecimal(r.GetValue(8)), 6), Voorkeur = Convert.ToInt64(r.GetValue(9)) != 0,
            });
        return lijst;
    }

    public async Task<int> BewaarLeverancierAsync(ArtikelLeverancier l)
    {
        const string velden =
            "`ArtikelID` = @a, `SupplierID` = @s, `ArtikelNummerSupplier` = @nr, `VerpakkingsEenheid` = @ve, " +
            "`StuksPerVE` = @st, `PrijsPerVE` = @p, `Korting` = @k, `PreferedSupplier` = @vk";
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(l.Id == 0
            ? $"INSERT INTO `ArtikelSupplier` SET {velden}"
            : $"UPDATE `ArtikelSupplier` SET {velden} WHERE `ArtikelSupplierID` = @id", cn);
        cmd.Parameters.AddWithValue("@a", l.ArtikelId);
        cmd.Parameters.AddWithValue("@s", l.LeverancierId);
        cmd.Parameters.AddWithValue("@nr", string.IsNullOrWhiteSpace(l.Artikelnummer) ? DBNull.Value : l.Artikelnummer.Trim()[..Math.Min(100, l.Artikelnummer.Trim().Length)]);
        cmd.Parameters.AddWithValue("@ve", l.VeId is int ve ? ve.ToString() : DBNull.Value);
        cmd.Parameters.AddWithValue("@st", (double)(l.StuksPerVe == 0 ? 1 : l.StuksPerVe));
        cmd.Parameters.AddWithValue("@p", (double)l.PrijsPerVe);
        cmd.Parameters.AddWithValue("@k", (double)l.Korting);
        cmd.Parameters.AddWithValue("@vk", l.Voorkeur ? -1 : 0);     // Access schrijft -1 voor waar
        if (l.Id != 0) cmd.Parameters.AddWithValue("@id", l.Id);
        await cmd.ExecuteNonQueryAsync();
        if (l.Id == 0) l.Id = (int)cmd.LastInsertedId;
        return l.Id;
    }

    public async Task ZetLeveranciersprijsAsync(int artikelSupplierId, decimal prijsPerVe, decimal korting)
    {
        if (artikelSupplierId <= 0) throw new ArgumentException("Deze regel heeft geen id.");
        if (prijsPerVe <= 0 || korting is < 0 or >= 1) throw new ArgumentException("De nieuwe prijs of korting is niet geldig.");
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand("UPDATE `ArtikelSupplier` SET `PrijsPerVE` = @p, `Korting` = @k WHERE `ArtikelSupplierID` = @id", cn);
        cmd.Parameters.AddWithValue("@p", (double)prijsPerVe);
        cmd.Parameters.AddWithValue("@k", (double)korting);
        cmd.Parameters.AddWithValue("@id", artikelSupplierId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task ZetLeveranciersnummerAsync(int artikelSupplierId, string artikelnummer)
    {
        var nr = (artikelnummer ?? "").Trim();
        if (artikelSupplierId <= 0) throw new ArgumentException("Deze regel heeft geen id.");
        if (nr.Length is 0 or > 100) throw new ArgumentException("Het nieuwe artikelnummer is leeg of te lang.");
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand("UPDATE `ArtikelSupplier` SET `ArtikelNummerSupplier` = @nr WHERE `ArtikelSupplierID` = @id", cn);
        cmd.Parameters.AddWithValue("@nr", nr);
        cmd.Parameters.AddWithValue("@id", artikelSupplierId);
        await cmd.ExecuteNonQueryAsync();
    }

    // Plekken waar een artikel "gebruikt" is; de vraag bij het wissen noemt ze (11-12-2026).
    // Een tabel of kolom die in deze database niet bestaat (een script dat nog niet gedraaid is) telt als niet gebruikt.
    private static readonly (string Tabel, string Kolom, string Waar)[] ArtikelGebruik =
    {
        ("Orderitems", "MDE_ID", "bestelregels"), ("PakbonItem", "MDE_ID", "pakbonregels"),
        ("OrderBatch", "Artikel_ID", "regels in de orderbatch"), ("OrderScan", "Artikel-ID", "orderscans"),
        ("VoorraadMutaties", "ArtikelID", "voorraadmutaties"),
        ("ProjectMaterials", "ArtikelID", "projectmaterialen"), ("ProjectMaterialsDelivered", "ArtikelID", "geleverde projectmaterialen"),
        ("VerkoopOrderRegels", "ArtikelID", "verkooporderregels"), ("OfferteMateriaal", "MDEID", "offerteregels"),
        ("MateriaalRegel", "ArtikelID", "regels op een materiaallijst"), ("MateriaalRegel", "HerkomstArtikelID", "regels op een materiaallijst (herkomst)"),
        ("MateriaalImportRegel", "ArtikelID", "regels in een materiaalimport"), ("MateriaalImportRegel", "HerkomstArtikelID", "regels in een materiaalimport (herkomst)"),
        ("MateriaalReservering", "ArtikelID", "reserveringen"), ("MateriaalDekking", "ArtikelID", "dekkingen van materiaal"),
        ("ArtikelSamenstelling", "ArtikelID", "samenstellingen waar het in zit"), ("ArtikelSamenstelling", "ArtikelParentID", "onderdelen in de eigen samenstelling"),
        ("Producten", "ArtikelID", "producten"), ("ProductNameExtra", "ArtikelID", "productnamen"),
        ("ProductOpbouwOnderdelen", "ArtikelID", "onderdelen in een productopbouw"), ("ProductOpbouwStuklijstStand", "ArtikelID", "stuklijststanden van een productopbouw"),
        ("OpbouwParts", "ArtikelID", "opbouwonderdelen"), ("OpbouwGereedschap", "ArtikelID", "opbouwgereedschap"),
        ("KlantPrijsafspraken", "ArtikelID", "prijsafspraken met klanten"), ("Kabelconfiguraties", "ArtikelID", "kabelconfiguraties"),
        ("InventorAssemblyTree", "ArtikelID", "regels in een Inventor-export"), ("InventorAssemblyExport", "ArtikelID", "Inventor-exports"),
        ("InventorCollectParts", "MDE_ID", "regels in Collect Parts"), ("InventorProjectBOM_Items", "MDEid", "regels in een Inventor-projectstuklijst"),
        ("SeeImportTags", "MDEid", "tags uit SEE Electrical"), ("SolarPrijsLog", "ArtikelID", "regels in het Solar-prijslogboek"),
    };

    public async Task<List<(string Waar, int Aantal)>> ArtikelGebruikAsync(int artikelId)
    {
        await using var cn = await OpenAsync();
        return await ArtikelGebruikAsync(cn, null, artikelId);
    }

    private static async Task<List<(string Waar, int Aantal)>> ArtikelGebruikAsync(MySqlConnection cn, MySqlTransaction? tx, int artikelId)
    {
        var uit = new List<(string, int)>();
        foreach (var (tabel, kolom, waar) in ArtikelGebruik)
        {
            try
            {
                await using var cmd = new MySqlCommand($"SELECT COUNT(*) FROM `{tabel}` WHERE `{kolom}` = @id", cn, tx);
                cmd.Parameters.AddWithValue("@id", artikelId);
                var n = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                if (n > 0) uit.Add((waar, n));
            }
            catch (MySqlException ex) when (ex.Number is 1146 or 1054) { }     // tabel of kolom bestaat hier niet
        }
        // voorraad of uitgeleend volgens het artikel zelf
        await using (var cmd = new MySqlCommand(
            "SELECT IFNULL(`AantalInVoorraad`,0), IFNULL(`AantalObjectenUitgeleend`,0) FROM `Artikelen` WHERE `ArtikelID` = @id", cn, tx))
        {
            cmd.Parameters.AddWithValue("@id", artikelId);
            await using var rd = await cmd.ExecuteReaderAsync();
            if (await rd.ReadAsync())
            {
                var voorraad = Convert.ToDecimal(rd.GetValue(0));
                var uitgeleend = Convert.ToDecimal(rd.GetValue(1));
                if (voorraad != 0) uit.Add(("stuks op voorraad", (int)Math.Ceiling(Math.Abs(voorraad))));
                if (uitgeleend != 0) uit.Add(("stuks uitgeleend", (int)Math.Ceiling(Math.Abs(uitgeleend))));
            }
        }
        return uit;
    }

    // De vlag "gewist" (Artikelen_Gewist_MariaDB.sql, 11-12-2026): een gewist artikel blijft in de database staan, met
    // alles wat eraan hangt, maar komt niet meer voor bij het zoeken en kiezen van artikelen. Zonder de kolom werkt
    // alles zoals voorheen en kan er niet gewist worden.
    private bool? _gewistKolom;
    public async Task<bool> GewistAanwezigAsync()
    {
        if (_gewistKolom is bool b) return b;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'Artikelen' AND COLUMN_NAME = 'Gewist'", cn);
        var er = Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        if (er) _gewistKolom = true;            // "nee" niet onthouden: het script kan intussen gedraaid zijn
        return er;
    }

    public async Task<(DateTime Op, string Door)?> GewistAsync(int artikelId)
    {
        if (!await GewistAanwezigAsync()) return null;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT a.`Gewist`, COALESCE(w.`NaamVoluit`, '') FROM `Artikelen` a " +
            "  LEFT JOIN `Werknemers` w ON w.`Werknemer-id` = a.`GewistDoor` WHERE a.`ArtikelID` = @id", cn);
        cmd.Parameters.AddWithValue("@id", artikelId);
        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync() || r.IsDBNull(0)) return null;
        return (r.GetDateTime(0), r.GetString(1));
    }

    public async Task WisArtikelAsync(int artikelId, int? doorWerknemerId)
    {
        if (!await GewistAanwezigAsync())
            throw new InvalidOperationException("De kolom Gewist ontbreekt nog; draai eerst Artikelen_Gewist_MariaDB.sql.");
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "UPDATE `Artikelen` SET `Gewist` = NOW(), `GewistDoor` = @door WHERE `ArtikelID` = @id AND `Gewist` IS NULL", cn);
        cmd.Parameters.AddWithValue("@id", artikelId);
        cmd.Parameters.AddWithValue("@door", (object?)doorWerknemerId ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task HerstelArtikelAsync(int artikelId)
    {
        if (!await GewistAanwezigAsync()) return;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "UPDATE `Artikelen` SET `Gewist` = NULL, `GewistDoor` = NULL WHERE `ArtikelID` = @id", cn);
        cmd.Parameters.AddWithValue("@id", artikelId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task VerwijderLeverancierAsync(int artikelSupplierId)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand("DELETE FROM `ArtikelSupplier` WHERE `ArtikelSupplierID` = @id", cn);
        cmd.Parameters.AddWithValue("@id", artikelSupplierId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<List<Keuze>> VerpakkingseenhedenAsync()
    {
        var lijst = new List<Keuze>();
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand("SELECT `VE-ID`, COALESCE(`Units`, '') FROM `VE` ORDER BY `Units`", cn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) lijst.Add(new Keuze(r.GetInt32(0), Convert.ToString(r.GetValue(1)) ?? ""));
        return lijst;
    }

    public async Task<ArtikelLaatstBesteld?> LaatstBesteldAsync(int artikelId)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT COALESCE(`LaatstBesteldAantal`, 0), COALESCE(`LaatstBesteldBij`, ''), `LaatstBesteldOp`, COALESCE(`LaatstBesteldDoor`, ''), " +
            "       `OrderID`, COALESCE(`LaatstBesteldVoor`, '') FROM `@LaatstBesteldeArtikelen` WHERE `MDE_ID` = @a LIMIT 1", cn);
        cmd.Parameters.AddWithValue("@a", artikelId);
        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return null;
        return new ArtikelLaatstBesteld(Convert.ToDecimal(r.GetValue(0)), Convert.ToString(r.GetValue(1)) ?? "",
                                        r.IsDBNull(2) ? null : r.GetDateTime(2), Convert.ToString(r.GetValue(3)) ?? "",
                                        r.IsDBNull(4) ? null : Convert.ToInt32(r.GetValue(4)), Convert.ToString(r.GetValue(5)) ?? "");
    }

    public async Task LogPrijsAsync(int artikelId, decimal prijs, string opmerking, int prijsType, int? door)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "INSERT INTO `ArtikelPrijsHistory` (`ArtikelID`, `Kostprijs`, `AanpassingOp`, `AanpassingDoor`, `Opmerking`, `PrijsType`) " +
            "VALUES (@a, @p, NOW(), @door, @o, @t)", cn);
        cmd.Parameters.AddWithValue("@a", artikelId);
        cmd.Parameters.AddWithValue("@p", (double)Math.Round(prijs, 4));
        cmd.Parameters.AddWithValue("@door", (object?)door ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@o", opmerking.Length > 100 ? opmerking[..100] : opmerking);
        cmd.Parameters.AddWithValue("@t", prijsType);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<(decimal Actueel, decimal Besteld)> VoorraadEnBesteldAsync(int artikelId)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT COALESCE((SELECT `ActueleVoorraad` FROM `@VoorraadActueel` WHERE `ArtikelID` = @a LIMIT 1), 0), " +
            "       COALESCE((SELECT SUM(`AantalInBestelling`) FROM `@OrderItems_BesteldTotaal` WHERE `MDE_ID` = @a), 0)", cn);
        cmd.Parameters.AddWithValue("@a", artikelId);
        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return (0, 0);
        return (Convert.ToDecimal(r.GetValue(0)), Convert.ToDecimal(r.GetValue(1)));
    }

    public async Task<List<ArtikelBestelling>> BestelHistorieAsync(int artikelId)
    {
        var lijst = new List<ArtikelBestelling>();
        await using var cn = await OpenAsync();
        // Zoals het Access-rapport ArtikelBestelHistorie (daar via inner joins: alleen wat iemand bestelde); hier LEFT JOIN
        // zodat een bestelling zonder werkorder of eenheid niet wegvalt.
        await using var cmd = new MySqlCommand(
            "SELECT o.`Ordered date`, COALESCE(i.`Quantity ordered`, 0), COALESCE(ve.`Units`, ''), o.`Order-id`, " +
            "       COALESCE(v.`Werkordernummer`, ''), COALESCE(v.`FullProjectName`, ''), COALESCE(v.`Klant`, ''), " +
            "       COALESCE(w.`NaamVoluit`, ''), COALESCE(r.`name`, ''), COALESCE(o.`Supplier`, 0), " +
            "       COALESCE(i.`Grossprice per VE`, 0), COALESCE(i.`Totalprice`, 0), " +
            "       COALESCE((SELECT SUM(d.`Quantity delivered`) FROM `OrderItemsDelivered` d WHERE d.`OrderItem-id` = i.`Orderitem-id`), 0), i.`VE-id`, " +
            "       COALESCE(i.`Partnumber`, '') " +
            "  FROM `Orderitems` i " +
            "  JOIN `Orders` o ON o.`Order-id` = i.`Order-id` " +
            "  LEFT JOIN `@VW_Full_OrderData` v ON v.`Werkbon-id` = o.`Workorder-id` " +
            "  LEFT JOIN `VE` ve ON ve.`VE-ID` = i.`VE-id` " +
            "  LEFT JOIN `Werknemers` w ON w.`Werknemer-id` = o.`Ordered by` " +
            "  LEFT JOIN `Relations` r ON r.`id_supplier` = o.`Supplier` " +
            // Ook orderregels die nooit aan het artikel gekoppeld zijn (MDE_ID leeg; 24.822 van de 76.074 op 8-12-2026), als
            // het partnummer op de regel de artikelcode is, of het artikelnummer van een leverancier van dit artikel bij
            // een order van die leverancier (wens Peter 8-12-2026, artikel 56112 / EVS-NET-E).
            " WHERE o.`Ordered date` IS NOT NULL AND (i.`MDE_ID` = @a " +
            "    OR (i.`MDE_ID` IS NULL AND i.`Partnumber` <> '' AND ( " +
            "          i.`Partnumber` = (SELECT a.`ArtikelCodeMDE` FROM `Artikelen` a WHERE a.`ArtikelID` = @a) " +
            "       OR EXISTS (SELECT 1 FROM `ArtikelSupplier` s WHERE s.`ArtikelID` = @a AND s.`SupplierID` = o.`Supplier` " +
            "                     AND s.`ArtikelNummerSupplier` = i.`Partnumber`)))) " +
            " ORDER BY o.`Ordered date` DESC, o.`Order-id` DESC LIMIT 500", cn);
        cmd.Parameters.AddWithValue("@a", artikelId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var aantal = Convert.ToDecimal(r.GetValue(1));
            var bruto = Convert.ToDecimal(r.GetValue(10));
            var totaal = Convert.ToDecimal(r.GetValue(11));
            lijst.Add(new ArtikelBestelling(r.IsDBNull(0) ? null : r.GetDateTime(0), aantal,
                Convert.ToString(r.GetValue(2)) ?? "", Convert.ToInt32(r.GetValue(3)), Convert.ToString(r.GetValue(4)) ?? "",
                Convert.ToString(r.GetValue(5)) ?? "", Convert.ToString(r.GetValue(6)) ?? "", Convert.ToString(r.GetValue(7)) ?? "",
                Convert.ToString(r.GetValue(8)) ?? "", Convert.ToInt32(r.GetValue(9)),
                aantal > 0 && totaal > 0 ? Math.Round(totaal / aantal, 4) : bruto,
                Convert.ToDecimal(r.GetValue(12)), r.IsDBNull(13) ? null : Convert.ToInt32(r.GetValue(13)),
                (Convert.ToString(r.GetValue(14)) ?? "").Trim()));
        }
        return lijst;
    }

    // ============================================================
    //  Artikel bewaren
    //
    //  Alleen de velden die het scherm laat bewerken. De kolommen die de
    //  database zelf bijhoudt (aantal in voorraad, uitgeleend) blijven met rust.
    // ============================================================
    public async Task<int> NieuwArtikelAsync(string code, string omschrijving, int? merkId, string? fabrikantCode,
                                             int? groepId, int? doorWerknemerId)
    {
        if (string.IsNullOrWhiteSpace(code)) throw new ArgumentException("Artikelcode MDE is verplicht.");
        static object Los(string? tekst) => string.IsNullOrWhiteSpace(tekst) ? DBNull.Value : tekst.Trim();

        await using var cn = await OpenAsync();

        // Dezelfde code twee keer is bijna altijd een vergissing.
        await using (var dubbel = new MySqlCommand(
            "SELECT `ArtikelID` FROM `Artikelen` WHERE `ArtikelCodeMDE` = @code LIMIT 1", cn))
        {
            dubbel.Parameters.AddWithValue("@code", code.Trim());
            var bestaat = await dubbel.ExecuteScalarAsync();
            if (bestaat is not null and not DBNull)
                throw new InvalidOperationException($"Er bestaat al een artikel met code '{code.Trim()}' (#{bestaat}).");
        }

        int id;
        await using (var cmd = new MySqlCommand(
            "INSERT INTO `Artikelen` SET `ArtikelCodeMDE` = @code, `OmschrijvingNL` = @nl, `BrandID` = @merk, " +
            "  `ArtikelCodeFactory` = @fab, `ArtikelEenheidID` = @eenheid, `DatumLaatsteAanpassing` = @nu, `AangepastDoor` = @door", cn))
        {
            cmd.Parameters.AddWithValue("@code", code.Trim());
            cmd.Parameters.AddWithValue("@eenheid", _standaardEenheidId);   // stuks
            cmd.Parameters.AddWithValue("@nl", Los(omschrijving));
            cmd.Parameters.AddWithValue("@merk", (object?)merkId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@fab", Los(fabrikantCode));
            cmd.Parameters.AddWithValue("@nu", DateTime.Now);
            cmd.Parameters.AddWithValue("@door", (object?)doorWerknemerId ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
            id = (int)cmd.LastInsertedId;
        }

        if (groepId is int g) await ZetGroepAsync(id, g, true);
        return id;
    }

    public async Task BewaarArtikelAsync(Artikel artikel, int? doorWerknemerId)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "UPDATE `Artikelen` SET " +
            "  `ArtikelCodeMDE` = @code, `ArtikelCodeFactory` = @fab, `BrandID` = @merk, " +
            "  `OmschrijvingNL` = @nl, `OmschrijvingEN` = @en, `OmschrijvingFR` = @fr, " +
            "  `Opmerking` = @opm, `EANcode` = @ean, `OCcodeOmron` = @oc, " +
            "  `Samenstelling` = @samen, `Stockpart` = @stock, `Standaard` = @std, " +
            "  `isProduct` = @prod, `WebshopArtikelYN` = @web, `Uitleenbaar` = @leen, " +
            "  `CheckNodig` = @check, " +
            "  `SchattingsKostprijsStuk` = @schat, `Verkoopprijs webshop` = @webprijs, " +
            "  `MinimumVoorraad` = @min, `BestelHoeveelheid` = @best, `Gewicht` = @gew, " +
            "  `Material` = @mat, `PlaatdikteInMm` = @dikte, `InventorInkoopDeel` = @inv, " +
            "  `DatumLaatsteAanpassing` = @nu, `AangepastDoor` = @door " +
            " WHERE `ArtikelID` = @id", cn);

        // Een leeg veld hoort NULL te blijven. Zou het als lege tekst worden
        // weggeschreven, dan verandert elke opslag stilletjes alle lege kolommen
        // en kloppen zoekopdrachten op 'is leeg' in Access niet meer.
        static object Los(string? tekst) => string.IsNullOrWhiteSpace(tekst) ? DBNull.Value : tekst.Trim();

        cmd.Parameters.AddWithValue("@code", Los(artikel.Code));
        cmd.Parameters.AddWithValue("@fab", Los(artikel.CodeFabrikant));
        cmd.Parameters.AddWithValue("@merk", (object?)artikel.MerkId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@nl", Los(artikel.OmschrijvingNl));
        cmd.Parameters.AddWithValue("@en", Los(artikel.OmschrijvingEn));
        cmd.Parameters.AddWithValue("@fr", Los(artikel.OmschrijvingFr));
        cmd.Parameters.AddWithValue("@opm", Los(artikel.Opmerking));
        cmd.Parameters.AddWithValue("@ean", Los(artikel.Ean));
        cmd.Parameters.AddWithValue("@oc", Los(artikel.OcCodeOmron));
        cmd.Parameters.AddWithValue("@samen", artikel.Samenstelling ? 1 : 0);
        cmd.Parameters.AddWithValue("@stock", artikel.Voorraadartikel ? 1 : 0);
        cmd.Parameters.AddWithValue("@std", artikel.Standaard ? 1 : 0);
        cmd.Parameters.AddWithValue("@prod", artikel.IsProduct ? 1 : 0);
        cmd.Parameters.AddWithValue("@web", artikel.Webshop ? 1 : 0);
        cmd.Parameters.AddWithValue("@leen", artikel.Uitleenbaar ? 1 : 0);
        cmd.Parameters.AddWithValue("@check", artikel.CheckNodig ? 1 : 0);
        cmd.Parameters.AddWithValue("@schat", (object?)artikel.Schattingsprijs ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@webprijs", (object?)artikel.VerkoopprijsWebshop ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@min", (object?)artikel.MinimumVoorraad ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@best", (object?)artikel.Bestelhoeveelheid ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@gew", (object?)artikel.Gewicht ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@mat", Los(artikel.Materiaal));
        cmd.Parameters.AddWithValue("@dikte", (object?)artikel.PlaatdikteMm ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@inv", artikel.InventorInkoopdeel ? 1 : 0);
        cmd.Parameters.AddWithValue("@nu", DateTime.Now);
        cmd.Parameters.AddWithValue("@door", (object?)doorWerknemerId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@id", artikel.Id);

        await cmd.ExecuteNonQueryAsync();
    }

    public async Task ZetGroepAsync(int artikelId, int groepId, bool aan)
    {
        if (groepId <= 0) return;

        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(aan
            // dubbel koppelen heeft geen zin, dus eerst kijken of het er al staat
            ? "INSERT INTO `ArtikelGroepenLink` (`ArtikelID`, `GroupID`) " +
              "SELECT @a, @g FROM DUAL WHERE NOT EXISTS " +
              "  (SELECT 1 FROM `ArtikelGroepenLink` WHERE `ArtikelID` = @a AND `GroupID` = @g)"
            : "DELETE FROM `ArtikelGroepenLink` WHERE `ArtikelID` = @a AND `GroupID` = @g", cn);
        cmd.Parameters.AddWithValue("@a", artikelId);
        cmd.Parameters.AddWithValue("@g", groepId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<List<(int Id, string Naam)>> GetMerkenAsync()
    {
        var lijst = new List<(int, string)>();
        var merk = await MerkTabelAsync();
        if (merk is null) return lijst;

        try
        {
            await using var cn = await OpenAsync();
            await using var cmd = new MySqlCommand(
                $"SELECT `{merk.Value.Id}`, COALESCE(`{merk.Value.Naam}`, '') " +
                $"  FROM `{merk.Value.Tabel}` ORDER BY `{merk.Value.Naam}`", cn);

            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                lijst.Add((Convert.ToInt32(r.GetValue(0)), r.IsDBNull(1) ? "" : r.GetString(1)));
        }
        catch { }
        return lijst;
    }

    public async Task<int> NieuwMerkAsync(string naam)
    {
        naam = (naam ?? "").Trim();
        if (naam.Length == 0) throw new ArgumentException("Geef het merk een naam.");
        var merk = await MerkTabelAsync() ?? throw new InvalidOperationException("Geen merkentabel gevonden in de database.");

        await using var cn = await OpenAsync();
        await using (var bestaat = new MySqlCommand(
            $"SELECT `{merk.Id}` FROM `{merk.Tabel}` WHERE LOWER(TRIM(`{merk.Naam}`)) = LOWER(@naam) LIMIT 1", cn))
        {
            bestaat.Parameters.AddWithValue("@naam", naam);
            var id = await bestaat.ExecuteScalarAsync();
            if (id is not null and not DBNull) return Convert.ToInt32(id);
        }

        await using var cmd = new MySqlCommand($"INSERT INTO `{merk.Tabel}` SET `{merk.Naam}` = @naam", cn);
        cmd.Parameters.AddWithValue("@naam", naam);
        await cmd.ExecuteNonQueryAsync();
        _merkNamen = null;   // cache van merknamen verversen
        return (int)cmd.LastInsertedId;
    }

    // ============================================================
    //  Kostprijs doorrekenen
    // ============================================================
    public Task<decimal> BerekendeKostprijsAsync(int artikelId)
        => RekenAsync(artikelId, new HashSet<int>(), 0);

    /// <summary>
    /// Som van de onderdelen, en van hún onderdelen. Heeft een artikel geen
    /// stuklijst, dan telt zijn eigen vastgestelde kostprijs.
    ///
    /// 'gezien' voorkomt dat een stuklijst die zichzelf bevat eindeloos doorloopt.
    /// </summary>
    private async Task<decimal> RekenAsync(int artikelId, HashSet<int> gezien, int diepte)
    {
        if (diepte > 12 || !gezien.Add(artikelId)) return 0;

        try
        {
            var onderdelen = await LeesSamenstellingAsync(artikelId);
            if (onderdelen.Count == 0) return await EigenKostprijsAsync(artikelId);

            decimal som = 0;
            foreach (var onderdeel in onderdelen)
            {
                var stukprijs = onderdeel.IsSamenstelling
                    ? await RekenAsync(onderdeel.ArtikelId, gezien, diepte + 1)
                    : onderdeel.Kostprijs ?? 0;

                som += (decimal)onderdeel.Aantal * stukprijs;
            }
            return som;
        }
        finally { gezien.Remove(artikelId); }
    }

    private async Task<decimal> EigenKostprijsAsync(int artikelId)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT `VastgesteldeKostprijs` FROM `Artikelen` WHERE `ArtikelID` = @id", cn);
        cmd.Parameters.AddWithValue("@id", artikelId);

        var res = await cmd.ExecuteScalarAsync();
        return res is null or DBNull ? 0 : Convert.ToDecimal(res);
    }

    /// <summary>
    /// De aliassen van een artikel uit de tabel MDEalias (kolom MDE_ID = het artikel), nieuwste boven. Voorheen werd
    /// naar de tabelnaam geraden en vond dit nooit iets, waardoor het tabblad Alias altijd leeg was (opgelost 30-11-2026).
    /// </summary>
    public async Task<List<(string Alias, string Bron)>> GetAliassenAsync(int artikelId)
    {
        var lijst = new List<(string, string)>();
        await using var cn = await OpenAsync();
        // een alias die alleen voor een materiaal geldt (AliasMateriaal_MariaDB.sql, 8-12-2026): het materiaal staat achter de bron
        bool metMateriaal;
        await using (var k = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'MDEalias' AND COLUMN_NAME = 'Materiaal'", cn))
            metMateriaal = Convert.ToInt32(await k.ExecuteScalarAsync()) > 0;
        await using var cmd = new MySqlCommand(
            "SELECT `Alias`, COALESCE(`BronToevoeging`, ''), " + (metMateriaal ? "COALESCE(`Materiaal`, '')" : "''") +
            " FROM `MDEalias` WHERE `MDE_ID` = @id ORDER BY `MDETranslatorID` DESC", cn);
        cmd.Parameters.AddWithValue("@id", artikelId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var materiaal = r.GetString(2).Trim();
            lijst.Add((r.GetString(0), materiaal.Length == 0 ? r.GetString(1) : (r.GetString(1) + " · alleen " + materiaal).TrimStart(' ', '·')));
        }
        return lijst;
    }

    /// <summary>Een alias van dit artikel uit MDEalias halen; alleen de regels van dit artikel met precies deze tekst.</summary>
    public async Task<int> VerwijderAliasAsync(int artikelId, string alias)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand("DELETE FROM `MDEalias` WHERE `MDE_ID` = @id AND `Alias` = @x", cn);
        cmd.Parameters.AddWithValue("@id", artikelId);
        cmd.Parameters.AddWithValue("@x", alias);
        return await cmd.ExecuteNonQueryAsync();
    }
}
