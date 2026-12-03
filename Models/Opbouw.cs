namespace EverythingApp.Models;

/// <summary>
/// Eén item in de opbouwboom van een producttype (tab Opbouw; ProductOpbouwBoom_MariaDB.sql). Een item met iets eronder is
/// een fase of subfase; een item zonder iets eronder is een stap die je bij een exemplaar afvinkt.
/// </summary>
public class OpbouwStap
{
    public int Id { get; set; }
    public int ProductNameId { get; set; }
    /// <summary>Het item waar dit onder hangt; null = bovenste niveau.</summary>
    public int? ParentId { get; set; }
    /// <summary>Volgorde binnen de items met dezelfde ouder.</summary>
    public int Volgorde { get; set; }
    /// <summary>Alleen nog herkomst: OpbouwSoort.Opbouw of OpbouwSoort.Controle (de vroegere eindchecks).</summary>
    public string Soort { get; set; } = OpbouwSoort.Opbouw;
    public string Naam { get; set; } = "";
    public string Omschrijving { get; set; } = "";
    public bool Verplicht { get; set; } = true;
    /// <summary>(Sub)fase: wat eronder hangt moet van boven naar beneden worden afgewerkt.</summary>
    public bool OpVolgorde { get; set; }
    public int AantalDocumenten { get; set; }

    // Bij een exemplaar: de status van dit item (stap afgevinkt, of hoofdfase afgerond).
    public bool Klaar { get; set; }
    /// <summary>Hoofdfase overgeslagen in plaats van afgerond (dan is Klaar ook waar).</summary>
    public bool Overgeslagen { get; set; }
    public DateTime? KlaarOp { get; set; }
    public string KlaarDoor { get; set; } = "";
    public string Opmerking { get; set; } = "";

    /// <summary>Moet deze stap af zijn? (Een eindcheck van vóór de boom was altijd verplicht.)</summary>
    public bool Moet => Verplicht || Soort == OpbouwSoort.Controle;
}

/// <summary>
/// De opbouwboom van een producttype, met de regels voor fases (wens gebruiker 12-11-2026, voorstel Sjoerd Quist):
/// <list type="bullet">
/// <item>Staat er op het bovenste niveau een item met iets eronder, dan is het een type met fases: alle items op het
/// bovenste niveau zijn hoofdfases. Die gaan op volgorde; de eerste die niet is afgerond is de actieve fase.</item>
/// <item>Een hoofdfase is af als hij met de knop is afgerond (of overgeslagen). Een subfase is af als alles eronder af is;
/// een stap als hij is afgevinkt of niet verplicht is.</item>
/// <item>Werken kan alleen in de actieve hoofdfase; staat bij een (sub)fase "op volgorde" aan, dan ook pas als alles
/// erboven binnen die (sub)fase af is.</item>
/// </list>
/// Zonder fases (alleen losse stappen) is alles vrij, zoals voorheen.
/// </summary>
public sealed class OpbouwBoom
{
    private static readonly IReadOnlyList<OpbouwStap> Leeg = Array.Empty<OpbouwStap>();
    private readonly Dictionary<int, OpbouwStap> _opId;
    private readonly Dictionary<int, List<OpbouwStap>> _kinderen;

    public OpbouwBoom(IEnumerable<OpbouwStap> items)
    {
        Alle = items.OrderBy(s => s.Volgorde).ThenBy(s => s.Id).ToList();
        _opId = Alle.ToDictionary(s => s.Id);
        // een ouder die niet bestaat of een kringverwijzing: het item hoort dan op het bovenste niveau
        var wortel = new HashSet<int>();
        foreach (var s in Alle)
        {
            var gezien = new HashSet<int> { s.Id };
            var p = s.ParentId;
            while (p is int id)
            {
                if (!_opId.TryGetValue(id, out var ouder) || !gezien.Add(id)) { wortel.Add(s.Id); break; }
                p = ouder.ParentId;
            }
        }
        OpId = s => s.ParentId is int p && !wortel.Contains(s.Id) && _opId.TryGetValue(p, out var o) ? o : null;
        _kinderen = Alle.Where(s => OpId(s) is not null).GroupBy(s => s.ParentId!.Value).ToDictionary(g => g.Key, g => g.ToList());
        Wortels = Alle.Where(s => OpId(s) is null).ToList();
        MetFases = Wortels.Any(IsGroep);
    }

    private Func<OpbouwStap, OpbouwStap?> OpId { get; }

