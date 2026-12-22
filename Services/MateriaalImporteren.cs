namespace EverythingApp.Services;

/// <summary>Een regel uit de bron (Inventor of SEE Electrical), plat: zoveel van deze code op deze plek, voor één stuk.</summary>
public record ImportBronRegel(string Code, string Omschrijving, double Aantal, string Herkomst, int? HerkomstArtikelId, int? ArtikelId);

/// <summary>Een import op een werkorder. Status: 0 concept, 1 goedgekeurd, 2 vervangen of ingetrokken.</summary>
public record MateriaalImport(int Id, int WerkorderId, string Bron, string Naam, int Versie, double Factor, int Status,
                              DateTime Op, string Door, int Regels, int Open)
{
    public bool Concept => Status == 0;
    public string BronNaam => Bron == "INV" ? "Inventor" : Bron == "SEE" ? "SEE Electrical" : Bron == "OFF" ? "Offerte" : Bron == "STL" ? "Stuklijst" : Bron;
}

/// <summary>Een regel van een import, met het artikel als dat bekend is.</summary>
public record MateriaalImportRegel(int Id, int? ArtikelId, string Code, string Omschrijving, double Aantal, string Herkomst,
                                   bool Genegeerd, string ArtikelCode, string ArtikelOmschrijving);

/// <summary>Wat er per artikel verandert als het concept wordt goedgekeurd (aantallen maal de factor).</summary>
public record ImportVerschil(int ArtikelId, string Code, string Omschrijving, double Was, double Wordt)
{
    public string Soort => Was <= 0.0005 ? "nieuw" : Wordt <= 0.0005 ? "vervalt" : Wordt > Was + 0.0005 ? "meer" : Wordt < Was - 0.0005 ? "minder" : "gelijk";
}

/// <summary>Een import met zijn regels en het verschil met de versie die nu op de lijst staat.</summary>
public class MateriaalConcept
{
    public required MateriaalImport Import { get; init; }
    public List<MateriaalImportRegel> Regels { get; init; } = new();
    /// <summary>De goedgekeurde versie die door dit concept vervangen wordt; null = de eerste keer.</summary>
    public MateriaalImport? Vorige { get; init; }
    public List<ImportVerschil> Verschil { get; init; } = new();
    /// <summary>De codes zonder artikel die niet genegeerd zijn: eerst koppelen of negeren.</summary>
    public List<IGrouping<string, MateriaalImportRegel>> NogKoppelen
        => Regels.Where(r => r.ArtikelId is null && !r.Genegeerd).GroupBy(r => r.Code, StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase).ToList();
    public List<IGrouping<string, MateriaalImportRegel>> Genegeerd
        => Regels.Where(r => r.Genegeerd).GroupBy(r => r.Code, StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase).ToList();
}

/// <summary>
/// Het rekenwerk van de import in de materiaallijst (stap 2 van projectmaterialen, 5-12-2026), zonder database: de boom
/// uit Inventor platslaan, de stuklijst van SEE Electrical omzetten en het verschil met de vorige versie bepalen.
/// </summary>
public static class MateriaalImporteren
{
    private static string Kort(string s, int max) { s = (s ?? "").Trim(); return s.Length > max ? s[..max] : s; }

