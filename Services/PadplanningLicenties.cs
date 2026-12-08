using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MySqlConnector;

namespace EverythingApp.Services;

// ============================================================================================================
//  Tools ▸ Licenties ▸ Padplanning (2-12-2026): de License Manager van MPR PathPlanning in de MDE-app.
//  Opzet van Arnold (LICENSE-WEB-SPEC.md, 1-12-2026). De applicatie bij de klant verandert niet: die controleert
//  een licentie zonder verbinding, met de publieke sleutel die erin zit.
//
//  8-12-2026: formaat 2 (LICENSE-TOOL-SPEC.md 2.0 van Kees). Een licentie hangt niet meer aan de Machine ID maar aan
//  hardware-onderdelen van de pc (TPM, netwerkpoorten, schijf) en een aantal dat moet kloppen. De app geeft alleen nog
//  formaat 2 uit en neemt alleen formaat 2-aanvragen in; licenties in formaat 1 blijven staan en blijven op te halen.
// ============================================================================================================

public record PpKlant(string Id, string Naam, string Contact, string Notities, DateTime? Gemaakt, string Door);
public record PpProject(string Id, string KlantId, string Naam, string Locatie, string Integrator, string Notities, DateTime? Gemaakt, string Door);
public record PpMachine(string Id, string ProjectId, string Naam, string Notities, DateTime? Gemaakt, string Door);

/// <summary>Een pc van een machine. <paramref name="Vingerafdruk"/> is de "Machine ID" van de applicatie.</summary>
public record PpHardware(string Id, string MachineRef, string Vingerafdruk, int Versie, string SmbiosHash, string GuidHash,
                         string SysDiskHash, string FysDiskHash, string MacHash, string Bron, string Computernaam, bool Vm,
                         string VmHypervisor, string VmFabrikant, string VmModel, string Status, DateTime? EerstGezien, DateTime? Vervangen)
{
    public bool Actief => Status == "Active";

    // Formaat 2: de onderdelen waar een licentie aan gebonden wordt. FysDiskHash (hierboven) is het derde onderdeel.
    public string TpmHash { get; init; } = "";
    /// <summary>Alle vaste netwerkpoorten samen, één hash.</summary>
    public string OnboardMacHash { get; init; } = "";
    public int OnboardMacAantal { get; init; }

    /// <summary>De onderdelen die deze pc heeft, in de vaste volgorde Tpm, Mac, Disk. Leeg zolang van de pc alleen een
    /// aanvraag in formaat 1 bekend is (Machine ID-rekenwijze 1 of 2).</summary>
    public List<(string Naam, string Hash)> Onderdelen => Versie < 3 ? new() : PadplanningLicenties.OnderdelenVan(TpmHash, OnboardMacHash, FysDiskHash);
}

public record PpAanvraag(string Id, string HardwareId, string? VerzoekId, DateTime? Ontvangen, string Door, string Json,
                         string AppVersie, string IniVersie, string OsVersie, string Opmerking, bool Handmatig);

public record PpLicentie(string Id, string LicentieId, string HardwareId, string? AanvraagId, string Type, DateTime Uitgegeven,
                         DateTime? GeldigTot, bool Vm, string SleutelId, string Payload, string Sha256, string Handtekening,
                         byte[] Bestand, string Status, string Door, string Reden, string Notities, string Map)
{
    public bool Actief => Status == "Active";
    /// <summary>De onderdelen in de licentie, bv. "Tpm,Mac,Disk"; leeg bij een licentie in formaat 1.</summary>
    public string Onderdelen { get; init; } = "";
    /// <summary>Hoeveel van de onderdelen moeten kloppen; 0 bij formaat 1.</summary>
    public int Vereist { get; init; }
    public bool Formaat1 => Onderdelen.Length == 0;
    /// <summary>"1 (Machine ID)" of "2 van 3 (TPM, netwerkpoorten, schijf)".</summary>
    public string FormaatTekst
    {
        get
        {
            if (Formaat1) return "1 (Machine ID)";
            var codes = Onderdelen.Split(',', StringSplitOptions.RemoveEmptyEntries);
            return $"{Vereist} van {codes.Length} ({PadplanningLicenties.OnderdelenTekst(codes)})";
        }
    }
    /// <summary>Actief en (bij een proeflicentie) nog niet verlopen.</summary>
    public bool Geldig(DateTime vandaag) => Actief && (GeldigTot is null || GeldigTot.Value.Date >= vandaag.Date);
}

public record PpSleutel(string Id, string PubliekeSleutel, DateTime? Gemaakt, string Door, string Status)
{
    public bool Actief => Status == "Active";
}

public record PpLogregel(long Id, DateTime Op, string Door, string Gebeurtenis, string? LicentieId, string? Vingerafdruk, string? KlantId, string Tekst);

/// <summary>De licentiestand van een machine: de kleur van de stip en de tekst erbij.</summary>
public record PpStaat(string Kleur, string Tekst, string Soort, DateTime? GeldigTot, int? DagenOver)
{
    /// <summary>De licentie waar de stand op rust is er een in formaat 1.</summary>
    public bool Formaat1 { get; init; }
    /// <summary>De licentie zit op de vervangen pc: er is een nieuwe aanvraag, maar nog geen licentie voor de nieuwe pc.</summary>
    public bool OpenVervanging { get; init; }
    /// <summary>Het formaat van die licentie ("1 (Machine ID)", "2 van 3 (…)"); leeg zonder licentie.</summary>
    public string Formaat { get; init; } = "";
}

/// <summary>Een melding voor de gebruiker (een bedrijfsregel die iets tegenhoudt); de tekst kan zo op het scherm.</summary>
public class PpFout : Exception
{
    public PpFout(string tekst) : base(tekst) { }
}

/// <summary>Alles wat de licentiebeheerder weet, in een keer geladen (het zijn kleine tabellen).</summary>
public class PpStand
{
    public List<PpKlant> Klanten { get; init; } = new();
    public List<PpProject> Projecten { get; init; } = new();
    public List<PpMachine> Machines { get; init; } = new();
    public List<PpHardware> Hardware { get; init; } = new();
    public List<PpAanvraag> Aanvragen { get; init; } = new();
    public List<PpLicentie> Licenties { get; init; } = new();
    public List<PpSleutel> Sleutels { get; init; } = new();
    public List<PpLogregel> Logboek { get; init; } = new();

    public PpKlant? Klant(string? id) => Klanten.FirstOrDefault(k => k.Id == id);
    public PpProject? Project(string? id) => Projecten.FirstOrDefault(p => p.Id == id);
    public PpMachine? Machine(string? id) => Machines.FirstOrDefault(m => m.Id == id);
    public PpHardware? Pc(string? id) => Hardware.FirstOrDefault(h => h.Id == id);
    /// <summary>De pc waar de machine nu op draait (de enige met status Active).</summary>
    public PpHardware? ActievePc(string machineId) => Hardware.FirstOrDefault(h => h.MachineRef == machineId && h.Actief);
    public PpHardware? OpVingerafdruk(string vingerafdruk)
        => Hardware.FirstOrDefault(h => string.Equals(h.Vingerafdruk, vingerafdruk, StringComparison.OrdinalIgnoreCase));
    public IEnumerable<PpMachine> MachinesVan(PpProject p) => Machines.Where(m => m.ProjectId == p.Id);
    public IEnumerable<PpMachine> MachinesVan(PpKlant k) => Machines.Where(m => Project(m.ProjectId)?.KlantId == k.Id);

    /// <summary>De licenties van een machine, over al zijn pc's, nieuwste eerst.</summary>
    public List<PpLicentie> LicentiesVan(string machineId)
    {
        var pcs = Hardware.Where(h => h.MachineRef == machineId).Select(h => h.Id).ToHashSet();
        return Licenties.Where(l => pcs.Contains(l.HardwareId)).OrderByDescending(l => l.Uitgegeven).ThenByDescending(l => l.Status == "Active").ToList();
    }

    /// <summary>Groen = volledige licentie, geel = proeflicentie, rood = geen of verlopen; gerekend op de pc van nu.</summary>
    public PpStaat Staat(PpMachine m, DateTime vandaag)
    {
        var pc = ActievePc(m.Id);
        if (pc is null) return new("rood", "Geen pc bekend", "Geen", null, null);
        var actief = Licenties.Where(l => l.HardwareId == pc.Id && l.Actief).ToList();
        // Heeft de nieuwe pc nog geen licentie, dan telt de actieve licentie van de vervangen pc nog: de klant kan nog op
        // de oude applicatie draaien (IS-11). Dat heet een open vervanging.
        var open = false;
        if (actief.Count == 0)
        {
            var oud = Hardware.Where(h => h.MachineRef == m.Id && !h.Actief).Select(h => h.Id).ToHashSet();
            actief = Licenties.Where(l => oud.Contains(l.HardwareId) && l.Actief).ToList();
            open = actief.Count > 0;
        }
        PpStaat Met(PpStaat st, PpLicentie l) => st with
        {
            Tekst = st.Tekst + (l.Formaat1 ? " · formaat 1" : "") + (open ? " · nieuwe aanvraag ontvangen, licentie nog niet uitgegeven" : ""),
            Formaat1 = l.Formaat1, OpenVervanging = open, Formaat = l.FormaatTekst,
        };
        if (actief.Where(l => l.Type == "Full").OrderByDescending(l => l.Uitgegeven).FirstOrDefault() is { } vol)
            return Met(new("groen", "Volledige licentie", "Full", null, null), vol);
        var proef = actief.Where(l => l.Type == "Trial" && l.GeldigTot is not null).OrderByDescending(l => l.GeldigTot).FirstOrDefault();
        if (proef is not null)
        {
            var dagen = (int)(proef.GeldigTot!.Value.Date - vandaag.Date).TotalDays;
            return Met(dagen >= 0
                ? new("geel", $"Proeflicentie · nog {dagen} dag{(dagen == 1 ? "" : "en")} (tot {proef.GeldigTot:d-M-yyyy})", "Trial", proef.GeldigTot, dagen)
                : new("rood", $"Proeflicentie verlopen op {proef.GeldigTot:d-M-yyyy}", "Geen", proef.GeldigTot, dagen), proef);
        }
        return new("rood", "Geen licentie", "Geen", null, null);
    }
}

/// <summary>Wat er uit een aanvraagbestand (LicenseRequest_&lt;MachineId&gt;.json) gelezen is.</summary>
public class PpAanvraagGelezen
{
    public string Json { get; init; } = "";
    public string? VerzoekId { get; init; }
    public string Gemaakt { get; init; } = "";
    public string Vingerafdruk { get; init; } = "";
    public int Versie { get; init; }
    public string SmbiosHash { get; init; } = "";
    public string GuidHash { get; init; } = "";
    public string SysDiskHash { get; init; } = "";
    public string FysDiskHash { get; init; } = "";
    public string MacHash { get; init; } = "";
    public string TpmHash { get; init; } = "";
    public string OnboardMacHash { get; init; } = "";
    public int OnboardMacAantal { get; init; }
    /// <summary>De onderdelen die de pc heeft, in de vaste volgorde Tpm, Mac, Disk.</summary>
    public List<(string Naam, string Hash)> Onderdelen => PadplanningLicenties.OnderdelenVan(TpmHash, OnboardMacHash, FysDiskHash);
    public string Bron { get; init; } = "";
    public bool Vm { get; init; }
    public string VmHypervisor { get; init; } = "";
    public string VmFabrikant { get; init; } = "";
    public string VmModel { get; init; } = "";
    public string Computernaam { get; init; } = "";
    public string OsVersie { get; init; } = "";
    public string AppVersie { get; init; } = "";
    public string IniVersie { get; init; } = "";
    public string Integrator { get; init; } = "";
    public string MachineNaam { get; init; } = "";
    public string Locatie { get; init; } = "";
    public string Opmerking { get; init; } = "";
}

/// <summary>Waar een aanvraag bij hoort: bestaande klant/project/machine (id) of een nieuwe (naam).</summary>
public class PpInname
{
    public string? KlantId { get; set; }
    public string NieuweKlant { get; set; } = "";
    public string? ProjectId { get; set; }
    public string NieuwProject { get; set; } = "";
    public string Locatie { get; set; } = "";
    public string Integrator { get; set; } = "";
    /// <summary>Een bestaande machine = deze aanvraag komt van een vervangende pc.</summary>
    public string? MachineId { get; set; }
    public string MachineNaam { get; set; } = "";
}