    public List<OpbouwStap> Alle { get; }
    /// <summary>De items op het bovenste niveau, op volgorde.</summary>
    public List<OpbouwStap> Wortels { get; }
    /// <summary>Type met fases: op het bovenste niveau staat minstens één item met iets eronder.</summary>
    public bool MetFases { get; }
    /// <summary>De hoofdfases (leeg bij een type zonder fases).</summary>
    public IReadOnlyList<OpbouwStap> Hoofdfases => MetFases ? Wortels : Leeg;
    /// <summary>De eerste hoofdfase die niet is afgerond; null = alles af of geen fases.</summary>
    public OpbouwStap? ActieveFase => MetFases ? Wortels.FirstOrDefault(w => !w.Klaar) : null;

    public OpbouwStap? Ouder(OpbouwStap s) => OpId(s);
    public IReadOnlyList<OpbouwStap> Kinderen(OpbouwStap s) => _kinderen.TryGetValue(s.Id, out var l) ? l : Leeg;
    public IReadOnlyList<OpbouwStap> Broers(OpbouwStap s) => Ouder(s) is { } o ? Kinderen(o) : Wortels;
    public bool IsGroep(OpbouwStap s) => Kinderen(s).Count > 0;
    public bool IsHoofdfase(OpbouwStap s) => MetFases && Ouder(s) is null;
    public int Diepte(OpbouwStap s) => Ouder(s) is { } o ? Diepte(o) + 1 : 0;
    /// <summary>Het volgnummer van een hoofdfase (1, 2, …); 0 als het geen hoofdfase is.</summary>
    public int FaseNummer(OpbouwStap s) => IsHoofdfase(s) ? Wortels.IndexOf(s) + 1 : 0;

    /// <summary>Alles wat onder een item hangt, op elke diepte.</summary>
    public IEnumerable<OpbouwStap> Nakomelingen(OpbouwStap s) => Kinderen(s).SelectMany(k => new[] { k }.Concat(Nakomelingen(k)));
    /// <summary>De stappen (items zonder iets eronder) onder een item.</summary>
    public IEnumerable<OpbouwStap> Stappen(OpbouwStap s) => Nakomelingen(s).Where(n => !IsGroep(n));

    /// <summary>Is dit item af? Zie de regels bij de klasse.</summary>
    public bool Af(OpbouwStap s) => IsHoofdfase(s) ? s.Klaar : IsGroep(s) ? Kinderen(s).All(Af) : s.Klaar || !s.Moet;
    /// <summary>Is alles onder deze (hoofd)fase af (voor de knop Fase klaar)?</summary>
    public bool InhoudAf(OpbouwStap s) => Kinderen(s).All(Af);

    /// <summary>Mag hier nu gewerkt worden (afvinken)?</summary>
    public bool Vrij(OpbouwStap s)
    {
        var ouder = Ouder(s);
        if (ouder is null) return !MetFases || s.Id == ActieveFase?.Id;
        if (!Vrij(ouder)) return false;
        if (!ouder.OpVolgorde) return true;
        foreach (var broer in Kinderen(ouder))
        {
            if (broer.Id == s.Id) return true;
            if (!Af(broer)) return false;      // iets erboven is nog niet af
        }
        return true;
    }

    /// <summary>Alles af: alle hoofdfases afgerond, of (zonder fases) alle verplichte stappen afgevinkt.</summary>
    public bool AllesAf => Alle.Count > 0 && Wortels.All(Af);
}

/// <summary>
/// Een fout tijdens de opbouw van een exemplaar (voorstel Sjoerd Quist deel 3, ProductOpbouwDeel3_MariaDB.sql): zolang
/// hij open staat is de opbouw op slot. Oplossen gebeurt met de hand, met wat er gedaan is en eventueel foto's
/// (FileStore, OpbouwStore.Blokkade). Iets anders dan de status FAILED: dat is definitief afgekeurd.
/// </summary>
public class OpbouwBlokkade
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    /// <summary>De hoofdfase waarin de fout is gemeld; null bij een type zonder fases.</summary>
    public int? FaseStapId { get; set; }
    public string Melding { get; set; } = "";
    public DateTime GemeldOp { get; set; }
    public string GemeldDoor { get; set; } = "";
    public string Oplossing { get; set; } = "";
    public DateTime? OpgelostOp { get; set; }
    public string OpgelostDoor { get; set; } = "";
    public int AantalFotos { get; set; }
    public bool Open => OpgelostOp is null;
}