    /// <summary>
    /// De boom uit Inventor plat op de lijst: alleen wat je inkoopt of laat maken, dus de regels zonder iets eronder
    /// (koopdelen, maakdelen, en een samenstelling die als geheel gekocht wordt). Een samenstelling met onderdelen komt
    /// niet zelf op de lijst; zijn aantal telt door in wat eronder hangt en hij is de herkomst van zijn onderdelen.
    /// Wat in de Inventor-boom genegeerd is (dummy) doet niet mee. Gelijke regels (zelfde code en herkomst) zijn opgeteld.
    /// </summary>
    public static List<ImportBronRegel> UitInventor(IReadOnlyList<InventorRegel> boom)
    {
        var kinderen = boom.Where(r => r.Ouder is not null).ToLookup(r => r.Ouder!.Value);
        var uit = new Dictionary<(string Code, string Herkomst), ImportBronRegel>();
        var gezien = new HashSet<int>();

        static string Naam(InventorRegel r)
            => r.ArtikelId is not null && r.ArtikelCode.Length > 0 ? (r.ArtikelCode + " " + (r.Omschrijving.Length > 0 ? r.Omschrijving : r.ArtikelOmschrijving)).Trim()
             : (r.Partnummer + " " + r.Omschrijving).Trim();

        void Loop(InventorRegel r, double keer, InventorRegel? ouder)
        {
            if (r.Dummy || !gezien.Add(r.Id == 0 ? -r.Volgnummer : r.Id)) return;
            var onder = kinderen[r.Volgnummer].ToList();
            var aantal = ouder is null ? 1 : keer * r.Aantal;           // de samenstelling zelf telt één keer
            if (onder.Count > 0) { foreach (var k in onder) Loop(k, aantal, r); return; }
            if (aantal <= 0) return;
            var code = Kort(r.ArtikelId is not null && r.ArtikelCode.Length > 0 ? r.ArtikelCode : r.Partnummer, 100);
            if (code.Length == 0) code = Kort(r.Omschrijving, 100);
            var herkomst = ouder is null ? "" : Kort(Naam(ouder), 200);
            var sleutel = ((r.ArtikelId?.ToString() ?? "c:" + code).ToLowerInvariant(), herkomst.ToLowerInvariant());
            uit[sleutel] = uit.TryGetValue(sleutel, out var al)
                ? al with { Aantal = al.Aantal + aantal }
                : new ImportBronRegel(code, Kort(r.ArtikelId is not null && r.ArtikelOmschrijving.Length > 0 ? r.ArtikelOmschrijving : r.Omschrijving, 200),
                                      aantal, herkomst, ouder?.ArtikelId, r.ArtikelId);
        }

        var volgnummers = boom.Select(r => r.Volgnummer).ToHashSet();
        foreach (var top in boom.Where(r => r.Ouder is null || !volgnummers.Contains(r.Ouder.Value))) Loop(top, 1, null);
        return uit.Values.OrderBy(r => r.Herkomst, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Code, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// De stuklijst van SEE Electrical: per type en plek (functie en locatie, bijvoorbeeld "=A1 +K1") het aantal. Het
    /// artikel wordt later gezocht op het type (alias, artikelcode of code van de fabrikant). Alleen wat op een schema
    /// staat (wens Menno, 14-12-2026): wat alleen op een kastblad (paneelbouw) staat telde dubbel en doet niet mee.
    /// </summary>
    public static List<ImportBronRegel> UitSee(SepOverzicht o)
    {
        var omschrijving = o.Omschrijvingen;
        // de plek zoals de import hem altijd schreef: "=A1 +K1" (functie, spatie, locatie)
        static string Plek(string waar) { var i = waar.IndexOf('+', 1 < waar.Length ? 1 : 0); return i > 0 && waar[i - 1] != ' ' ? waar[..i] + " " + waar[i..] : waar; }
        return o.Tellingen.Where(p => !p.AlleenKast && p.Aantal > 0 && p.Type.Length > 0)
            .Select(p => (p.Type, Waar: Plek(p.Waar), p.Aantal))
            .GroupBy(p => (Type: p.Type.ToLowerInvariant(), Waar: p.Waar.ToLowerInvariant()))
            .Select(g => new ImportBronRegel(Kort(g.First().Type, 100), Kort(omschrijving.GetValueOrDefault(g.First().Type, ""), 200),
                                             g.Sum(x => x.Aantal), Kort(g.First().Waar, 200), null, null))
            .OrderBy(r => r.Herkomst, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Code, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// De materialen van een offerte (wens Niek, 10-12-2026): per artikel en categorie het aantal. Een regel met een
    /// MDE-artikel komt meteen gekoppeld; een regel zonder (vrije tekst met eigen inkoopprijs) wordt in het concept op
    /// zijn artikelnummer gezocht en anders gekoppeld of genegeerd. De categorie van de offerte is de herkomst. Regels
    /// zonder aantal doen niet mee. De prijzen van de offerte gaan niet mee: de lijst rekent met de prijs van het artikel.
    /// </summary>
    public static List<ImportBronRegel> UitOfferte(Models.OfferteRegels regels)
    {
        var categorie = regels.Categorieen.ToDictionary(c => c.Id, c => c.Naam);
        var uit = new Dictionary<(string Code, string Herkomst), ImportBronRegel>();
        foreach (var m in regels.Materiaal.Where(m => m.Aantal > 0))
        {
            var code = Kort(m.ArtikelNr.Length > 0 ? m.ArtikelNr : m.Omschrijving, 100);
            if (code.Length == 0 && m.ArtikelId is null) continue;
            var herkomst = Kort(m.CategorieId is int c && categorie.TryGetValue(c, out var naam) ? naam : "", 200);
            var sleutel = ((m.ArtikelId?.ToString() ?? "c:" + code).ToLowerInvariant(), herkomst.ToLowerInvariant());
            uit[sleutel] = uit.TryGetValue(sleutel, out var al)
                ? al with { Aantal = al.Aantal + (double)m.Aantal }
                : new ImportBronRegel(code, Kort(m.Omschrijving, 200), (double)m.Aantal, herkomst, null, m.ArtikelId);
        }
        return uit.Values.OrderBy(r => r.Herkomst, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Code, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Per artikel wat er nu staat (vorige versie maal zijn factor) en wat het wordt; wat gelijk blijft staat onderaan.</summary>
    public static List<ImportVerschil> Verschil(IEnumerable<MateriaalImportRegel> vorige, double factorVorige,
                                                IEnumerable<MateriaalImportRegel> nieuw, double factorNieuw)
    {
        static Dictionary<int, (double Aantal, string Code, string Oms)> Som(IEnumerable<MateriaalImportRegel> regels, double factor)
            => regels.Where(r => r.ArtikelId is not null && !r.Genegeerd).GroupBy(r => r.ArtikelId!.Value)
                     .ToDictionary(g => g.Key, g => (g.Sum(x => x.Aantal) * factor,
                                                     g.First().ArtikelCode.Length > 0 ? g.First().ArtikelCode : g.First().Code,
                                                     g.First().ArtikelOmschrijving.Length > 0 ? g.First().ArtikelOmschrijving : g.First().Omschrijving));
        var was = Som(vorige, factorVorige);
        var wordt = Som(nieuw, factorNieuw);
        static int Rang(ImportVerschil v) => v.Soort switch { "nieuw" => 0, "meer" => 1, "minder" => 2, "vervalt" => 3, _ => 4 };
        return was.Keys.Union(wordt.Keys).Select(id =>
        {
            var a = wordt.TryGetValue(id, out var w) ? w : was[id];
            return new ImportVerschil(id, a.Code, a.Oms, was.TryGetValue(id, out var o) ? o.Aantal : 0, wordt.TryGetValue(id, out var n) ? n.Aantal : 0);
        }).OrderBy(Rang).ThenBy(v => v.Code, StringComparer.OrdinalIgnoreCase).ToList();
    }
}