/// <summary>Wat er in een keer weggeschreven wordt (een transactie): regels die erbij komen of veranderen, wat weg mag, en het logboek.</summary>
internal class PpMutatie
{
    public List<PpKlant> Klanten = new();
    public List<PpProject> Projecten = new();
    public List<PpMachine> Machines = new();
    public List<PpHardware> Hardware = new();
    public List<PpAanvraag> Aanvragen = new();
    public List<PpSleutel> Sleutels = new();
    public List<PpLicentie> Licenties = new();
    public List<string> WisProjecten = new();
    public List<string> WisKlanten = new();
    public List<PpLogregel> Log = new();
}

/// <summary>
/// De licenties van MPR PathPlanning: klant › project › machine › pc, aanvragen innemen, licenties ondertekenen en
/// terugvinden, sleutels en een logboek. Tabellen: LicentiesPadplanning_MariaDB.sql (PpLic…).
///
/// <b>Het contract met de applicatie</b> (nagerekend op de 14 licenties die het bureaubladprogramma uitgaf, 2-12-2026):
/// de ondertekende tekst is de payload als JSON op een regel zonder witruimte, velden in vaste volgorde
/// (<see cref="MaakPayload"/>); de handtekening is ECDSA P-256 met SHA-256 over de UTF-8-bytes, als r‖s (64 bytes,
/// Base64); de publieke sleutel is SPKI in Base64. Het bestand PathPlanning.lic is dezelfde payload, ingesprongen,
/// plus "Signature" (<see cref="MaakBestand"/>).
///
/// <b>De privésleutel</b> komt nooit in de database, het logboek of de browser: hij blijft een versleuteld bestand
/// (PKCS#8, PEM) in <c>Licenties:PadplanningMap\keys\&lt;SleutelID&gt;.key</c> op de server, en wie een licentie
/// uitgeeft typt het wachtwoord (keuze gebruiker 2-12-2026). Elke nieuwe licentie wordt na het ondertekenen met de
/// publieke sleutel gecontroleerd voor hij bewaard wordt.
///
/// Met <c>Licenties:Geheugen</c> staat alles in het geheugen (lokaal testen). Toegang: het recht Licenties of Directie;
/// sleutels maken en intrekken alleen Directie (dat bewaakt het scherm).
/// </summary>
public class PadplanningLicenties
{
    private readonly string? _cs;
    private readonly bool _geheugen;
    private readonly string _map;
    /// <summary>Privésleutels uit appsettings.json (Licenties:PadplanningSleutels:&lt;KeyId&gt;), onversleuteld: met zo'n
    /// sleutel wordt zonder wachtwoord ondertekend (besluit Peter en Arnold, 2-12-2026). Nooit tonen of loggen.</summary>
    private readonly Dictionary<string, string> _sleutels = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _slot = new(1, 1);
    private readonly PpStand _mem = new();
    private long _memLog = 1;
    private bool _aanwezig;
    /// <summary>Staan de kolommen van formaat 2 in de database (LicentiesPadplanning_Formaat2_MariaDB.sql)? Alleen 'ja' wordt onthouden.</summary>
    private bool _formaat2;
    public const string ScriptNodig = "Voor licenties in formaat 2 moet eerst LicentiesPadplanning_Formaat2_MariaDB.sql op de database gedraaid worden.";

    public PadplanningLicenties(IConfiguration config)
    {
        _cs = config.GetConnectionString("MDE");
        _geheugen = config.GetValue<bool>("Licenties:Geheugen");
        _map = (config["Licenties:PadplanningMap"] ?? "").Trim();
        if (_map.StartsWith("VUL-IN", StringComparison.OrdinalIgnoreCase)) _map = "";
        foreach (var kind in config.GetSection("Licenties:PadplanningSleutels").GetChildren())
        {
            var waarde = (kind.Value ?? "").Trim();
            if (kind.Key.StartsWith("//") || waarde.Length == 0 || waarde.StartsWith("VUL-IN", StringComparison.OrdinalIgnoreCase)) continue;
            _sleutels[kind.Key] = waarde;
        }
    }

    /// <summary>Staat de privésleutel van deze sleutel in appsettings.json? Dan is er bij het ondertekenen geen wachtwoord nodig.</summary>
    public bool SleutelInInstellingen(string sleutelId) => _sleutels.ContainsKey(sleutelId);

    /// <summary>Een privésleutel uit appsettings.json inlezen: PEM (met kop- en voetregel) of alleen de Base64 op een regel
    /// (PKCS#8 of het EC-formaat). De melding noemt nooit de inhoud.</summary>
    private static void LeesSleutel(ECDsa ec, string sleutelId, string tekst)
    {
        var fout = new PpFout($"De sleutel {sleutelId} in appsettings.json (Licenties:PadplanningSleutels) is niet te lezen. Verwacht: een onversleutelde ECDSA P-256-privésleutel, als PEM of als Base64 op een regel.");
        var versleuteld = new PpFout($"De sleutel {sleutelId} in appsettings.json (Licenties:PadplanningSleutels) is nog versleuteld (met een wachtwoord). Zet daar de onversleutelde sleutel, of haal de regel weg: dan vraagt dit venster om het wachtwoord en ondertekent met het sleutelbestand.");
        try
        {
            if (tekst.Contains("-----BEGIN"))
            {
                if (tekst.Contains("ENCRYPTED")) throw versleuteld;
                ec.ImportFromPem(tekst.Replace("\\n", "\n"));
                return;
            }
            var der = Convert.FromBase64String(string.Concat(tekst.Where(c => !char.IsWhiteSpace(c))));
            // zonder PEM-kop is een versleutelde sleutel alleen aan zijn inhoud te herkennen: het kenmerk van PBES2 of
            // van de oudere PBE-vormen (PKCS#5 / PKCS#12) staat dan vooraan (7-12-2026: zo'n sleutel gaf "niet te lezen")
            if (Bevat(der, Pkcs5) || Bevat(der, Pkcs12Pbe)) throw versleuteld;
            try { ec.ImportPkcs8PrivateKey(der, out _); }
            catch (CryptographicException) { ec.ImportECPrivateKey(der, out _); }
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or ArgumentException) { throw fout; }
    }

    private static readonly byte[] Pkcs5 = { 0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x05 };            // 1.2.840.113549.1.5.x
    private static readonly byte[] Pkcs12Pbe = { 0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x0C, 0x01 };  // 1.2.840.113549.1.12.1.x
    private static bool Bevat(byte[] in_, byte[] stuk) => in_.AsSpan(0, Math.Min(in_.Length, 64)).IndexOf(stuk) >= 0;

    public bool Geheugen => _geheugen;
    private bool Live => !_geheugen && !string.IsNullOrWhiteSpace(_cs) && !_cs!.Contains("REPLACE_");
    public bool Beschikbaar => _geheugen || Live;
    /// <summary>De gegevensmap van de licentiebeheerder op de server (database.json, keys, Licenses); leeg = niet ingesteld.</summary>
    public string Map => _map;
    public bool MapBereikbaar => _map.Length > 0 && Directory.Exists(_map);
    private string Sleutelmap => Path.Combine(_map, "keys");

    // ============================================================================================ het contract

    private static readonly Regex SleutelIdVorm = new(@"^[A-Za-z0-9][A-Za-z0-9._-]{2,63}$", RegexOptions.Compiled);

    /// <summary>De onderdelen waar een licentie aan gebonden kan worden, in de vaste volgorde van de ondertekende tekst.</summary>
    public static readonly string[] OnderdeelVolgorde = { "Tpm", "Mac", "Disk" };
    public static string OnderdeelNaam(string code) => code switch { "Tpm" => "TPM", "Mac" => "netwerkpoorten", "Disk" => "schijf", _ => code };
    public static string OnderdelenTekst(IEnumerable<string> codes)
    {
        var lijst = codes.ToList();
        return string.Join(", ", OnderdeelVolgorde.Where(lijst.Contains).Select(OnderdeelNaam));
    }

    /// <summary>De aanwezige onderdelen (hash niet leeg), in de vaste volgorde.</summary>
    public static List<(string Naam, string Hash)> OnderdelenVan(string tpm, string mac, string disk)
        => new[] { ("Tpm", tpm), ("Mac", mac), ("Disk", disk) }.Where(o => !string.IsNullOrEmpty(o.Item2)).ToList();

    /// <summary>Een onderdeel-hash: SHA-256 als 64 hexadecimale hoofdletters.</summary>
    private static readonly Regex HashVorm = new("^[0-9A-F]{64}$", RegexOptions.Compiled);

    /// <summary>
    /// Mag deze tekst in een licentie? Alles behalve stuurtekens (regeleinde, tab): de specificatie (5.1) legt vast hoe
    /// aanhalingstekens, backslash en letters als é en ü in de ondertekende tekst komen, en dat is nagerekend met de
    /// testvectoren (<see cref="Zelftest"/>). Tot 8-12-2026 mocht hier alleen ASCII.
    /// </summary>
    public static bool VeiligeTekst(string s) => !s.Any(char.IsControl);