/// <summary>
/// Programmeren en testen in de fases (voorstel Sjoerd Quist, ProductOpbouwStapFases_MariaDB.sql): bij het producttype
/// kan een blok (ProductStap: uitlezen, programmeren, testen, node-adressen, duurtest) bij een hoofdfase horen. Bij een
/// exemplaar is zo'n blok alleen te gebruiken als die fase de actieve is. Een blok zonder fase, of met een fase die niet
/// (meer) bestaat, is vrij. Zonder fases bij het type is alles vrij.
/// </summary>
public sealed class StapFaseStand
{
    public static readonly StapFaseStand Leeg = new(new Dictionary<string, int>(), new OpbouwBoom(Array.Empty<OpbouwStap>()));

    private readonly Dictionary<string, int> _stapFase;
    private readonly OpbouwBoom _boom;

    public StapFaseStand(IReadOnlyDictionary<string, int> stapFase, OpbouwBoom boom)
    {
        _boom = boom;
        var fases = boom.Hoofdfases.Select(f => f.Id).ToHashSet();
        _stapFase = stapFase.Where(p => fases.Contains(p.Value)).ToDictionary(p => p.Key, p => p.Value);
    }

    /// <summary>Hoort er minstens één blok bij een fase?</summary>
    public bool Iets => _stapFase.Count > 0;
    public int? ActieveFase => _boom.ActieveFase?.Id;
    /// <summary>De hoofdfase van een blok; null = vrij.</summary>
    public int? FaseVan(string stap) => _stapFase.TryGetValue(stap, out var f) ? f : null;
    /// <summary>"4 · Kalibratie"; leeg bij een blok zonder fase.</summary>
    public string FaseNaam(string stap) => FaseVan(stap) is int id ? FaseNaam(id) : "";
    public string FaseNaam(int faseId) => _boom.Hoofdfases.FirstOrDefault(f => f.Id == faseId) is { } f ? $"{_boom.FaseNummer(f)} · {f.Naam}" : "";
    /// <summary>Hoort dit blok bij een fase die nu niet de actieve is?</summary>
    public bool OpSlot(string stap) => FaseVan(stap) is int f && f != ActieveFase;
    /// <summary>De blokken van een fase, in de vaste volgorde.</summary>
    public List<string> StappenVan(int faseId) => ProductStap.MetFase.Where(s => FaseVan(s) == faseId).ToList();

    /// <summary>De stand bij een exemplaar (met <paramref name="productId"/>) of alleen de indeling van het type.</summary>
    public static async Task<StapFaseStand> LaadAsync(EverythingApp.Services.IOpbouwRepository repo, int productNameId, int? productId)
    {
        try
        {
            if (!repo.Beschikbaar || productNameId == 0 || !await repo.HeeftStapFasesAsync()) return Leeg;
            var stapFase = await repo.GetStapFasesAsync(productNameId);
            if (stapFase.Count == 0) return Leeg;
            return new StapFaseStand(stapFase, new OpbouwBoom(await repo.GetStappenAsync(productNameId, productId)));
        }
        catch { return Leeg; }
    }
}

/// <summary>
/// Een controlepunt bij een stap van de opbouw (ProductOpbouwControlepunten_MariaDB.sql; wens Peter 2-12-2026): een meting
/// of controle die de monteur bij het exemplaar vastlegt, met grenzen. Iets anders dan een attribuut van het product: een
/// controlepunt hoort bij de stap. Een verplicht punt dat leeg is, of een waarde die niet goed is (buiten de grenzen,
/// "nee"), houdt het afvinken van de stap tegen.
/// </summary>
public class OpbouwControlepunt
{
    private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
    private static readonly System.Globalization.CultureInfo Nl = System.Globalization.CultureInfo.GetCultureInfo("nl-NL");

    public int Id { get; set; }
    public int StapId { get; set; }
    public int Volgorde { get; set; }
    public string Naam { get; set; } = "";
    public string Soort { get; set; } = ControleSoort.Getal;
    public string Eenheid { get; set; } = "";
    /// <summary>Soort getal: de grenzen; leeg = geen grens aan die kant.</summary>
    public decimal? Min { get; set; }
    public decimal? Max { get; set; }
    /// <summary>Soort keuze: de mogelijkheden, gescheiden door een puntkomma.</summary>
    public string Keuzes { get; set; } = "";
    public bool Verplicht { get; set; } = true;
    public string Toelichting { get; set; } = "";

    // Bij een exemplaar: wat er is ingevuld.
    public string Waarde { get; set; } = "";
    public DateTime? Op { get; set; }
    public string Door { get; set; } = "";

    public List<string> KeuzeLijst => Keuzes.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    public bool Leeg => string.IsNullOrWhiteSpace(Waarde);

    /// <summary>Een getal lezen zoals het getypt wordt: met een komma of een punt.</summary>
    public static decimal? Getal(string? tekst)
        => decimal.TryParse((tekst ?? "").Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, Inv, out var d) ? d : null;
    public static string Toon(decimal? getal) => getal is decimal d ? d.ToString("0.######", Nl) : "";

    /// <summary>Is deze waarde goed? null = leeg (niets te beoordelen).</summary>
    public bool? Beoordeel(string? waarde)
    {
        var w = (waarde ?? "").Trim();
        if (w.Length == 0) return null;
        switch (Soort)
        {
            case ControleSoort.JaNee: return w.Equals("ja", StringComparison.OrdinalIgnoreCase);
            case ControleSoort.Keuze: return KeuzeLijst.Count == 0 || KeuzeLijst.Contains(w, StringComparer.OrdinalIgnoreCase);
            case ControleSoort.Tekst: return true;
            default:
                return Getal(w) is decimal g && (Min is not decimal min || g >= min) && (Max is not decimal max || g <= max);
        }
    }

    public bool? Goed => Beoordeel(Waarde);
    /// <summary>Houdt dit punt het afvinken van de stap tegen? Leeg en verplicht, of ingevuld en niet goed.</summary>
    public bool HoudtTegen => Leeg ? Verplicht : Goed == false;

    /// <summary>"0,05 – 0,15 mm", "min. 12 Nm", "ja / nee"; voor naast het invulvak.</summary>
    public string GrensTekst
    {
        get
        {
            var e = Eenheid.Trim().Length > 0 ? " " + Eenheid.Trim() : "";
            return Soort switch
            {
                ControleSoort.JaNee => "moet ja zijn",
                ControleSoort.Keuze => "",
                ControleSoort.Tekst => "",
                _ => Min is not null && Max is not null ? $"{Toon(Min)} – {Toon(Max)}{e}"
                   : Min is not null ? $"min. {Toon(Min)}{e}"
                   : Max is not null ? $"max. {Toon(Max)}{e}" : e.Trim(),
            };
        }
    }
}

public static class ControleSoort
{
    public const string Getal = "getal";
    public const string JaNee = "janee";
    public const string Keuze = "keuze";
    public const string Tekst = "tekst";
    public static readonly (string Code, string Naam)[] Alle =
    {
        (Getal, "getal (meting)"), (JaNee, "ja / nee"), (Keuze, "keuze uit een lijst"), (Tekst, "tekst"),
    };
}

/// <summary>
/// Een artikel bij een stap van de opbouw (ProductOpbouwOnderdelen_MariaDB.sql; wens Peter 2-12-2026): een onderdeel uit
/// de stuklijst dat in die stap wordt ingebouwd, of gereedschap of een hulpstuk dat erbij nodig is. Zonder stap
/// (<see cref="StapId"/> null) staat het links in het scherm Onderdelen per stap: een extra onderdeel dat nog verdeeld
/// moet worden, of gereedschap/hulpstuk dat klaarstaat.
/// </summary>
public class OpbouwOnderdeel
{
    public int Id { get; set; }
    public int ProductNameId { get; set; }
    public int? StapId { get; set; }
    public int ArtikelId { get; set; }
    public decimal Aantal { get; set; } = 1;
    public string Soort { get; set; } = OnderdeelSoort.Onderdeel;
    public int Volgorde { get; set; }
    public string Opmerking { get; set; } = "";
    // uit het artikel
    public string Code { get; set; } = "";
    public string Omschrijving { get; set; } = "";

    public bool IsOnderdeel => Soort == OnderdeelSoort.Onderdeel;
    /// <summary>De artikelcode, of het nummer als er geen code is.</summary>
    public string Nummer => Code.Length > 0 ? Code : ArtikelId.ToString();
}

public static class OnderdeelSoort
{
    public const string Onderdeel = "onderdeel";
    public const string Gereedschap = "gereedschap";
    public const string Hulpstuk = "hulpstuk";
    public static string Teken(string soort) => soort switch { Gereedschap => "🔧", Hulpstuk => "📐", _ => "" };
    public static string Naam(string soort) => soort switch { Gereedschap => "Gereedschap", Hulpstuk => "Hulpstuk", _ => "Onderdeel" };
    public static bool Geldig(string soort) => soort is Onderdeel or Gereedschap or Hulpstuk;
}