    /// <summary>Een tekst tussen aanhalingstekens volgens 5.1 regel 4: alleen ", backslash en stuurtekens worden ontsnapt;
    /// al het andere (ook é, ü, €) staat er letterlijk.</summary>
    private static string J(string s)
    {
        var sb = new StringBuilder(s.Length + 2).Append('"');
        foreach (var c in s)
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture)); else sb.Append(c);
                    break;
            }
        return sb.Append('"').ToString();
    }

    /// <summary>
    /// De tekst die ondertekend wordt (formaat 2, specificatie 5.2): een regel, geen witruimte, de velden in deze
    /// volgorde. <paramref name="onderdelen"/> in de volgorde Tpm, Mac, Disk; wat niet meetelt staat er niet in.
    /// Gooit een <see cref="PpFout"/> bij geen onderdeel, een onbekend onderdeel, een waarde die geen hash is of een
    /// <paramref name="vereist"/> buiten 1 … aantal onderdelen.
    /// </summary>
    public static string MaakPayload(string licentieId, string type, string vingerafdruk, IReadOnlyList<(string Naam, string Hash)> onderdelen, int vereist,
                                     string integrator, string machine, string locatie, DateTime uitgegeven, DateTime? geldigTot, bool vm, string sleutelId)
    {
        if (onderdelen.Count == 0) throw new PpFout("Een licentie heeft minstens één hardware-onderdeel nodig.");
        if (onderdelen.Any(o => !OnderdeelVolgorde.Contains(o.Naam)) || onderdelen.Select(o => o.Naam).Distinct().Count() != onderdelen.Count)
            throw new PpFout("Onbekend of dubbel hardware-onderdeel in de licentie.");
        if (onderdelen.Any(o => !HashVorm.IsMatch(o.Hash))) throw new PpFout("Een hardware-onderdeel heeft geen geldige hash (64 hexadecimale hoofdletters).");
        if (vereist < 1 || vereist > onderdelen.Count) throw new PpFout($"Het aantal onderdelen dat moet kloppen ligt tussen 1 en {onderdelen.Count}.");
        var delen = OnderdeelVolgorde.Where(c => onderdelen.Any(o => o.Naam == c)).Select(c => J(c) + ":" + J(onderdelen.First(o => o.Naam == c).Hash));
        return "{\"Format\":2,\"LicenseId\":" + J(licentieId) + ",\"Type\":" + J(type) + ",\"MachineId\":" + J(vingerafdruk)
             + ",\"Components\":{" + string.Join(",", delen) + "},\"Required\":" + vereist.ToString(CultureInfo.InvariantCulture)
             + ",\"Integrator\":" + J(integrator) + ",\"MachineName\":" + J(machine) + ",\"Location\":" + J(locatie)
             + ",\"IssuedAt\":" + J(uitgegeven.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
             + ",\"ValidUntil\":" + (geldigTot is null ? "null" : J(geldigTot.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)))
             + ",\"AllowVirtualMachine\":" + (vm ? "true" : "false") + ",\"KeyId\":" + J(sleutelId) + "}";
    }

    /// <summary>PathPlanning.lic zoals het bureaubladprogramma het schrijft: twee spaties inspringen, CRLF, geen BOM.
    /// De applicatie leest de waarden en bouwt de ondertekende tekst zelf weer op; de opmaak telt dus niet.</summary>
    public static byte[] MaakBestand(string payload, string handtekening)
    {
        using var doc = JsonDocument.Parse(payload);
        var sb = new StringBuilder("{\r\n  \"Payload\": {\r\n");
        var velden = doc.RootElement.EnumerateObject().ToList();
        for (var i = 0; i < velden.Count; i++)
        {
            sb.Append("    \"").Append(velden[i].Name).Append("\": ");
            if (velden[i].Value.ValueKind == JsonValueKind.Object)
            {
                var leden = velden[i].Value.EnumerateObject().ToList();
                sb.Append("{\r\n");
                for (var j = 0; j < leden.Count; j++)
                    sb.Append("      \"").Append(leden[j].Name).Append("\": ").Append(leden[j].Value.GetRawText()).Append(j < leden.Count - 1 ? ",\r\n" : "\r\n");
                sb.Append("    }");
            }
            else sb.Append(velden[i].Value.GetRawText());
            sb.Append(i < velden.Count - 1 ? ",\r\n" : "\r\n");
        }
        sb.Append("  },\r\n  \"Signature\": \"").Append(handtekening).Append("\"\r\n}\r\n");
        return new UTF8Encoding(false).GetBytes(sb.ToString());
    }

    /// <summary>De ondertekende tekst zoals hij uit een .lic-bestand volgt (velden in de volgorde van het bestand, zonder witruimte).</summary>
    public static (string Payload, string Handtekening, JsonElement Velden) LeesBestand(byte[] bestand)
    {
        var tekst = new UTF8Encoding(false).GetString(bestand).TrimStart('\uFEFF');
        using var doc = JsonDocument.Parse(tekst);
        var p = doc.RootElement.GetProperty("Payload");
        static string Plat(JsonElement v) => v.ValueKind == JsonValueKind.Object
            ? "{" + string.Join(",", v.EnumerateObject().Select(x => "\"" + x.Name + "\":" + Plat(x.Value))) + "}"
            : v.GetRawText();
        return (Plat(p), doc.RootElement.GetProperty("Signature").GetString() ?? "", p.Clone());
    }

    /// <summary>
    /// De testvectoren A en B van LICENSE-TOOL-SPEC.md 2.0 (hoofdstuk 13): de ondertekende tekst die deze code maakt moet
    /// bij de handtekeningen uit de specificatie passen (dan is hij byte voor byte gelijk), en een veranderde tekst mag
    /// dat niet. De sleutel is de openbare testsleutel uit de specificatie, geen echte.
    /// </summary>
    public static List<(string Naam, bool Goed)> Zelftest()
    {
        const string testsleutel = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEH33cjilKrx78R79LBplmVPDQ9dHOWZP6Qw7qqAD/W6FazUzb2CDyX6eF1Yjb6NXXbGqsbFt4fP35fBSl1ZFOTQ==";
        const string handA = "k3UilzvoLUb/x7AEwS6fMUc9t+lUabMTTlf9MqDSsnjPEeCqp3juYHnVxlhSpaqZvHLeQIYCG49cMp+s/smr4w==";
        const string handB = "uZ0KVgknXUitIKekJqF4lpESbfvahY+JlqGiKUw/2raLNnMNJu5OZ0FoGIIPXNOwMDfdMEvnVk/xw1Z079Wqjg==";
        const string pc = "8b2f9c3e-1a4d-8e7f-9b0c-5d6e7f8a9b0c";
        var tpm = ("Tpm", Sha256Hex("MPR-PathPlanning-TEST-TPM"));
        var mac = ("Mac", Sha256Hex("MPR-PathPlanning-TEST-MAC"));
        var disk = ("Disk", Sha256Hex("MPR-PathPlanning-TEST-DISK"));
        var dag = new DateTime(2026, 12, 7);
        string A(IReadOnlyList<(string, string)> onderdelen, int vereist)
            => MaakPayload("0f1e2d3c-4b5a-6978-8796-a5b4c3d2e1f0", "Full", pc, onderdelen, vereist, "Example Integrator BV", "Palletizer line 3", "Rotterdam, NL", dag, null, false, "test-2026");
        var a = A(new[] { tpm, mac, disk }, 2);
        var b = MaakPayload("11111111-2222-4333-8444-555555555555", "Trial", pc, new[] { mac, disk }, 1, "Müller & Söhne GmbH", "Zelle \"A\"", "Köln, DE",
                            dag, new DateTime(2027, 3, 31), true, "test-2026");
        var uit = new List<(string, bool)>
        {
            ("Vector A: de ondertekende tekst is 564 bytes", Encoding.UTF8.GetByteCount(a) == 564),
            ("Vector A: de handtekening uit de specificatie past op onze tekst", Controleer(a, handA, testsleutel)),
            ("Vector B (zonder TPM, aanhalingstekens, ü en ö): 489 bytes", Encoding.UTF8.GetByteCount(b) == 489),
            ("Vector B: de handtekening uit de specificatie past op onze tekst", Controleer(b, handB, testsleutel)),
            ("Vereist 2 naar 1: de handtekening past niet meer", !Controleer(A(new[] { tpm, mac, disk }, 1), handA, testsleutel)),
            ("TPM weggelaten: de handtekening past niet meer", !Controleer(A(new[] { mac, disk }, 2), handA, testsleutel)),
            ("Het licentiebestand geeft dezelfde tekst terug (A en B)",
                LeesBestand(MaakBestand(a, handA)).Payload == a && LeesBestand(MaakBestand(b, handB)).Payload == b),
        };
        using (var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256))
        {
            var hand = Convert.ToBase64String(ec.SignData(Encoding.UTF8.GetBytes(a), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
            var publiek = Convert.ToBase64String(ec.ExportSubjectPublicKeyInfo());
            uit.Add(("Ondertekenen en controleren met een wegwerpsleutel", hand.Length == 88 && Controleer(a, hand, publiek) && !Controleer(a + " ", hand, publiek)));
        }
        return uit;
    }

    public static string Sha256Hex(string tekst) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(tekst)));

    /// <summary>Klopt de handtekening (ECDSA P-256, SHA-256, r‖s) bij deze tekst en deze publieke sleutel?</summary>
    public static bool Controleer(string payload, string handtekening, string publiekeSleutel)
    {
        try
        {
            using var ec = ECDsa.Create();
            ec.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publiekeSleutel.Trim()), out _);
            return ec.VerifyData(Encoding.UTF8.GetBytes(payload), Convert.FromBase64String(handtekening), HashAlgorithmName.SHA256,
                                 DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException) { return false; }
    }

    /// <summary>Ondertekenen. Staat de sleutel in appsettings.json, dan daarmee en zonder wachtwoord; anders met het
    /// versleutelde sleutelbestand op de server en het wachtwoord, dat in het geheugen van deze aanroep blijft.</summary>
    private string Onderteken(string payload, string sleutelId, string wachtwoord)
    {
        if (!SleutelIdVorm.IsMatch(sleutelId)) throw new PpFout("Ongeldige sleutelnaam.");
        if (_sleutels.TryGetValue(sleutelId, out var uitInstelling))
        {
            using var eigen = ECDsa.Create();
            LeesSleutel(eigen, sleutelId, uitInstelling);
            return Convert.ToBase64String(eigen.SignData(Encoding.UTF8.GetBytes(payload), HashAlgorithmName.SHA256,
                                                         DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
        }
        if (_map.Length == 0) throw new PpFout("De map van de licentiebeheerder is niet ingesteld (Licenties:PadplanningMap in appsettings.json).");
        var pad = Path.Combine(Sleutelmap, sleutelId + ".key");
        if (!File.Exists(pad)) throw new PpFout($"Het sleutelbestand {sleutelId}.key staat niet in de map keys op de server.");
        if (string.IsNullOrEmpty(wachtwoord)) throw new PpFout("Typ het wachtwoord van de sleutel.");
        using var ec = ECDsa.Create();
        try { ec.ImportFromEncryptedPem(File.ReadAllText(pad), wachtwoord); }
        catch (CryptographicException) { throw new PpFout("Het wachtwoord van de sleutel klopt niet."); }
        catch (ArgumentException) { throw new PpFout($"Het sleutelbestand {sleutelId}.key is geen versleutelde privésleutel."); }
        return Convert.ToBase64String(ec.SignData(Encoding.UTF8.GetBytes(payload), HashAlgorithmName.SHA256,
                                                  DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
    }

    /// <summary>Staat het sleutelbestand van deze sleutel op de server?</summary>
    public bool SleutelbestandAanwezig(string sleutelId)
        => _map.Length > 0 && SleutelIdVorm.IsMatch(sleutelId) && File.Exists(Path.Combine(Sleutelmap, sleutelId + ".key"));

    /// <summary>De regel voor <c>Licensing.PublicKeys</c> in de applicatie.</summary>
    public static string Fragment(PpSleutel s) => "{\"" + s.Id + "\", \"" + s.PubliekeSleutel + "\"}";

    // ============================================================================================ het aanvraagbestand

    private static string T(JsonElement el, string naam)
        => el.ValueKind == JsonValueKind.Object && el.TryGetProperty(naam, out var v)
            ? v.ValueKind switch { JsonValueKind.String => v.GetString() ?? "", JsonValueKind.Null or JsonValueKind.Undefined => "", _ => v.GetRawText() }
            : "";

    private static string Guid36(string s) => Guid.TryParse(s, out var g) ? g.ToString("D") : "";

    /// <summary>Het aanvraagbestand lezen en controleren. Er wordt niets uit uitgevoerd of als opmaak getoond: het is alleen gegevens.</summary>
    public static PpAanvraagGelezen LeesAanvraag(string json)
    {
        json = (json ?? "").Trim().TrimStart('﻿');
        if (json.Length == 0) throw new PpFout("Het aanvraagbestand is leeg.");
        if (Encoding.UTF8.GetByteCount(json) > 64 * 1024) throw new PpFout("Het aanvraagbestand is groter dan 64 kB; dat is geen licentieaanvraag.");
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); }
        catch (JsonException) { throw new PpFout("Dit is geen geldig aanvraagbestand (geen JSON)."); }
        using (doc)
        {
            var r = doc.RootElement;
            if (r.ValueKind != JsonValueKind.Object) throw new PpFout("Dit is geen aanvraagbestand van MPR PathPlanning.");
            if (T(r, "Format") == "1")
                throw new PpFout("Deze aanvraag komt van een oude MPR PathPlanning (formaat 1); die accepteert alleen licenties in het oude formaat, en die worden niet meer uitgegeven. Werk MPR PathPlanning bij op die pc en stuur een nieuwe aanvraag.");
            if (T(r, "Format") != "2") throw new PpFout($"Onbekend formaat van het aanvraagbestand (Format {T(r, "Format")}; verwacht 2).");
            var id = Guid36(T(r, "MachineId"));
            if (id.Length == 0) throw new PpFout("In het aanvraagbestand staat geen geldige Machine ID.");
            var f = r.TryGetProperty("Fingerprint", out var fp) ? fp : default;
            var vm = r.TryGetProperty("VirtualMachine", out var v) ? v : default;
            var om = r.TryGetProperty("Environment", out var e) ? e : default;
            int.TryParse(T(f, "MachineIdVersion"), out var versie);
            var verzoek = Guid36(T(r, "RequestId"));
            // de drie onderdelen waar een licentie aan gebonden wordt: leeg = de pc heeft het niet
            string Onderdeel(string veld, string naam)
            {
                var h = T(f, veld).Trim().ToUpperInvariant();
                if (h.Length > 0 && !HashVorm.IsMatch(h)) throw new PpFout($"In het aanvraagbestand is de waarde van {naam} geen geldige hash (64 hexadecimale tekens).");
                return h;
            }
            var tpm = Onderdeel("TpmEkHash", "de TPM");
            var poorten = Onderdeel("OnboardMacHash", "de netwerkpoorten");
            var schijf = Onderdeel("PhysicalDiskSerialHash", "de schijf");
            if (tpm.Length + poorten.Length + schijf.Length == 0)
                throw new PpFout("In het aanvraagbestand staat geen enkel hardware-onderdeel (TPM, netwerkpoorten, schijf); daar is geen licentie aan te binden.");
            int.TryParse(T(f, "OnboardMacCount"), out var aantalPoorten);
            return new PpAanvraagGelezen
            {
                TpmHash = tpm, OnboardMacHash = poorten, OnboardMacAantal = aantalPoorten,
                Json = json, VerzoekId = verzoek.Length > 0 ? verzoek : null, Gemaakt = T(r, "CreatedAt"), Vingerafdruk = id, Versie = versie,
                SmbiosHash = T(f, "SmbiosUuidHash"), GuidHash = T(f, "MachineGuidHash"), SysDiskHash = T(f, "SystemDiskSerialHash"),
                FysDiskHash = schijf, MacHash = T(f, "MacAddressHash"), Bron = T(f, "Source"),
                Vm = T(vm, "Detected") == "true", VmHypervisor = T(vm, "Hypervisor"), VmFabrikant = T(vm, "Manufacturer"), VmModel = T(vm, "Model"),
                Computernaam = T(om, "ComputerName"), OsVersie = T(om, "OsVersion"), AppVersie = T(om, "ApplicationVersion"), IniVersie = T(om, "IniVersion"),
                Integrator = T(r, "Integrator").Trim(), MachineNaam = T(r, "MachineName").Trim(), Locatie = T(r, "Location").Trim(), Opmerking = T(r, "Remarks").Trim(),
            };
        }
    }

    private static bool Zelfde(string a, string b) => a.Length > 0 && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>Per andere machine (zijn pc's samen): is het dezelfde Windows-installatie, en zo ja een kloon (een pc die
    /// al formaat 2 stuurde) of de pc zelf van voor de update (alleen bekend met een oudere Machine ID-rekenwijze).</summary>
    private static IEnumerable<(PpMachine Machine, List<PpHardware> Pcs, bool Kloon, bool Update)> AndereMachines(PpAanvraagGelezen a, PpStand s)
    {
        var eigen = s.OpVingerafdruk(a.Vingerafdruk)?.MachineRef;
        foreach (var groep in s.Hardware.Where(h => h.MachineRef != eigen).GroupBy(h => h.MachineRef))
        {
            if (s.Machine(groep.Key) is not { } machine) continue;
            var pcs = groep.ToList();
            var zelfdeWindows = pcs.Where(h => Zelfde(h.GuidHash, a.GuidHash)).ToList();
            var kloon = zelfdeWindows.Any(h => h.Versie >= 3);
            yield return (machine, pcs, kloon, zelfdeWindows.Count > 0 && !kloon);
        }
    }

    /// <summary>
    /// Waar je bij deze pc op moet letten voor je een licentie geeft (RQ-6), één regel per andere machine. Rood = een
    /// gekopieerde Windows-installatie of een virtuele pc. De update van MPR PathPlanning geeft elke pc een nieuwe
    /// Machine ID; de eerste formaat 2-aanvraag van een bekende pc is dan alleen aan zijn Windows-installatie te herkennen.
    /// </summary>
    public static List<(string Tekst, bool Rood)> Waarschuwingen(PpAanvraagGelezen a, PpStand s)
    {
        var uit = new List<(string, bool)>();
        if (a.Vm)
            uit.Add(($"Dit is een virtuele pc ({string.Join(" ", new[] { a.VmHypervisor, a.VmFabrikant, a.VmModel }.Where(t => t.Length > 0))}). Een licentie werkt daar niet.", true));
        var heeft = a.Onderdelen.Select(o => o.Naam).ToList();
        var mist = OnderdeelVolgorde.Where(c => !heeft.Contains(c)).ToList();
        if (mist.Count > 0)
            uit.Add(($"Deze pc meldt geen {string.Join(" en geen ", mist.Select(OnderdeelNaam))}. De licentie kan alleen gebonden worden aan: {OnderdelenTekst(heeft)}.", false));
        if (s.OpVingerafdruk(a.Vingerafdruk) is { Versie: >= 3 } vorige)
        {
            var anders = new List<string>();
            if (!string.Equals(vorige.TpmHash, a.TpmHash, StringComparison.OrdinalIgnoreCase)) anders.Add("TPM");
            if (!string.Equals(vorige.OnboardMacHash, a.OnboardMacHash, StringComparison.OrdinalIgnoreCase)) anders.Add("netwerkpoorten");
            if (!string.Equals(vorige.FysDiskHash, a.FysDiskHash, StringComparison.OrdinalIgnoreCase)) anders.Add("schijf");
            if (anders.Count > 0)
                uit.Add(($"Sinds de vorige aanvraag van deze pc is veranderd: {string.Join(", ", anders)} (een gerepareerde pc?). De bewaarde gegevens worden vervangen door die uit deze aanvraag; een nieuwe licentie wordt aan de hardware van nu gebonden.", false));
        }
        string Naam(PpMachine m) { var p = s.Project(m.ProjectId); return $"{s.Klant(p?.KlantId)?.Naam} · {p?.Naam} · {m.Naam}"; }
        foreach (var (machine, pcs, kloon, update) in AndereMachines(a, s))
        {
            var namen = string.Join(", ", pcs.Select(h => h.Computernaam).Where(n => n.Length > 0).Distinct());
            if (kloon)
                uit.Add(($"Dezelfde Windows-installatie als een pc van {Naam(machine)} ({namen}) die al een aanvraag in formaat 2 stuurde: een gekopieerde Windows-installatie. Controleer de pc-naam voor je een licentie geeft.", true));
            else if (update)
                uit.Add(($"Waarschijnlijk de pc van {Naam(machine)} ({namen}) na de update van MPR PathPlanning (zelfde Windows-installatie): kies die machine. Controleer de pc-naam: een kloon van die pc die als eerste een aanvraag stuurt, ziet er hetzelfde uit.", false));
            var gelijk = new List<string>();
            if (pcs.Any(h => Zelfde(h.TpmHash, a.TpmHash))) gelijk.Add("TPM");
            if (pcs.Any(h => Zelfde(h.OnboardMacHash, a.OnboardMacHash))) gelijk.Add("netwerkpoorten");
            if (pcs.Any(h => Zelfde(h.FysDiskHash, a.FysDiskHash))) gelijk.Add("schijf");
            if (pcs.Any(h => Zelfde(h.SmbiosHash, a.SmbiosHash))) gelijk.Add("SMBIOS-UUID (moederbordserie)");
            if (gelijk.Count > 0)
                uit.Add(($"Zelfde {string.Join(", ", gelijk)} als een pc van {Naam(machine)} ({namen})"
                         + (update ? ": dat past bij dezelfde pc van voor de update." : ". Dezelfde hardware onder een andere Machine ID, of een onderdeel dat uit die pc komt."), false));
        }
        return uit;
    }

    /// <summary>
    /// De machine waar deze aanvraag waarschijnlijk bij hoort na de update van MPR PathPlanning: precies één machine met
    /// dezelfde Windows-installatie die alleen met een oudere Machine ID bekend is, en nergens een kloon. Anders null.
    /// Het scherm kiest die machine alvast voor; de gebruiker kan nog anders kiezen.
    /// </summary>
    public static PpMachine? Voorstel(PpAanvraagGelezen a, PpStand s)
    {
        if (s.OpVingerafdruk(a.Vingerafdruk) is not null) return null;
        var andere = AndereMachines(a, s).ToList();
        if (andere.Any(x => x.Kloon)) return null;
        var kandidaten = andere.Where(x => x.Update).ToList();
        return kandidaten.Count == 1 ? kandidaten[0].Machine : null;
    }

    // ============================================================================================ lezen

    /// <summary>Bestaan de tabellen (LicentiesPadplanning_MariaDB.sql)?</summary>
    public async Task<bool> AanwezigAsync()
    {
        if (_geheugen) return true;
        if (_aanwezig || !Live) return _aanwezig;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME IN ('PpLicKlanten', 'PpLicLicenties', 'PpLicLogboek')", cn);
        return _aanwezig = Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 3;
    }

    public async Task<PpStand> LaadAsync()
    {
        if (_geheugen)
        {
            await _slot.WaitAsync();
            try { return Kopie(_mem); } finally { _slot.Release(); }
        }
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        return await LaadAsync(cn, null, await Formaat2Async(cn, null));
    }

    /// <summary>Kan de app licenties in formaat 2 bewaren (de kolommen staan er, of alles staat in het geheugen)?</summary>
    public bool Formaat2Aanwezig => _geheugen || _formaat2;

    private async Task<bool> Formaat2Async(MySqlConnection cn, MySqlTransaction? tx)
    {
        if (_formaat2) return true;
        await using var cmd = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND " +
            "((TABLE_NAME = 'PpLicHardware' AND COLUMN_NAME IN ('TpmHash', 'OnboardMacHash', 'OnboardMacAantal')) OR " +
            " (TABLE_NAME = 'PpLicLicenties' AND COLUMN_NAME IN ('Onderdelen', 'Vereist')))", cn, tx);
        return _formaat2 = Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 5;
    }

    private static PpStand Kopie(PpStand s) => new()
    {
        Klanten = s.Klanten.ToList(), Projecten = s.Projecten.ToList(), Machines = s.Machines.ToList(), Hardware = s.Hardware.ToList(),
        Aanvragen = s.Aanvragen.ToList(), Licenties = s.Licenties.ToList(), Sleutels = s.Sleutels.ToList(), Logboek = s.Logboek.ToList(),
    };

    private static async Task<PpStand> LaadAsync(MySqlConnection cn, MySqlTransaction? tx, bool formaat2)
    {
        var s = new PpStand();
        static string S(MySqlDataReader r, int i) => r.IsDBNull(i) ? "" : Convert.ToString(r.GetValue(i), CultureInfo.InvariantCulture) ?? "";
        static string? N(MySqlDataReader r, int i) => r.IsDBNull(i) ? null : Convert.ToString(r.GetValue(i), CultureInfo.InvariantCulture);
        static DateTime? D(MySqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetDateTime(i);
        static bool B(MySqlDataReader r, int i) => !r.IsDBNull(i) && Convert.ToInt32(r.GetValue(i)) != 0;
        async Task Lees(string sql, Action<MySqlDataReader> regel)
        {
            await using var cmd = new MySqlCommand(sql, cn, tx);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) regel(r);
        }
        await Lees("SELECT `KlantID`, `Naam`, `Contact`, `Notities`, `Gemaakt`, `GemaaktDoor` FROM `PpLicKlanten` ORDER BY `Naam`",
            r => s.Klanten.Add(new(S(r, 0), S(r, 1), S(r, 2), S(r, 3), D(r, 4), S(r, 5))));
        await Lees("SELECT `ProjectID`, `KlantID`, `Naam`, `Locatie`, `Integrator`, `Notities`, `Gemaakt`, `GemaaktDoor` FROM `PpLicProjecten` ORDER BY `Naam`",
            r => s.Projecten.Add(new(S(r, 0), S(r, 1), S(r, 2), S(r, 3), S(r, 4), S(r, 5), D(r, 6), S(r, 7))));
        await Lees("SELECT `MachineID`, `ProjectID`, `Naam`, `Notities`, `Gemaakt`, `GemaaktDoor` FROM `PpLicMachines` ORDER BY `Naam`",
            r => s.Machines.Add(new(S(r, 0), S(r, 1), S(r, 2), S(r, 3), D(r, 4), S(r, 5))));
        await Lees("SELECT `HardwareID`, `MachineID`, `Vingerafdruk`, `Versie`, `SmbiosHash`, `GuidHash`, `SysDiskHash`, `FysDiskHash`, `MacHash`, `Bron`, " +
                   "`Computernaam`, `Vm`, `VmHypervisor`, `VmFabrikant`, `VmModel`, `Status`, `EerstGezien`, `Vervangen`" +
                   (formaat2 ? ", `TpmHash`, `OnboardMacHash`, `OnboardMacAantal`" : "") + " FROM `PpLicHardware` ORDER BY `EerstGezien`",
            r => s.Hardware.Add(new PpHardware(S(r, 0), S(r, 1), S(r, 2), r.IsDBNull(3) ? 0 : r.GetInt32(3), S(r, 4), S(r, 5), S(r, 6), S(r, 7), S(r, 8), S(r, 9),
                                    S(r, 10), B(r, 11), S(r, 12), S(r, 13), S(r, 14), S(r, 15), D(r, 16), D(r, 17))
            {
                TpmHash = formaat2 ? S(r, 18) : "", OnboardMacHash = formaat2 ? S(r, 19) : "", OnboardMacAantal = formaat2 && !r.IsDBNull(20) ? r.GetInt32(20) : 0,
            }));
        await Lees("SELECT `AanvraagID`, `HardwareID`, `VerzoekID`, `Ontvangen`, `OntvangenDoor`, `Json`, `AppVersie`, `IniVersie`, `OsVersie`, `Opmerking`, `Handmatig` " +
                   "FROM `PpLicAanvragen` ORDER BY `Ontvangen`",
            r => s.Aanvragen.Add(new(S(r, 0), S(r, 1), N(r, 2), D(r, 3), S(r, 4), S(r, 5), S(r, 6), S(r, 7), S(r, 8), S(r, 9), B(r, 10))));
        await Lees("SELECT `SleutelID`, `PubliekeSleutel`, `Gemaakt`, `GemaaktDoor`, `Status` FROM `PpLicSleutels` ORDER BY `Gemaakt`",
            r => s.Sleutels.Add(new(S(r, 0), S(r, 1), D(r, 2), S(r, 3), S(r, 4))));
        await Lees("SELECT `ID`, `LicentieID`, `HardwareID`, `AanvraagID`, `Type`, `Uitgegeven`, `GeldigTot`, `Vm`, `SleutelID`, `Payload`, `Sha256`, `Handtekening`, " +
                   "`Bestand`, `Status`, `Door`, `Reden`, `Notities`, `Map`" + (formaat2 ? ", `Onderdelen`, `Vereist`" : "") + " FROM `PpLicLicenties` ORDER BY `Uitgegeven`",
            r => s.Licenties.Add(new PpLicentie(S(r, 0), S(r, 1), S(r, 2), N(r, 3), S(r, 4), r.GetDateTime(5), D(r, 6), B(r, 7), S(r, 8), S(r, 9), S(r, 10), S(r, 11),
                                     r.IsDBNull(12) ? Array.Empty<byte>() : (byte[])r.GetValue(12), S(r, 13), S(r, 14), S(r, 15), S(r, 16), S(r, 17))
            {
                Onderdelen = formaat2 ? S(r, 18) : "", Vereist = formaat2 && !r.IsDBNull(19) ? r.GetInt32(19) : 0,
            }));
        await Lees("SELECT `LogID`, `Op`, `Door`, `Gebeurtenis`, `LicentieID`, `Vingerafdruk`, `KlantID`, `Tekst` FROM `PpLicLogboek` ORDER BY `LogID`",
            r => s.Logboek.Add(new(r.GetInt64(0), r.GetDateTime(1), S(r, 2), S(r, 3), N(r, 4), N(r, 5), N(r, 6), S(r, 7))));
        return s;
    }

    // ============================================================================================ schrijven

    private static object Db(object? v) => v switch { null => DBNull.Value, string { Length: 0 } => DBNull.Value, _ => v };

    private static async Task Zet(MySqlConnection cn, MySqlTransaction tx, string tabel, string sleutel, params (string Kolom, object? Waarde)[] velden)
    {
        var kol = string.Join(", ", velden.Select(v => $"`{v.Kolom}`"));
        var par = string.Join(", ", velden.Select((_, i) => "@p" + i));
        var bij = string.Join(", ", velden.Where(v => v.Kolom != sleutel).Select(v => $"`{v.Kolom}` = VALUES(`{v.Kolom}`)"));
        await using var cmd = new MySqlCommand($"INSERT INTO `{tabel}` ({kol}) VALUES ({par}) ON DUPLICATE KEY UPDATE {bij}", cn, tx);
        for (var i = 0; i < velden.Length; i++) cmd.Parameters.AddWithValue("@p" + i, velden[i].Waarde ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task Schrijf(MySqlConnection cn, MySqlTransaction tx, PpMutatie m, bool formaat2)
    {
        // ouders voor kinderen (de tabellen verwijzen naar elkaar)
        foreach (var k in m.Klanten)
            await Zet(cn, tx, "PpLicKlanten", "KlantID", ("KlantID", k.Id), ("Naam", k.Naam), ("Contact", Db(k.Contact)), ("Notities", Db(k.Notities)), ("Gemaakt", k.Gemaakt), ("GemaaktDoor", Db(k.Door)));
        foreach (var p in m.Projecten)
            await Zet(cn, tx, "PpLicProjecten", "ProjectID", ("ProjectID", p.Id), ("KlantID", p.KlantId), ("Naam", p.Naam), ("Locatie", p.Locatie), ("Integrator", p.Integrator),
                      ("Notities", Db(p.Notities)), ("Gemaakt", p.Gemaakt), ("GemaaktDoor", Db(p.Door)));
        foreach (var x in m.Machines)
            await Zet(cn, tx, "PpLicMachines", "MachineID", ("MachineID", x.Id), ("ProjectID", x.ProjectId), ("Naam", x.Naam), ("Notities", Db(x.Notities)), ("Gemaakt", x.Gemaakt), ("GemaaktDoor", Db(x.Door)));
        foreach (var h in m.Hardware)
        {
            var velden = new List<(string, object?)>
            {
                ("HardwareID", h.Id), ("MachineID", h.MachineRef), ("Vingerafdruk", h.Vingerafdruk), ("Versie", h.Versie),
                ("SmbiosHash", Db(h.SmbiosHash)), ("GuidHash", Db(h.GuidHash)), ("SysDiskHash", Db(h.SysDiskHash)), ("FysDiskHash", Db(h.FysDiskHash)), ("MacHash", Db(h.MacHash)),
                ("Bron", Db(h.Bron)), ("Computernaam", Db(h.Computernaam)), ("Vm", h.Vm ? 1 : 0), ("VmHypervisor", Db(h.VmHypervisor)), ("VmFabrikant", Db(h.VmFabrikant)),
                ("VmModel", Db(h.VmModel)), ("Status", h.Status), ("EerstGezien", h.EerstGezien), ("Vervangen", h.Vervangen),
            };
            if (formaat2) velden.AddRange(new (string, object?)[] { ("TpmHash", Db(h.TpmHash)), ("OnboardMacHash", Db(h.OnboardMacHash)), ("OnboardMacAantal", h.OnboardMacAantal) });
            await Zet(cn, tx, "PpLicHardware", "HardwareID", velden.ToArray());
        }
        foreach (var a in m.Aanvragen)
            await Zet(cn, tx, "PpLicAanvragen", "AanvraagID", ("AanvraagID", a.Id), ("HardwareID", a.HardwareId), ("VerzoekID", Db(a.VerzoekId)), ("Ontvangen", a.Ontvangen),
                      ("OntvangenDoor", Db(a.Door)), ("Json", a.Json), ("AppVersie", Db(a.AppVersie)), ("IniVersie", Db(a.IniVersie)), ("OsVersie", Db(a.OsVersie)),
                      ("Opmerking", Db(a.Opmerking)), ("Handmatig", a.Handmatig ? 1 : 0));
        foreach (var s in m.Sleutels)
            await Zet(cn, tx, "PpLicSleutels", "SleutelID", ("SleutelID", s.Id), ("PubliekeSleutel", s.PubliekeSleutel), ("Gemaakt", s.Gemaakt), ("GemaaktDoor", Db(s.Door)), ("Status", s.Status));
        foreach (var l in m.Licenties)
        {
            var velden = new List<(string, object?)>
            {
                ("ID", l.Id), ("LicentieID", l.LicentieId), ("HardwareID", l.HardwareId), ("AanvraagID", Db(l.AanvraagId)), ("Type", l.Type),
                ("Uitgegeven", l.Uitgegeven.Date), ("GeldigTot", l.GeldigTot?.Date), ("Vm", l.Vm ? 1 : 0), ("SleutelID", l.SleutelId), ("Payload", l.Payload),
                ("Sha256", l.Sha256), ("Handtekening", l.Handtekening), ("Bestand", l.Bestand), ("Status", l.Status), ("Door", Db(l.Door)), ("Reden", Db(l.Reden)),
                ("Notities", Db(l.Notities)), ("Map", Db(l.Map)),
            };
            if (formaat2) velden.AddRange(new (string, object?)[] { ("Onderdelen", l.Onderdelen), ("Vereist", l.Vereist) });
            await Zet(cn, tx, "PpLicLicenties", "ID", velden.ToArray());
        }
        foreach (var id in m.WisProjecten)
        {
            await using var cmd = new MySqlCommand("DELETE FROM `PpLicProjecten` WHERE `ProjectID` = @id", cn, tx);
            cmd.Parameters.AddWithValue("@id", id);
            await cmd.ExecuteNonQueryAsync();
        }
        foreach (var id in m.WisKlanten)
        {
            await using var cmd = new MySqlCommand("DELETE FROM `PpLicKlanten` WHERE `KlantID` = @id", cn, tx);
            cmd.Parameters.AddWithValue("@id", id);
            await cmd.ExecuteNonQueryAsync();
        }
        foreach (var g in m.Log)
        {
            await using var cmd = new MySqlCommand(
                "INSERT INTO `PpLicLogboek` (`Op`, `Door`, `Gebeurtenis`, `LicentieID`, `Vingerafdruk`, `KlantID`, `Tekst`) VALUES (@op, @door, @g, @l, @v, @k, @t)", cn, tx);
            cmd.Parameters.AddWithValue("@op", g.Op);
            cmd.Parameters.AddWithValue("@door", g.Door);
            cmd.Parameters.AddWithValue("@g", g.Gebeurtenis);
            cmd.Parameters.AddWithValue("@l", Db(g.LicentieId));
            cmd.Parameters.AddWithValue("@v", Db(g.Vingerafdruk));
            cmd.Parameters.AddWithValue("@k", Db(g.KlantId));
            cmd.Parameters.AddWithValue("@t", Db(g.Tekst));
            await cmd.ExecuteNonQueryAsync();
        }
    }

    private void SchrijfGeheugen(PpMutatie m)
    {
        static void Zet<T>(List<T> lijst, IEnumerable<T> nieuw, Func<T, string> id)
        {
            foreach (var n in nieuw)
            {
                var i = lijst.FindIndex(x => id(x) == id(n));
                if (i >= 0) lijst[i] = n; else lijst.Add(n);
            }
        }
        Zet(_mem.Klanten, m.Klanten, x => x.Id); Zet(_mem.Projecten, m.Projecten, x => x.Id); Zet(_mem.Machines, m.Machines, x => x.Id);
        Zet(_mem.Hardware, m.Hardware, x => x.Id); Zet(_mem.Aanvragen, m.Aanvragen, x => x.Id); Zet(_mem.Sleutels, m.Sleutels, x => x.Id);
        Zet(_mem.Licenties, m.Licenties, x => x.Id);
        _mem.Projecten.RemoveAll(p => m.WisProjecten.Contains(p.Id));
        _mem.Klanten.RemoveAll(k => m.WisKlanten.Contains(k.Id));
        foreach (var g in m.Log) _mem.Logboek.Add(g with { Id = _memLog++ });
    }

    /// <summary>
    /// Een wijziging: de stand lezen, de regels toepassen (<paramref name="werk"/> gooit een <see cref="PpFout"/> als het
    /// niet mag) en alles in een transactie wegschrijven, met het logboek. Een voor een (ook over gebruikers heen).
    /// </summary>
    private async Task<T> Wijzig<T>(Func<PpStand, PpMutatie, T> werk)
    {
        await _slot.WaitAsync();
        try
        {
            var m = new PpMutatie();
            if (_geheugen)
            {
                _formaat2 = true;
                var uit = werk(Kopie(_mem), m);
                SchrijfGeheugen(m);
                return uit;
            }
            await using var cn = new MySqlConnection(_cs);
            await cn.OpenAsync();
            var formaat2 = await Formaat2Async(cn, null);
            await using var tx = await cn.BeginTransactionAsync();
            var stand = await LaadAsync(cn, tx, formaat2);
            var resultaat = werk(stand, m);
            await Schrijf(cn, tx, m, formaat2);
            await tx.CommitAsync();
            return resultaat;
        }
        finally { _slot.Release(); }
    }

    private static string Nieuw() => Guid.NewGuid().ToString("D");
    private static DateTime Nu() { var n = DateTime.Now; return new DateTime(n.Year, n.Month, n.Day, n.Hour, n.Minute, n.Second); }
    private static string Kort(string? s, int max) { s = (s ?? "").Trim(); return s.Length <= max ? s : s[..max]; }
    private static PpLogregel Log(string door, string gebeurtenis, string tekst, string? licentie = null, string? vingerafdruk = null, string? klant = null)
        => new(0, Nu(), Kort(door, 64), gebeurtenis, licentie, vingerafdruk, klant, tekst);

    // ------------------------------------------------------------------ klant, project, machine

    public Task<string> BewaarKlantAsync(string? id, string naam, string contact, string notities, string door) => Wijzig((s, m) =>
    {
        naam = Kort(naam, 100);
        if (naam.Length == 0) throw new PpFout("Een klant heeft een naam nodig.");
        if (s.Klanten.Any(k => k.Id != id && string.Equals(k.Naam, naam, StringComparison.OrdinalIgnoreCase))) throw new PpFout($"Er is al een klant {naam}.");
        if (s.Klant(id) is { } oud)
        {
            m.Klanten.Add(oud with { Naam = naam, Contact = Kort(contact, 200), Notities = (notities ?? "").Trim() });
            m.Log.Add(Log(door, "CustomerEdited", naam, klant: oud.Id));
            return oud.Id;
        }
        var k = new PpKlant(Nieuw(), naam, Kort(contact, 200), (notities ?? "").Trim(), Nu(), Kort(door, 64));
        m.Klanten.Add(k);
        m.Log.Add(Log(door, "CustomerCreated", naam, klant: k.Id));
        return k.Id;
    });

    /// <summary>Een klant weghalen kan alleen zolang er geen machines onder staan; zijn lege projecten gaan mee.</summary>
    public Task<bool> WisKlantAsync(string id, string door) => Wijzig((s, m) =>
    {
        var k = s.Klant(id) ?? throw new PpFout("Deze klant bestaat niet meer.");
        if (s.MachinesVan(k).Any()) throw new PpFout("Deze klant heeft machines; een klant met machines blijft bewaard.");
        m.WisProjecten.AddRange(s.Projecten.Where(p => p.KlantId == id).Select(p => p.Id));
        m.WisKlanten.Add(id);
        m.Log.Add(Log(door, "CustomerDeleted", k.Naam, klant: id));
        return true;
    });

    public Task<string> BewaarProjectAsync(string? id, string klantId, string naam, string locatie, string integrator, string notities, string door) => Wijzig((s, m) =>
    {
        naam = Kort(naam, 100); locatie = Kort(locatie, 100); integrator = Kort(integrator, 100);
        var klant = s.Klant(klantId) ?? throw new PpFout("Kies een klant.");
        if (naam.Length == 0) throw new PpFout("Een project heeft een naam nodig.");
        if (locatie.Length == 0 || integrator.Length == 0) throw new PpFout("Locatie en integrator zijn nodig: ze komen in de licentie.");
        if (!VeiligeTekst(locatie) || !VeiligeTekst(integrator))
            throw new PpFout("Locatie en integrator komen in de licentie en mogen geen regeleinden of tabs bevatten.");
        if (s.Project(id) is { } oud)
        {
            m.Projecten.Add(oud with { KlantId = klantId, Naam = naam, Locatie = locatie, Integrator = integrator, Notities = (notities ?? "").Trim() });
            m.Log.Add(Log(door, "ProjectEdited", $"{naam} ({locatie}, {integrator})", klant: klantId));
            return oud.Id;
        }
        var p = new PpProject(Nieuw(), klantId, naam, locatie, integrator, (notities ?? "").Trim(), Nu(), Kort(door, 64));
        m.Projecten.Add(p);
        m.Log.Add(Log(door, "ProjectCreated", $"{naam} ({locatie}, {integrator}) bij {klant.Naam}", klant: klantId));
        return p.Id;
    });

    public Task<bool> WisProjectAsync(string id, string door) => Wijzig((s, m) =>
    {
        var p = s.Project(id) ?? throw new PpFout("Dit project bestaat niet meer.");
        if (s.MachinesVan(p).Any()) throw new PpFout("Dit project heeft machines; een project met machines blijft bewaard.");
        m.WisProjecten.Add(id);
        m.Log.Add(Log(door, "ProjectDeleted", p.Naam, klant: p.KlantId));
        return true;
    });

    /// <summary>Naam, notities of het project van een machine wijzigen (een ander project = verplaatsen).</summary>
    public Task<bool> BewaarMachineAsync(string id, string naam, string projectId, string notities, string door) => Wijzig((s, m) =>
    {
        var oud = s.Machine(id) ?? throw new PpFout("Deze machine bestaat niet meer.");
        naam = Kort(naam, 100);
        if (naam.Length == 0) throw new PpFout("Een machine heeft een naam nodig.");
        if (!VeiligeTekst(naam)) throw new PpFout("De machinenaam komt in de licentie en mag geen regeleinden of tabs bevatten.");
        var project = s.Project(projectId) ?? throw new PpFout("Kies een project.");
        m.Machines.Add(oud with { Naam = naam, ProjectId = projectId, Notities = (notities ?? "").Trim() });
        var vinger = s.ActievePc(id)?.Vingerafdruk;
        if (oud.ProjectId != projectId)
            m.Log.Add(Log(door, "MachineMoved", $"{naam}: van {s.Project(oud.ProjectId)?.Naam} naar {project.Naam} ({s.Klant(project.KlantId)?.Naam})", vingerafdruk: vinger, klant: project.KlantId));
        if (oud.Naam != naam || oud.Notities != (notities ?? "").Trim() || oud.ProjectId == projectId)
            m.Log.Add(Log(door, "MachineEdited", oud.Naam == naam ? naam : $"{oud.Naam} heet nu {naam}", vingerafdruk: vinger, klant: project.KlantId));
        return true;
    });

    // ------------------------------------------------------------------ aanvraag innemen

    /// <summary>
    /// Een aanvraag bewaren. Een bekende Machine ID hoort bij zijn machine (de keuzes in <paramref name="waar"/> tellen
    /// dan niet). Een nieuwe Machine ID bij een bestaande machine = de pc is vervangen: de oude pc wordt Replaced.
    /// Geeft de machine, de pc en de aanvraag terug.
    /// </summary>
    public Task<(string MachineId, string HardwareId, string AanvraagId)> NeemAanvraagInAsync(string json, PpInname waar, string door) => Wijzig((s, m) =>
    {
        var a = LeesAanvraag(json);
        if (!_formaat2) throw new PpFout(ScriptNodig);
        var nu = Nu();
        PpHardware pc;
        PpMachine machine;
        string klantId;
        if (s.OpVingerafdruk(a.Vingerafdruk) is { } bekend)
        {
            // RQ-7: de bewaarde onderdelen worden die uit deze aanvraag, ook als er een weg is: de volgende licentie
            // wordt gebonden aan de hardware zoals die nu is
            pc = bekend with
            {
                Versie = a.Versie, TpmHash = a.TpmHash, OnboardMacHash = a.OnboardMacHash, OnboardMacAantal = a.OnboardMacAantal, FysDiskHash = a.FysDiskHash,
                SmbiosHash = a.SmbiosHash, GuidHash = a.GuidHash, SysDiskHash = a.SysDiskHash, Bron = Kort(a.Bron, 100), Computernaam = Kort(a.Computernaam, 100),
                Vm = a.Vm, VmHypervisor = Kort(a.VmHypervisor, 100), VmFabrikant = Kort(a.VmFabrikant, 100), VmModel = Kort(a.VmModel, 100),
            };
            m.Hardware.Add(pc);
            machine = s.Machine(bekend.MachineRef) ?? throw new PpFout("De machine van deze pc ontbreekt in de gegevens.");
            klantId = s.Project(machine.ProjectId)?.KlantId ?? "";
        }
        else
        {
            if (s.Machine(waar.MachineId) is { } bestaand)
            {
                machine = bestaand;
                klantId = s.Project(machine.ProjectId)?.KlantId ?? "";
            }
            else
            {
                // klant
                if (s.Klant(waar.KlantId) is { } k) klantId = k.Id;
                else
                {
                    var kn = Kort(waar.NieuweKlant, 100);
                    if (kn.Length == 0) throw new PpFout("Kies een klant of typ de naam van een nieuwe klant.");
                    if (s.Klanten.Any(x => string.Equals(x.Naam, kn, StringComparison.OrdinalIgnoreCase))) throw new PpFout($"Er is al een klant {kn}; kies die uit de lijst.");
                    var nk = new PpKlant(Nieuw(), kn, "", "", nu, Kort(door, 64));
                    m.Klanten.Add(nk);
                    m.Log.Add(Log(door, "CustomerCreated", kn, klant: nk.Id));
                    klantId = nk.Id;
                }
                // project
                string projectId;
                if (s.Project(waar.ProjectId) is { } p && p.KlantId == klantId) projectId = p.Id;
                else
                {
                    var pn = Kort(waar.NieuwProject, 100); var loc = Kort(waar.Locatie, 100); var integ = Kort(waar.Integrator, 100);
                    if (pn.Length == 0) throw new PpFout("Kies een project of typ de naam van een nieuw project.");
                    if (loc.Length == 0 || integ.Length == 0) throw new PpFout("Locatie en integrator van het nieuwe project zijn nodig: ze komen in de licentie.");
                    if (!VeiligeTekst(loc) || !VeiligeTekst(integ))
                        throw new PpFout("Locatie en integrator komen in de licentie en mogen geen regeleinden of tabs bevatten.");
                    var np = new PpProject(Nieuw(), klantId, pn, loc, integ, "", nu, Kort(door, 64));
                    m.Projecten.Add(np);
                    m.Log.Add(Log(door, "ProjectCreated", $"{pn} ({loc}, {integ})", klant: klantId));
                    projectId = np.Id;
                }
                var mn = Kort(waar.MachineNaam, 100);
                if (mn.Length == 0) throw new PpFout("Geef de machine een naam.");
                if (!VeiligeTekst(mn)) throw new PpFout("De machinenaam komt in de licentie en mag geen regeleinden of tabs bevatten.");
                machine = new PpMachine(Nieuw(), projectId, mn, "", nu, Kort(door, 64));
                m.Machines.Add(machine);
                m.Log.Add(Log(door, "MachineCreated", $"{a.Computernaam} {mn}", vingerafdruk: a.Vingerafdruk, klant: klantId));
            }
            // een nieuwe pc; de vorige van deze machine is daarmee vervangen
            if (s.ActievePc(machine.Id) is { } vorige)
            {
                m.Hardware.Add(vorige with { Status = "Replaced", Vervangen = nu });
                m.Log.Add(Log(door, "HardwareReplaced", $"{machine.Naam}: {vorige.Computernaam} ({vorige.Vingerafdruk}) vervangen door {a.Computernaam}", vingerafdruk: a.Vingerafdruk, klant: klantId));
            }
            pc = new PpHardware(Nieuw(), machine.Id, a.Vingerafdruk, a.Versie, a.SmbiosHash, a.GuidHash, a.SysDiskHash, a.FysDiskHash, a.MacHash, Kort(a.Bron, 100),
                                Kort(a.Computernaam, 100), a.Vm, Kort(a.VmHypervisor, 100), Kort(a.VmFabrikant, 100), Kort(a.VmModel, 100), "Active", nu, null)
            {
                TpmHash = a.TpmHash, OnboardMacHash = a.OnboardMacHash, OnboardMacAantal = a.OnboardMacAantal,
            };
            m.Hardware.Add(pc);
        }
        var aanvraag = new PpAanvraag(Nieuw(), pc.Id, a.VerzoekId, nu, Kort(door, 64), a.Json, Kort(a.AppVersie, 100), Kort(a.IniVersie, 100), Kort(a.OsVersie, 100), a.Opmerking, false);
        m.Aanvragen.Add(aanvraag);
        m.Log.Add(Log(door, "RequestImported", $"{machine.Naam} ({a.Computernaam}), applicatie {a.AppVersie}", vingerafdruk: a.Vingerafdruk, klant: klantId));
        return (machine.Id, pc.Id, aanvraag.Id);
    });

    // ------------------------------------------------------------------ uitgeven

    /// <summary>De grootste einddatum van een proeflicentie: vandaag + 365 dagen.</summary>
    public const int MaxProefDagen = 365;

    /// <summary>Wat een uitgifte tegenhoudt, of null. Zelfde regels als bij het ondertekenen zelf.</summary>
    public static string? UitgifteProbleem(PpStand s, string machineId, string type, DateTime? geldigTot, string sleutelId, DateTime vandaag,
                                           IReadOnlyCollection<string> onderdelen, int vereist)
    {
        var machine = s.Machine(machineId);
        if (machine is null) return "Deze machine bestaat niet meer.";
        var pc = s.ActievePc(machineId);
        if (pc is null) return "Van deze machine is nog geen pc bekend; neem eerst een aanvraag in.";
        var project = s.Project(machine.ProjectId);
        if (project is null) return "Deze machine hoort niet bij een project.";
        if (type is not ("Full" or "Trial")) return "Kies een volledige licentie of een proeflicentie.";
        if (type == "Full" && geldigTot is not null) return "Een volledige licentie heeft geen einddatum.";
        if (type == "Trial")
        {
            if (geldigTot is null) return "Een proeflicentie heeft een einddatum nodig.";
            if (geldigTot.Value.Date < vandaag.Date) return "De einddatum ligt in het verleden.";
            if (geldigTot.Value.Date > vandaag.Date.AddDays(MaxProefDagen)) return $"Een proeflicentie loopt hoogstens {MaxProefDagen} dagen.";
        }
        if (project.Integrator.Length == 0 || project.Locatie.Length == 0) return "Het project heeft nog geen integrator en locatie; vul die eerst in.";
        if (!VeiligeTekst(project.Integrator) || !VeiligeTekst(project.Locatie) || !VeiligeTekst(machine.Naam))
            return "Integrator, locatie en machinenaam komen in de licentie en mogen geen regeleinden of tabs bevatten. Pas ze eerst aan.";
        // de hardware waar de licentie aan hangt (IS-10, BR-9)
        var heeft = pc.Onderdelen.Select(o => o.Naam).ToList();
        if (heeft.Count == 0)
            return "Van deze pc is alleen een aanvraag in formaat 1 bekend, en een licentie in formaat 1 wordt niet meer uitgegeven. Werk MPR PathPlanning bij op die pc en neem de nieuwe aanvraag in.";
        if (onderdelen.Count == 0) return "Vink minstens één hardware-onderdeel aan.";
        if (onderdelen.Any(c => !heeft.Contains(c))) return "Een aangevinkt onderdeel staat niet in de aanvraag van deze pc.";
        if (vereist < 1) return "Minstens één onderdeel moet kloppen.";
        if (vereist > onderdelen.Count) return $"Er zijn {onderdelen.Count} onderdelen aangevinkt; er kunnen er niet {vereist} moeten kloppen.";
        var sleutel = s.Sleutels.FirstOrDefault(k => k.Id == sleutelId);
        if (sleutel is null) return "Er is geen ondertekensleutel gekozen.";
        if (!sleutel.Actief) return $"De sleutel {sleutelId} is ingetrokken.";
        return null;
    }

    /// <summary>Standaard moeten 2 onderdelen kloppen (of het ene dat er is).</summary>
    public static int StandaardVereist(int aantal) => Math.Min(2, aantal);

    /// <summary>Een waarschuwing bij een keuze die afwijkt van de standaard (houdt niets tegen), of null.</summary>
    public static string? UitgifteWaarschuwing(int aantal, int vereist)
    {
        if (aantal <= 0 || vereist < 1 || vereist > aantal) return null;
        if (aantal == 1) return "De licentie hangt aan één onderdeel: wordt dat vervangen of uitgezet, dan is een nieuwe licentie nodig.";
        if (vereist == 1) return "Zwakker dan de standaard: een andere pc die één van deze onderdelen deelt, wordt ook geaccepteerd.";
        if (vereist == aantal) return "Alle aangevinkte onderdelen moeten kloppen: wordt er één vervangen of uitgezet, dan is een nieuwe licentie nodig.";
        return null;
    }

    /// <summary>
    /// De licenties die door een nieuwe licentie op Superseded gaan: de actieve van hetzelfde type op deze pc (IS-9) en
    /// elke actieve licentie op de vervangen pc's van deze machine, welk type ook (IS-11).
    /// </summary>
    public static List<PpLicentie> WordtVervangen(PpStand s, string machineId, string type)
    {
        if (s.ActievePc(machineId) is not { } pc) return new();
        var oud = s.Hardware.Where(h => h.MachineRef == machineId && !h.Actief).Select(h => h.Id).ToHashSet();
        return s.Licenties.Where(l => l.Actief && ((l.HardwareId == pc.Id && l.Type == type) || oud.Contains(l.HardwareId))).ToList();
    }

    /// <summary>
    /// Een licentie uitgeven: payload maken, ondertekenen, met de publieke sleutel controleren, bewaren (met het bestand),
    /// de vorige actieve licentie van hetzelfde type op deze pc op Superseded zetten en loggen: alles in een transactie.
    /// </summary>
    public Task<PpLicentie> GeefUitAsync(string machineId, string type, DateTime? geldigTot, IReadOnlyCollection<string> onderdelen, int vereist,
                                         string sleutelId, string wachtwoord, string door) => Wijzig((s, m) =>
    {
        var vandaag = DateTime.Today;
        if (!_formaat2) throw new PpFout(ScriptNodig);
        if (UitgifteProbleem(s, machineId, type, geldigTot, sleutelId, vandaag, onderdelen, vereist) is { } probleem) throw new PpFout(probleem);
        var machine = s.Machine(machineId)!;
        var project = s.Project(machine.ProjectId)!;
        var pc = s.ActievePc(machineId)!;
        var sleutel = s.Sleutels.First(k => k.Id == sleutelId);
        var licentieId = Nieuw();
        var gebonden = pc.Onderdelen.Where(o => onderdelen.Contains(o.Naam)).ToList();
        var hardware = $"{vereist} van {gebonden.Count} ({OnderdelenTekst(gebonden.Select(o => o.Naam))})";
        var payload = MaakPayload(licentieId, type, pc.Vingerafdruk, gebonden, vereist, project.Integrator, machine.Naam, project.Locatie, vandaag,
                                  type == "Trial" ? geldigTot : null, false, sleutelId);
        var handtekening = Onderteken(payload, sleutelId, wachtwoord);
        if (!Controleer(payload, handtekening, sleutel.PubliekeSleutel))
            throw new PpFout($"De handtekening klopt niet met de publieke sleutel van {sleutelId}: het sleutelbestand op de server hoort niet bij deze sleutel. Er is niets uitgegeven.");
        var bestand = MaakBestand(payload, handtekening);
        if (LeesBestand(bestand).Payload != payload) throw new PpFout("Het licentiebestand komt niet overeen met de ondertekende tekst. Er is niets uitgegeven.");
        var aanvraag = s.Aanvragen.Where(a => a.HardwareId == pc.Id).OrderByDescending(a => a.Ontvangen).FirstOrDefault();
        foreach (var oud in WordtVervangen(s, machineId, type))
        {
            var oudePc = s.Pc(oud.HardwareId);
            m.Licenties.Add(oud with { Status = "Superseded" });
            m.Log.Add(Log(door, "LicenseSuperseded", $"{machine.Naam}: {(oudePc is { Actief: false } ? "licentie van de vervangen pc, " : "")}vervangen door {licentieId}",
                          oud.LicentieId, oudePc?.Vingerafdruk ?? pc.Vingerafdruk, project.KlantId));
        }
        var lic = new PpLicentie(Nieuw(), licentieId, pc.Id, aanvraag?.Id, type, vandaag, type == "Trial" ? geldigTot!.Value.Date : null, false, sleutelId, payload,
                                 Sha256Hex(payload), handtekening, bestand, "Active", Kort(door, 64), "", "", "")
        {
            Onderdelen = string.Join(",", gebonden.Select(o => o.Naam)), Vereist = vereist,
        };
        m.Licenties.Add(lic);
        m.Log.Add(Log(door, "LicenseIssued", $"{(type == "Full" ? "Full" : $"Trial tot {geldigTot:yyyy-MM-dd}")} voor {machine.Naam} ({project.Naam}), hardware {hardware}, sleutel {sleutelId}", licentieId, pc.Vingerafdruk, project.KlantId));
        return lic;
    });

    /// <summary>De status gaat alleen vooruit: Active → Superseded → Revoked. Revoked is definitief.</summary>
    public Task<bool> ZetStatusAsync(string id, string status, string door) => Wijzig((s, m) =>
    {
        var l = s.Licenties.FirstOrDefault(x => x.Id == id) ?? throw new PpFout("Deze licentie bestaat niet meer.");
        static int Rang(string st) => st switch { "Active" => 0, "Superseded" => 1, "Revoked" => 2, _ => -1 };
        if (Rang(status) <= Rang(l.Status)) throw new PpFout("De status van een licentie gaat alleen vooruit: Active, Superseded, Revoked.");
        var pc = s.Pc(l.HardwareId);
        m.Licenties.Add(l with { Status = status });
        m.Log.Add(Log(door, status == "Revoked" ? "LicenseRevoked" : "LicenseSuperseded", s.Machine(pc?.MachineRef)?.Naam ?? "", l.LicentieId, pc?.Vingerafdruk,
                      s.Project(s.Machine(pc?.MachineRef)?.ProjectId)?.KlantId));
        return true;
    });

    /// <summary>Het licentiebestand is (opnieuw) opgehaald: dat komt in het logboek.</summary>
    public Task<bool> LogOpgehaaldAsync(string id, string door) => Wijzig((s, m) =>
    {
        var l = s.Licenties.FirstOrDefault(x => x.Id == id) ?? throw new PpFout("Deze licentie bestaat niet meer.");
        var pc = s.Pc(l.HardwareId);
        m.Log.Add(Log(door, "LicenseResent", $"{s.Machine(pc?.MachineRef)?.Naam}: PathPlanning.lic opgehaald", l.LicentieId, pc?.Vingerafdruk,
                      s.Project(s.Machine(pc?.MachineRef)?.ProjectId)?.KlantId));
        return true;
    });

    // ------------------------------------------------------------------ sleutels

    /// <summary>
    /// Een nieuwe ondertekensleutel (ECDSA P-256). De privésleutel gaat versleuteld (AES-256, het wachtwoord) naar
    /// keys\&lt;naam&gt;.key op de server, de publieke naar keys\&lt;naam&gt;.pub en naar de database. De publieke sleutel
    /// moet daarna nog in de applicatie komen (Licensing.PublicKeys), anders herkent die de licenties niet.
    /// </summary>
    public Task<PpSleutel> MaakSleutelAsync(string naam, string wachtwoord, string door) => Wijzig((s, m) =>
    {
        naam = (naam ?? "").Trim();
        if (!SleutelIdVorm.IsMatch(naam)) throw new PpFout("De naam van een sleutel is 3 tot 64 tekens: letters, cijfers, punt, streepje.");
        if (s.Sleutels.Any(k => string.Equals(k.Id, naam, StringComparison.OrdinalIgnoreCase))) throw new PpFout($"Er is al een sleutel {naam}; een naam wordt nooit opnieuw gebruikt.");
        if ((wachtwoord ?? "").Length < 12) throw new PpFout("Het wachtwoord van een sleutel heeft minstens 12 tekens.");
        if (!MapBereikbaar) throw new PpFout("De map van de licentiebeheerder is niet bereikbaar vanaf de server (Licenties:PadplanningMap).");
        Directory.CreateDirectory(Sleutelmap);
        var pad = Path.Combine(Sleutelmap, naam + ".key");
        if (File.Exists(pad) || File.Exists(Path.ChangeExtension(pad, ".pub"))) throw new PpFout($"In de map keys staat al een bestand {naam}.key of {naam}.pub.");
        using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var pem = ec.ExportEncryptedPkcs8PrivateKeyPem(wachtwoord.AsSpan(), new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 200_000));
        var publiek = Convert.ToBase64String(ec.ExportSubjectPublicKeyInfo());
        File.WriteAllText(pad, pem + "\r\n", new UTF8Encoding(false));
        File.WriteAllText(Path.ChangeExtension(pad, ".pub"), publiek + "\r\n", new UTF8Encoding(false));
        var sleutel = new PpSleutel(naam, publiek, Nu(), Kort(door, 64), "Active");
        m.Sleutels.Add(sleutel);
        m.Log.Add(Log(door, "KeyGenerated", $"KeyId {naam}, privésleutel in de map keys op de server"));
        return sleutel;
    });

    public Task<bool> TrekSleutelInAsync(string id, string door) => Wijzig((s, m) =>
    {
        var k = s.Sleutels.FirstOrDefault(x => x.Id == id) ?? throw new PpFout("Deze sleutel bestaat niet meer.");
        if (!k.Actief) throw new PpFout("Deze sleutel is al ingetrokken.");
        m.Sleutels.Add(k with { Status = "Retired" });
        m.Log.Add(Log(door, "KeyRetired", $"KeyId {id}"));
        return true;
    });

    // ------------------------------------------------------------------ controle

    /// <summary>
    /// Alle licenties narekenen: het bestand geeft de bewaarde tekst, de SHA-256 klopt, de handtekening klopt met de
    /// publieke sleutel en de Machine ID in de licentie is die van de pc. Geeft per fout een regel; leeg = alles klopt.
    /// </summary>
    public static List<string> ControleerAlles(PpStand s)
    {
        var fouten = new List<string>();
        foreach (var l in s.Licenties)
        {
            var naam = $"Licentie {l.LicentieId} ({l.Uitgegeven:yyyy-MM-dd})";
            if (ControleerLicentie(l, s.Sleutels.FirstOrDefault(k => k.Id == l.SleutelId), s.Pc(l.HardwareId)) is { } fout) fouten.Add($"{naam}: {fout}");
        }
        return fouten;
    }

    private static string? ControleerLicentie(PpLicentie l, PpSleutel? sleutel, PpHardware? pc)
    {
        if (sleutel is null) return $"de sleutel {l.SleutelId} is onbekend";
        if (pc is null) return "de pc van deze licentie ontbreekt";
        (string Payload, string Handtekening, JsonElement Velden) b;
        try { b = LeesBestand(l.Bestand); }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException) { return "het bestand PathPlanning.lic is niet te lezen"; }
        if (b.Payload != l.Payload) return "de tekst in het bestand is een andere dan de bewaarde ondertekende tekst";
        if (b.Handtekening != l.Handtekening) return "de handtekening in het bestand is een andere dan de bewaarde";
        if (!string.Equals(Sha256Hex(l.Payload), l.Sha256, StringComparison.OrdinalIgnoreCase)) return "de SHA-256 van de ondertekende tekst klopt niet";
        if (!Controleer(l.Payload, l.Handtekening, sleutel.PubliekeSleutel)) return $"de handtekening klopt niet met de publieke sleutel {sleutel.Id}";
        if (!string.Equals(T(b.Velden, "MachineId"), pc.Vingerafdruk, StringComparison.OrdinalIgnoreCase)) return "de Machine ID in de licentie is niet die van de pc";
        if (T(b.Velden, "LicenseId") != l.LicentieId || T(b.Velden, "KeyId") != l.SleutelId) return "LicenseId of KeyId in de licentie wijkt af van de administratie";
        return null;
    }

    // ============================================================================================ overzetten (eenmalig)

    private static DateTime? Tijd(string s)
        => DateTime.TryParseExact((s ?? "").Trim(), new[] { "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    private static string? Leeg(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    /// <summary>
    /// De gegevens van het bureaubladprogramma lezen uit <see cref="Map"/> (database.json, eventlog.txt en de map
    /// Licenses) en controleren, zonder iets te schrijven. De sleutelbestanden (.key) worden niet geopend.
    /// Gooit een <see cref="PpFout"/> bij de eerste fout: er wordt alleen overgezet als alles klopt.
    /// </summary>
    public PpStand LeesBron()
    {
        if (_map.Length == 0) throw new PpFout("De map van de licentiebeheerder is niet ingesteld (Licenties:PadplanningMap in appsettings.json).");
        var pad = Path.Combine(_map, "database.json");
        if (!File.Exists(pad)) throw new PpFout($"In de map staat geen database.json ({_map}).");
        using var doc = JsonDocument.Parse(File.ReadAllText(pad, Encoding.UTF8).TrimStart('﻿'));
        var r = doc.RootElement;
        if (T(r, "Version") != "2") throw new PpFout($"database.json heeft versie {T(r, "Version")}; verwacht 2. Open het bestand eerst een keer met het bureaubladprogramma 1.2.0.");
        IEnumerable<JsonElement> Lijst(string naam) => r.TryGetProperty(naam, out var l) && l.ValueKind == JsonValueKind.Array ? l.EnumerateArray() : Enumerable.Empty<JsonElement>();
        static bool Waar(JsonElement e, string naam) => T(e, naam) == "true";

        var s = new PpStand();
        foreach (var e in Lijst("Customers")) s.Klanten.Add(new(T(e, "Id"), T(e, "Name"), T(e, "Contact"), T(e, "Notes"), Tijd(T(e, "CreatedAt")), T(e, "CreatedBy")));
        foreach (var e in Lijst("Projects"))
            s.Projecten.Add(new(T(e, "Id"), T(e, "CustomerId"), T(e, "Name"), T(e, "Location"), T(e, "Integrator"), T(e, "Notes"), Tijd(T(e, "CreatedAt")), T(e, "CreatedBy")));
        foreach (var e in Lijst("Machines")) s.Machines.Add(new(T(e, "Id"), T(e, "ProjectId"), T(e, "MachineName"), T(e, "Notes"), Tijd(T(e, "CreatedAt")), T(e, "CreatedBy")));
        foreach (var e in Lijst("Hardware"))
        {
            int.TryParse(T(e, "MachineIdVersion"), out var versie);
            s.Hardware.Add(new(T(e, "Id"), T(e, "MachineRef"), T(e, "MachineId"), versie, T(e, "SmbiosUuidHash"), T(e, "MachineGuidHash"), T(e, "SystemDiskSerialHash"),
                               T(e, "PhysicalDiskSerialHash"), T(e, "MacAddressHash"), T(e, "FingerprintSource"), T(e, "ComputerName"), Waar(e, "VmDetected"),
                               T(e, "VmHypervisor"), T(e, "VmManufacturer"), T(e, "VmModel"), T(e, "Status"), Tijd(T(e, "FirstSeenAt")), Tijd(T(e, "ReplacedAt"))));
        }
        foreach (var e in Lijst("Requests"))
            s.Aanvragen.Add(new(T(e, "Id"), T(e, "HardwareId"), Leeg(T(e, "RequestId")), Tijd(T(e, "ReceivedAt")), T(e, "ReceivedBy"), T(e, "RawJson"),
                                T(e, "ApplicationVersion"), T(e, "IniVersion"), T(e, "OsVersion"), T(e, "Remarks"), Waar(e, "Manual")));
        foreach (var e in Lijst("Keys")) s.Sleutels.Add(new(T(e, "KeyId"), T(e, "PublicKeySpki").Trim(), Tijd(T(e, "CreatedAt")), T(e, "CreatedBy"), T(e, "Status")));
        foreach (var e in Lijst("Licenses"))
        {
            var map = T(e, "ArchiveFolder");
            var uitgegeven = Tijd(T(e, "IssuedAt")) ?? throw new PpFout($"Licentie {T(e, "LicenseId")}: geen geldige datum van uitgifte.");
            var bestandPad = Path.GetFullPath(Path.Combine(_map, map, "PathPlanning.lic"));
            if (!bestandPad.StartsWith(Path.GetFullPath(_map), StringComparison.OrdinalIgnoreCase)) throw new PpFout($"Licentie {T(e, "LicenseId")}: de archiefmap ligt buiten de gegevensmap.");
            if (!File.Exists(bestandPad)) throw new PpFout($"Licentie {T(e, "LicenseId")}: het bestand PathPlanning.lic ontbreekt in {map}.");
            s.Licenties.Add(new(T(e, "Id"), T(e, "LicenseId"), T(e, "HardwareId"), Leeg(T(e, "RequestRecordId")), T(e, "Type"), uitgegeven, Tijd(T(e, "ValidUntil")),
                                Waar(e, "AllowVirtualMachine"), T(e, "KeyId"), T(e, "CanonicalPayload"), T(e, "PayloadSha256"), T(e, "Signature"), File.ReadAllBytes(bestandPad),
                                T(e, "Status"), T(e, "IssuedBy"), T(e, "OverrideReason"), T(e, "Notes"), map));
        }

        // verwijzingen en de controles per licentie
        foreach (var p in s.Projecten) if (s.Klant(p.KlantId) is null) throw new PpFout($"Project {p.Naam}: de klant ontbreekt.");
        foreach (var x in s.Machines) if (s.Project(x.ProjectId) is null) throw new PpFout($"Machine {x.Naam}: het project ontbreekt.");
        foreach (var h in s.Hardware) if (s.Machine(h.MachineRef) is null) throw new PpFout($"Pc {h.Computernaam}: de machine ontbreekt.");
        foreach (var a in s.Aanvragen) if (s.Pc(a.HardwareId) is null) throw new PpFout($"Aanvraag {a.Id}: de pc ontbreekt.");
        if (s.Hardware.GroupBy(h => h.Vingerafdruk.ToLowerInvariant()).Any(g => g.Count() > 1)) throw new PpFout("Dezelfde Machine ID staat bij meer dan een pc.");
        if (ControleerAlles(s) is { Count: > 0 } fouten) throw new PpFout("De licenties kloppen niet allemaal, er is niets overgezet. " + string.Join(" · ", fouten.Take(5)));

        // het logboek: zeven kolommen met tabs
        var logPad = Path.Combine(_map, "eventlog.txt");
        if (File.Exists(logPad))
        {
            long nr = 1;
            foreach (var regel in File.ReadLines(logPad, Encoding.UTF8))
            {
                var t = regel.TrimEnd('\r', '\n');
                if (t.Trim().Length == 0) continue;
                var k = t.TrimStart('﻿').Split('\t');
                if (k.Length < 3 || Tijd(k[0]) is not { } op) throw new PpFout($"eventlog.txt regel {nr}: niet te lezen.");
                string Kol(int i) => i < k.Length ? k[i].Trim() : "";
                s.Logboek.Add(new(nr++, op, Kol(1), Kol(2), Leeg(Kol(3)), Leeg(Kol(4)), Leeg(Kol(5)), string.Join("\t", k.Skip(6))));
            }
        }
        return s;
    }

    /// <summary>
    /// De gegevens van het bureaubladprogramma een keer overnemen. Alleen in een lege administratie, en alleen als alle
    /// controles van <see cref="LeesBron"/> slagen. Geeft de aantallen terug.
    /// </summary>
    public async Task<string> ZetOverAsync(string door)
    {
        var bron = LeesBron();
        return await Wijzig((s, m) =>
        {
            if (s.Klanten.Count + s.Machines.Count + s.Licenties.Count + s.Sleutels.Count + s.Logboek.Count > 0)
                throw new PpFout("Er staan al gegevens in de licentiebeheerder; overzetten kan alleen in een lege administratie.");
            m.Klanten.AddRange(bron.Klanten); m.Projecten.AddRange(bron.Projecten); m.Machines.AddRange(bron.Machines); m.Hardware.AddRange(bron.Hardware);
            m.Aanvragen.AddRange(bron.Aanvragen); m.Sleutels.AddRange(bron.Sleutels); m.Licenties.AddRange(bron.Licenties); m.Log.AddRange(bron.Logboek);
            var telling = $"{bron.Klanten.Count} klanten, {bron.Projecten.Count} projecten, {bron.Machines.Count} machines, {bron.Hardware.Count} pc's, " +
                          $"{bron.Aanvragen.Count} aanvragen, {bron.Licenties.Count} licenties, {bron.Sleutels.Count} sleutels, {bron.Logboek.Count} logregels";
            m.Log.Add(Log(door, "DatabaseMigrated", "Overgezet uit het bureaubladprogramma: " + telling));
            return telling;
        });
    }
}