/// <summary>Eén regel uit ArtikelSamenstelling, op elke diepte onder het artikel van het producttype.</summary>
public record StuklijstRij(int ParentArtikelId, int ArtikelId, decimal Aantal, string Code, string Omschrijving, bool IsSamenstelling);

/// <summary>Een regel van de stuklijst in het scherm Onderdelen per stap, met wat er nog te verdelen is.</summary>
public sealed class StukKnoop
{
    /// <summary>De weg door de stuklijst (artikelnummers), als sleutel voor het scherm.</summary>
    public string Pad { get; init; } = "";
    public int ArtikelId { get; init; }
    public string Code { get; init; } = "";
    public string Omschrijving { get; init; } = "";
    public bool IsSamenstelling { get; init; }
    /// <summary>Een onderdeel dat niet in de stuklijst staat maar links is toegevoegd; <see cref="ExtraId"/> is zijn regel.</summary>
    public int? ExtraId { get; init; }
    /// <summary>Hoeveel er in het product zitten (aantal maal de aantallen van de samenstellingen erboven die nog niet als geheel verdeeld zijn).</summary>
    public decimal Nodig { get; init; }
    /// <summary>Hoeveel daarvan in stappen staan (als dit artikel zelf).</summary>
    public decimal Verdeeld { get; init; }
    public decimal Over => Nodig - Verdeeld;
    public List<StukKnoop> Kinderen { get; init; } = new();
    public string Nummer => Code.Length > 0 ? Code : ArtikelId.ToString();
    /// <summary>Helemaal verdeeld: als geheel, of (een samenstelling) doordat alles eronder verdeeld is.</summary>
    public bool Klaar => Over <= 0 || (Kinderen.Count > 0 && Kinderen.All(k => k.Klaar));
    /// <summary>Een samenstelling waarvan onderdelen los in stappen staan.</summary>
    public bool Opengeklapt => Kinderen.Any(k => k.Verdeeld > 0 || k.Opengeklapt);
    public IEnumerable<StukKnoop> MetAllesEronder() => new[] { this }.Concat(Kinderen.SelectMany(k => k.MetAllesEronder()));
}

/// <summary>
/// Eén verschil tussen de stuklijst en wat in de stappen staat (stap 4 van de werkinstructie, wens Peter 3-12-2026):
/// bedoeld voor na een nieuwe import uit Inventor. Per artikel; <see cref="Aantal"/> is het verschil.
/// </summary>
public record StuklijstVerschil(string Soort, int ArtikelId, string Code, string Omschrijving, decimal Aantal, decimal Nodig, decimal InStappen)
{
    /// <summary>In de stuklijst, maar in geen enkele stap.</summary>
    public const string GeenStap = "geenstap";
    /// <summary>In stappen, maar minder dan de stuklijst vraagt.</summary>
    public const string TeWeinig = "teweinig";
    /// <summary>In stappen, maar meer dan de stuklijst vraagt.</summary>
    public const string TeVeel = "teveel";
    /// <summary>In stappen, maar niet (meer) in de stuklijst.</summary>
    public const string NietInLijst = "nietinlijst";

    public string Nummer => Code.Length > 0 ? Code : ArtikelId.ToString();
    /// <summary>Er moet nog iets naar een stap (de andere twee soorten: er moet iets uit een stap).</summary>
    public bool TeVerdelen => Soort is GeenStap or TeWeinig;
    public string Tekst => Soort switch
    {
        GeenStap => "in geen stap",
        TeWeinig => "te weinig verdeeld",
        TeVeel => "te veel in de stappen",
        _ => "niet in de stuklijst",
    };
}

/// <summary>
/// Rekent uit wat er van de stuklijst nog te verdelen is (zonder database). De koppeling is op artikel: wat in de stappen
/// staat (soort onderdeel) wordt van boven naar beneden van de regels van de stuklijst afgehaald. Staat een samenstelling
/// als geheel in een stap, dan tellen de onderdelen eronder voor dat aantal niet meer mee; staan de onderdelen los in
/// stappen, dan is de samenstelling klaar als alles eronder verdeeld is. Wat in de stappen staat maar niet (of minder
/// vaak) in de stuklijst, komt in <see cref="Teveel"/>: bijvoorbeeld na een nieuwe import uit Inventor.
/// </summary>
public sealed class StuklijstVerdeling
{
    public List<StukKnoop> Wortels { get; } = new();
    /// <summary>Per artikel hoeveel er meer in de stappen staan dan in de stuklijst.</summary>
    public Dictionary<int, decimal> Teveel { get; } = new();
    /// <summary>
    /// De verschillen tussen de stuklijst en de stappen, per artikel: eerst wat uit een stap moet (niet in de stuklijst,
    /// te veel), dan wat er nog heen moet (te weinig, in geen stap). Een samenstelling die niet is opengeklapt telt als
    /// één regel; staan er onderdelen van los in stappen, dan tellen de onderdelen die nog over zijn.
    /// </summary>
    public List<StuklijstVerschil> Verschillen { get; } = new();
    /// <summary>Er staat minstens één onderdeel in een stap: het verdelen is begonnen.</summary>
    public bool Begonnen { get; }

    /// <summary>De verschillen in één regel ("3 nog te verdelen · 1 te veel"); leeg als alles klopt.</summary>
    public string Samenvatting
    {
        get
        {
            var delen = new List<string>();
            void Tel(int n, string tekst) { if (n > 0) delen.Add($"{n} {tekst}"); }
            Tel(Verschillen.Count(v => v.TeVerdelen), "nog te verdelen");
            Tel(Verschillen.Count(v => v.Soort == StuklijstVerschil.TeVeel), "te veel in de stappen");
            Tel(Verschillen.Count(v => v.Soort == StuklijstVerschil.NietInLijst), "niet in de stuklijst");
            return string.Join(" · ", delen);
        }
    }

    public StuklijstVerdeling(int wortelArtikelId, IEnumerable<StuklijstRij> rijen, IEnumerable<OpbouwOnderdeel> onderdelen)
    {
        var delen = onderdelen.Where(o => o.IsOnderdeel).ToList();
        var pot = delen.Where(o => o.StapId is not null).GroupBy(o => o.ArtikelId).ToDictionary(g => g.Key, g => g.Sum(o => o.Aantal));
        var inStappen = new Dictionary<int, decimal>(pot);     // de pot loopt hieronder leeg; dit blijft het totaal per artikel
        Begonnen = pot.Count > 0;
        var perOuder = rijen.Where(r => r.ArtikelId != 0).GroupBy(r => r.ParentArtikelId).ToDictionary(g => g.Key, g => g.ToList());

        decimal Neem(int artikelId, decimal nodig)
        {
            if (nodig <= 0 || !pot.TryGetValue(artikelId, out var inPot) || inPot <= 0) return 0;
            var neem = Math.Min(nodig, inPot);
            pot[artikelId] = inPot - neem;
            return neem;
        }

        List<StukKnoop> Maak(int ouderId, decimal factor, string pad, HashSet<int> opWeg)
        {
            var uit = new List<StukKnoop>();
            if (!perOuder.TryGetValue(ouderId, out var regels)) return uit;
            var nr = 0;
            foreach (var r in regels)
            {
                var nodig = r.Aantal * factor;
                var verdeeld = Neem(r.ArtikelId, nodig);
                var eigenPad = $"{pad}/{r.ArtikelId}.{nr++}";
                // wat als geheel verdeeld is, heeft geen losse onderdelen meer; een kring in de stuklijst stopt hier
                var kinderen = new List<StukKnoop>();
                if (nodig - verdeeld > 0 && opWeg.Add(r.ArtikelId))
                {
                    kinderen = Maak(r.ArtikelId, nodig - verdeeld, eigenPad, opWeg);
                    opWeg.Remove(r.ArtikelId);
                }
                uit.Add(new StukKnoop
                {
                    Pad = eigenPad, ArtikelId = r.ArtikelId, Code = r.Code, Omschrijving = r.Omschrijving,
                    IsSamenstelling = r.IsSamenstelling || kinderen.Count > 0, Nodig = nodig, Verdeeld = verdeeld, Kinderen = kinderen,
                });
            }
            return uit;
        }

        if (wortelArtikelId != 0) Wortels.AddRange(Maak(wortelArtikelId, 1, "", new HashSet<int> { wortelArtikelId }));
        // onderdelen die links zijn toegevoegd (niet in de stuklijst): ook te verdelen
        foreach (var e in delen.Where(o => o.StapId is null))
            Wortels.Add(new StukKnoop
            {
                Pad = "x" + e.Id, ArtikelId = e.ArtikelId, Code = e.Code, Omschrijving = e.Omschrijving, ExtraId = e.Id,
                Nodig = e.Aantal, Verdeeld = Neem(e.ArtikelId, e.Aantal),
            });
        foreach (var (artikelId, rest) in pot)
            if (rest > 0) Teveel[artikelId] = rest;

        // ---- de verschillen ----
        var inLijst = rijen.Select(r => r.ArtikelId).ToHashSet();
        foreach (var (artikelId, rest) in Teveel)
        {
            var d = delen.First(o => o.ArtikelId == artikelId && o.StapId is not null);
            var totaal = inStappen.GetValueOrDefault(artikelId);
            Verschillen.Add(new StuklijstVerschil(inLijst.Contains(artikelId) ? StuklijstVerschil.TeVeel : StuklijstVerschil.NietInLijst,
                artikelId, d.Code, d.Omschrijving, rest, totaal - rest, totaal));
        }
        var over = new List<StukKnoop>();
        void Zoek(IEnumerable<StukKnoop> knopen)
        {
            foreach (var k in knopen)
            {
                if (k.Klaar) continue;
                if (k.Kinderen.Count > 0 && k.Opengeklapt) Zoek(k.Kinderen);
                else if (k.Over > 0) over.Add(k);
            }
        }
        Zoek(Wortels);
        foreach (var g in over.GroupBy(k => k.ArtikelId))
        {
            var totaal = inStappen.GetValueOrDefault(g.Key);
            Verschillen.Add(new StuklijstVerschil(totaal > 0 ? StuklijstVerschil.TeWeinig : StuklijstVerschil.GeenStap,
                g.Key, g.First().Code, g.First().Omschrijving, g.Sum(k => k.Over), g.Sum(k => k.Nodig), totaal));
        }
        string[] volgorde = { StuklijstVerschil.NietInLijst, StuklijstVerschil.TeVeel, StuklijstVerschil.TeWeinig, StuklijstVerschil.GeenStap };
        Verschillen.Sort((a, b) => Array.IndexOf(volgorde, a.Soort) is var x && Array.IndexOf(volgorde, b.Soort) is var y && x != y
            ? x.CompareTo(y) : string.Compare(a.Nummer, b.Nummer, StringComparison.OrdinalIgnoreCase));
    }

    public IEnumerable<StukKnoop> Alle => Wortels.SelectMany(w => w.MetAllesEronder());
}

/// <summary>Een regel van de vastgelegde stuklijst: het aantal van een artikel in het hele product.</summary>
public record StandRegel(int ArtikelId, decimal Aantal, string Code, string Omschrijving);

/// <summary>
/// De stuklijst van een producttype zoals hij voor het laatst is vastgelegd (ProductOpbouwStuklijstStand_MariaDB.sql):
/// de tweede vorm van stap 4 (wens Peter 3-12-2026). Daarmee is te zien wat er sindsdien veranderd is.
/// </summary>
public sealed class StuklijstStand
{
    public DateTime Op { get; init; }
    public List<StandRegel> Regels { get; init; } = new();
}

/// <summary>Eén wijziging in de stuklijst sinds de vastgelegde stand, per artikel.</summary>
public record StuklijstWijziging(string Soort, int ArtikelId, string Code, string Omschrijving, decimal Was, decimal Nu)
{
    public const string Nieuw = "nieuw";
    public const string Vervallen = "vervallen";
    public const string Aantal = "aantal";

    private static readonly System.Globalization.CultureInfo Nl = System.Globalization.CultureInfo.GetCultureInfo("nl-NL");
    private static string N(decimal d) => d.ToString("0.###", Nl);
    public string Nummer => Code.Length > 0 ? Code : ArtikelId.ToString();
    public string Tekst => Soort switch
    {
        Nieuw => $"nieuw · {N(Nu)}×",
        Vervallen => $"vervallen · was {N(Was)}×",
        _ => $"aantal {N(Was)} → {N(Nu)}",
    };
}

/// <summary>Vergelijkt de stuklijst van nu met de vastgelegde stand (zonder database).</summary>
public static class StuklijstVergelijking
{
    /// <summary>
    /// Per artikel het aantal in het hele product: het aantal van de regel maal de aantallen van de samenstellingen
    /// erboven, opgeteld over alle plekken. Samenstellingen tellen zelf ook mee. Een kring in de stuklijst stopt.
    /// </summary>
    public static Dictionary<int, decimal> Totalen(int wortelArtikelId, IEnumerable<StuklijstRij> rijen)
    {
        var uit = new Dictionary<int, decimal>();
        var perOuder = rijen.Where(r => r.ArtikelId != 0).GroupBy(r => r.ParentArtikelId).ToDictionary(g => g.Key, g => g.ToList());
        void Loop(int ouderId, decimal factor, HashSet<int> opWeg)
        {
            if (!perOuder.TryGetValue(ouderId, out var regels)) return;
            foreach (var r in regels)
            {
                var aantal = r.Aantal * factor;
                uit[r.ArtikelId] = uit.GetValueOrDefault(r.ArtikelId) + aantal;
                if (aantal > 0 && opWeg.Add(r.ArtikelId)) { Loop(r.ArtikelId, aantal, opWeg); opWeg.Remove(r.ArtikelId); }
            }
        }
        if (wortelArtikelId != 0) Loop(wortelArtikelId, 1, new HashSet<int> { wortelArtikelId });
        // zoals de database ze bewaart (DECIMAL met drie cijfers achter de komma), anders lijkt een afronding een wijziging
        foreach (var id in uit.Keys.ToList()) uit[id] = Math.Round(uit[id], 3);
        return uit;
    }

    /// <summary>Wat er in de stuklijst veranderd is sinds de stand: eerst nieuw, dan aantal gewijzigd, dan vervallen.</summary>
    public static List<StuklijstWijziging> Wijzigingen(StuklijstStand stand, int wortelArtikelId, IReadOnlyCollection<StuklijstRij> rijen)
    {
        var nu = Totalen(wortelArtikelId, rijen);
        var toen = stand.Regels.Where(r => r.ArtikelId != 0).ToDictionary(r => r.ArtikelId);
        var naam = rijen.GroupBy(r => r.ArtikelId).ToDictionary(g => g.Key, g => g.First());
        var uit = new List<StuklijstWijziging>();
        foreach (var (id, aantal) in nu)
        {
            var r = naam[id];
            if (!toen.TryGetValue(id, out var was)) uit.Add(new StuklijstWijziging(StuklijstWijziging.Nieuw, id, r.Code, r.Omschrijving, 0, aantal));
            else if (was.Aantal != aantal) uit.Add(new StuklijstWijziging(StuklijstWijziging.Aantal, id, r.Code, r.Omschrijving, was.Aantal, aantal));
        }
        foreach (var was in toen.Values.Where(t => !nu.ContainsKey(t.ArtikelId)))
            uit.Add(new StuklijstWijziging(StuklijstWijziging.Vervallen, was.ArtikelId, was.Code, was.Omschrijving, was.Aantal, 0));
        string[] volgorde = { StuklijstWijziging.Nieuw, StuklijstWijziging.Aantal, StuklijstWijziging.Vervallen };
        return uit.OrderBy(w => Array.IndexOf(volgorde, w.Soort)).ThenBy(w => w.Nummer, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>De wijzigingen in één regel ("2 nieuw · 1 vervallen"); leeg als er geen zijn.</summary>
    public static string Samenvatting(IReadOnlyCollection<StuklijstWijziging> wijzigingen)
    {
        var delen = new List<string>();
        void Tel(string soort, string tekst) { var n = wijzigingen.Count(w => w.Soort == soort); if (n > 0) delen.Add($"{n} {tekst}"); }
        Tel(StuklijstWijziging.Nieuw, "nieuw");
        Tel(StuklijstWijziging.Aantal, "aantal gewijzigd");
        Tel(StuklijstWijziging.Vervallen, "vervallen");
        return string.Join(" · ", delen);
    }
}

public static class OpbouwSoort
{
    public const string Opbouw = "opbouw";
    public const string Controle = "controle";
}

public static class OpbouwStore
{
    /// <summary>
    /// FileStore.StoreType voor hands-on documenten bij een opbouwstap (MasterID = OpbouwStapID). Was 330, maar dat is
    /// de soort van de bezoekverslagen (BezoekVenster.StoreTypeBezoek): een document bij stap 7 zou dan ook bij
    /// bezoekverslag 7 staan. Sinds 12-11-2026 een eigen soort; er stonden toen nog geen bestanden met 330.
    /// </summary>
    public const int Stap = 331;
    /// <summary>FileStore.StoreType voor foto's bij een fout in de opbouw (MasterID = BlokkadeID).</summary>
    public const int Blokkade = 332;
}
