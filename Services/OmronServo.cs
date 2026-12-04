using System.Globalization;
using System.Text.RegularExpressions;

namespace EverythingApp.Services;

/// <summary>
/// De Omron 1S-servoselector (Tools ▸ Configurator ▸ Omron Servo Configurator, wens Peter 4-12-2026). Overgenomen uit
/// de proefopzet "1S Servoselector" (brave-maple-brook-dove.grok.me): dezelfde tabel en dezelfde regels, hier zonder
/// React. Uit voeding, toerental, vermogen, rem, as, oliedichting, veiligheid, netfilter en kabellengte volgen de
/// typenummers van motor (R88M-1…), drive (R88D-1SN…-ECT), netfilter en kabels (R88A-CA1…/CR1…).
/// Bron van de gegevens: de Omron 1S-lineup (catalogus I821) en de EMC-voorbeelden in de 1S-manual; geen officieel
/// Omron-programma. Alles hier is rekenwerk, zonder database.
/// </summary>
public static class OmronServo
{
    public record Voeding(string Id, int Spanning, string Fase, string Titel, string Detail, string Hint);

    /// <summary>Een motor uit de reeks met de drive die er volgens de 1S-tabel bij hoort.</summary>
    public record Motor(string Basis, int Spanning, int VermogenW, int Toerental, int MaxToerental, double KoppelNm,
        double? OlieKoppelNm, int? OlieVermogenW, string Traagheid, string Drive, string DriveFasen, int DriveW);

    public record Regel(string Sleutel, string Label, string? Model, string Detail);
    public record Filter(string? Model, string Detail, string? Waarschuwing = null);

    public record Keuze(string VoedingId, Motor Motor, bool Rem, bool Spie, bool Olie, bool Ss1, int? KabelM, bool Flex, bool Netfilter);

    public record Uitkomst(string MotorModel, string DriveModel, List<Regel> Regels, List<string> Opmerkingen, bool Geblokkeerd,
        bool KabelKlaar, List<string> UitlegMotor, List<string> UitlegDrive);

    private static readonly CultureInfo Nl = CultureInfo.GetCultureInfo("nl-NL");

    public static readonly Voeding[] Voedingen =
    {
        new("1x230", 200, "1", "1-fase 230 V", "200 V-klasse", "Alleen drives die Omron voor 1-fase vrijgeeft. 1 kW en alles boven 1,5 kW vallen af."),
        new("3x230", 200, "3", "3-fase 230 V", "200 V-klasse", "Volledige 200 V-lijn, van 50 W tot 15 kW."),
        new("3x400", 400, "3", "3-fase 400 V", "400 V-klasse", "Gebruikelijke voeding in NL. Kleinste 3000 r/min-motor is 750 W."),
        new("1x100", 100, "1", "1-fase 100–120 V", "100 V-klasse", "Export (Japan / VS). Alleen 3000 r/min, 50 tot 400 W."),
    };

    public static readonly int[] Toerentallen = { 3000, 2000, 1500, 1000 };
    private static readonly int[] LengtesLang = { 3, 5, 10, 15, 20, 30, 40, 50 };
    private static readonly int[] LengtesKort = { 3, 5, 10, 15, 20 };

    private static readonly Dictionary<int, string> VermogenCode = new()
    {
        [50] = "050", [100] = "100", [200] = "200", [400] = "400", [600] = "600", [750] = "750", [900] = "900", [1000] = "1K0",
        [1500] = "1K5", [2000] = "2K0", [3000] = "3K0", [4000] = "4K0", [4700] = "4K7", [5000] = "5K0", [5500] = "5K5",
        [7500] = "7K5", [11000] = "11K0", [15000] = "15K0",
    };

    // spanning, vermogen W, toerental, max toerental, koppel Nm, traagheid, drivecode, fasen van de drive, drive W,
    // en bij de kleine frames: koppel en vermogen met oliedichting
    private static readonly (int V, int W, int N, int Max, double Nm, string J, string Drive, string Fasen, int DriveW, double? OlieNm, int? OlieW)[] Tabel =
    {
        (100, 50, 3000, 6000, .159, "M", "01L", "1", 100, .143, 45), (100, 100, 3000, 6000, .318, "M", "01L", "1", 100, .302, 95),
        (100, 200, 3000, 6000, .637, "M", "02L", "1", 200, .605, 190), (100, 400, 3000, 6000, 1.27, "M", "04L", "1", 400, 1.02, 320),
        (200, 50, 3000, 6000, .159, "M", "01H", "1/3", 100, .143, 45), (200, 100, 3000, 6000, .318, "M", "01H", "1/3", 100, .302, 95),
        (200, 200, 3000, 6000, .637, "M", "02H", "1/3", 200, .605, 190), (200, 400, 3000, 6000, 1.27, "M", "04H", "1/3", 400, 1.02, 320),
        (200, 750, 3000, 6000, 2.39, "M", "08H", "1/3", 750, 2.15, 675),
        (200, 1000, 3000, 5000, 3.18, "L", "10H", "3", 1000, null, null), (200, 1500, 3000, 5000, 4.77, "L", "15H", "1/3", 1500, null, null),
        (200, 2000, 3000, 5000, 6.37, "L", "20H", "3", 2000, null, null), (200, 3000, 3000, 5000, 9.55, "L", "30H", "3", 3000, null, null),
        (200, 4000, 3000, 5000, 12.7, "L", "55H", "3", 5500, null, null), (200, 4700, 3000, 5000, 15, "L", "55H", "3", 5500, null, null),
        (400, 750, 3000, 5000, 2.39, "L", "10F", "3", 1000, null, null), (400, 1000, 3000, 5000, 3.18, "L", "10F", "3", 1000, null, null),
        (400, 1500, 3000, 5000, 4.77, "L", "15F", "3", 1500, null, null), (400, 2000, 3000, 5000, 6.37, "L", "20F", "3", 2000, null, null),
        (400, 3000, 3000, 5000, 9.55, "L", "30F", "3", 3000, null, null), (400, 4000, 3000, 5000, 12.7, "L", "55F", "3", 5500, null, null),
        (400, 5000, 3000, 5000, 15.9, "L", "55F", "3", 5500, null, null),
        (200, 1000, 2000, 3000, 4.77, "M", "10H", "3", 1000, null, null), (200, 1500, 2000, 3000, 7.16, "M", "15H", "1/3", 1500, null, null),
        (200, 2000, 2000, 3000, 9.55, "M", "20H", "3", 2000, null, null), (200, 3000, 2000, 3000, 14.3, "M", "30H", "3", 3000, null, null),
        (400, 400, 2000, 3000, 1.91, "M", "06F", "3", 600, null, null), (400, 600, 2000, 3000, 2.86, "M", "06F", "3", 600, null, null),
        (400, 1000, 2000, 3000, 4.77, "M", "10F", "3", 1000, null, null), (400, 1500, 2000, 3000, 7.16, "M", "15F", "3", 1500, null, null),
        (400, 2000, 2000, 3000, 9.55, "M", "20F", "3", 2000, null, null), (400, 3000, 2000, 3000, 14.3, "M", "30F", "3", 3000, null, null),
        (200, 4000, 1500, 3000, 25.5, "M", "55H", "3", 5500, null, null), (200, 5000, 1500, 3000, 31.8, "M", "55H", "3", 5500, null, null),
        (200, 7500, 1500, 3000, 47.8, "M", "75H", "3", 7500, null, null), (200, 11000, 1500, 2000, 70, "M", "150H", "3", 15000, null, null),
        (200, 15000, 1500, 2000, 95.5, "M", "150H", "3", 15000, null, null),
        (400, 4000, 1500, 3000, 25.5, "M", "55F", "3", 5500, null, null), (400, 5500, 1500, 3000, 35, "M", "55F", "3", 5500, null, null),
        (400, 7500, 1500, 3000, 47.8, "M", "75F", "3", 7500, null, null), (400, 11000, 1500, 2000, 70, "M", "150F", "3", 15000, null, null),
        (400, 15000, 1500, 2000, 95.5, "M", "150F", "3", 15000, null, null),
        (200, 900, 1000, 2000, 8.59, "M", "10H", "3", 1000, null, null), (200, 2000, 1000, 2000, 19.1, "M", "20H", "3", 2000, null, null),
        (200, 3000, 1000, 2000, 28.7, "M", "30H", "3", 3000, null, null),
        (400, 900, 1000, 2000, 8.59, "M", "10F", "3", 1000, null, null), (400, 2000, 1000, 2000, 19.1, "M", "20F", "3", 2000, null, null),
        (400, 3000, 1000, 2000, 28.7, "M", "30F", "3", 3000, null, null),
    };

    public static readonly IReadOnlyList<Motor> Motoren = Tabel.Select(t => new Motor(
        $"R88M-1{t.J}{VermogenCode[t.W]}{t.N / 100}{(t.V == 100 ? "S" : t.V == 200 ? "T" : "C")}",
        t.V, t.W, t.N, t.Max, t.Nm, t.OlieNm, t.OlieW, t.J, $"R88D-1SN{t.Drive}-ECT", t.Fasen, t.DriveW)).ToList();

    private static readonly Dictionary<string, Filter> Filter1Fase = new()
    {
        ["01L"] = new("R88A-FI1S103", "Footprint · 1-fase · 3 A"), ["01H"] = new("R88A-FI1S103", "Footprint · 1-fase · 3 A"),
        ["02H"] = new("R88A-FI1S103", "Footprint · 1-fase · 3 A"), ["02L"] = new("R88A-FI1S105", "Footprint · 1-fase · 5 A"),
        ["04H"] = new("R88A-FI1S105", "Footprint · 1-fase · 5 A"), ["04L"] = new("R88A-FI1S109", "Footprint · 1-fase · 9 A"),
        ["08H"] = new("R88A-FI1S109", "Footprint · 1-fase · 9 A"), ["15H"] = new("R88A-FI1S116", "Footprint · 1-fase · 16 A"),
    };

    private const string Lek = "R88A-FI1S202 lekt ongeveer 35 mA. Dat is te veel voor een 30 mA-aardlekautomaat.";
    private const string Soshin400 = "Soshin · 3-fase 400 V · 40 A. EMC-voorbeeld van de 5,5 en 7,5 kW 400 V-drives. De manual noemt de spanning, niet elk drivecode apart.";

    private static readonly Dictionary<string, Filter> Filter3Fase = new()
    {
        ["01H"] = new("R88A-FI1S202", "Footprint · 3-fase 200 V · 2 A", Lek), ["02H"] = new("R88A-FI1S202", "Footprint · 3-fase 200 V · 2 A", Lek),
        ["04H"] = new("R88A-FI1S203", "Footprint · 3-fase 200 V · bij de 400 W-drive"),
        ["08H"] = new("R88A-FI1S208", "Footprint · 3-fase 200 V · 750 W en 1 kW"), ["10H"] = new("R88A-FI1S208", "Footprint · 3-fase 200 V · 750 W en 1 kW"),
        ["15H"] = new("R88A-FI1S216", "Footprint · 3-fase 200 V · 1,5 tot 3 kW"), ["20H"] = new("R88A-FI1S216", "Footprint · 3-fase 200 V · 1,5 tot 3 kW"),
        ["30H"] = new("R88A-FI1S216", "Footprint · 3-fase 200 V · 1,5 tot 3 kW"),
        ["55H"] = new("HF3040C-SZA-33EDD", "Soshin · 3-fase 200 V · 5,5 kW. Geen Omron-footprint op dit frame."),
        ["75H"] = new("HF3080C-SZC-33EDE", "Soshin · 3-fase 200 V · 7,5 kW. Geen Omron-footprint op dit frame."),
        ["150H"] = new("HF3100C-SZC-33EDE", "Soshin · 3-fase 200 V. EMC-voorbeeld van R88D-1SN150H-ECT."),
        ["06F"] = new("R88A-FI1S309", "Footprint · 3-fase 400 V · 600 W tot 3 kW"), ["10F"] = new("R88A-FI1S309", "Footprint · 3-fase 400 V · 600 W tot 3 kW"),
        ["15F"] = new("R88A-FI1S309", "Footprint · 3-fase 400 V · 600 W tot 3 kW"), ["20F"] = new("R88A-FI1S309", "Footprint · 3-fase 400 V · 600 W tot 3 kW"),
        ["30F"] = new("R88A-FI1S309", "Footprint · 3-fase 400 V · 600 W tot 3 kW"),
        ["55F"] = new("HF3040C-SZA-47DDD", Soshin400), ["75F"] = new("HF3040C-SZA-47DDD", Soshin400),
        ["150F"] = new("HF3080C-SZC-47EDE", "Soshin · 3-fase 400 V. EMC-voorbeeld van R88D-1SN150F-ECT."),
    };

    public static Voeding VoedingVan(string id) => Voedingen.First(v => v.Id == id);

    /// <summary>Mag deze drive op deze voeding (1- of 3-fase)?</summary>
    public static bool FasePast(string driveFasen, string fase) => driveFasen == "1/3" || driveFasen == fase;

    public static List<Motor> MotorenVoor(int spanning, int toerental) =>
        Motoren.Where(m => m.Spanning == spanning && m.Toerental == toerental).OrderBy(m => m.VermogenW).ToList();

    public static string Vermogen(int watt) => watt < 1000 ? $"{watt} W" : (watt / 1000.0).ToString("0.#", Nl) + " kW";
    public static string Koppel(double nm) => nm.ToString("0.##", Nl) + " Nm";
    public static string Toeren(int n) => n.ToString("N0", Nl) + " r/min";
    public static string TraagheidTekst(string j) => j == "L" ? "lage massatraagheid" : "middentraagheid";

    /// <summary>Mechanisch vermogen in kW bij dit koppel en toerental.</summary>
    public static double KwBij(double nm, double toeren) => nm * toeren * Math.PI / 30 / 1000;

    public static Filter FilterVoor(string drive, string fase)
    {
        var code = Regex.Match(drive, @"1SN(\d+[HLF])").Groups[1].Value;
        if (fase == "1")
            return Filter1Fase.GetValueOrDefault(code) ?? new Filter(null, "Geen 1-fase-filter bij deze drive. Die is alleen voor 3-fase vrijgegeven.");
        return Filter3Fase.GetValueOrDefault(code) ?? new Filter(null, "Geen R88A-footprint voor dit frame. De 1S-manual verwijst hier naar een Soshin-filter, maar koppelt het typenummer niet hard genoeg om het automatisch te bestellen.");
    }

    private enum KabelSoort { Geen, Los, Samen, AndereFamilie }

    /// <summary>De kabelfamilie van het motorframe: rem los of in de voedingskabel, en welke lengtes er zijn.</summary>
    private static (KabelSoort Soort, string Familie, string RemFamilie, int[] Lengtes) Kabel(Motor m)
    {
        int v = m.Spanning, n = m.Toerental, w = m.VermogenW;
        if (w == 50 && v != 400) return (KabelSoort.Geen, "", "", LengtesLang);
        if (v != 400 && n == 3000 && w is >= 100 and <= 750) return (KabelSoort.Los, "CA1A", "CA1A", LengtesLang);
        if ((v == 200 && n == 3000 && w == 1000) || (v == 200 && n == 2000 && w == 1000) || (v == 200 && n == 1000 && w == 900))
            return (KabelSoort.Samen, "CA1B", "", LengtesLang);
        if (v == 200 && w == 1500 && n is 3000 or 2000) return (KabelSoort.Samen, "CA1C", "", LengtesLang);
        if (v == 400 && ((n == 3000 && w <= 2000) || (n == 2000 && w <= 2000) || (n == 1000 && w == 900)))
            return (KabelSoort.AndereFamilie, "CA1C", "CA1D", LengtesLang);
        if ((v == 200 && w is 2000 or 3000) || (v == 400 && w == 3000 && n != 1500) || (v == 400 && n == 1000 && w is 2000 or 3000))
            return (KabelSoort.Samen, "CA1E", "", LengtesLang);
        if ((v == 200 && n == 3000 && w is 4000 or 4700) || (v == 200 && n == 1500 && w is 4000 or 5000)
            || (v == 400 && n == 3000 && w is 4000 or 5000) || (v == 400 && n == 1500 && w is 4000 or 5500 or 7500))
            return (KabelSoort.Samen, "CA1H", "", LengtesKort);
        if (v == 400 && n == 1500 && w is 11000 or 15000) return (KabelSoort.Samen, "CA1J", "", LengtesKort);
        if (v == 200 && n == 1500 && w >= 7500) return (KabelSoort.Samen, "CA1K", "", LengtesKort);
        return (KabelSoort.Geen, "", "", LengtesLang);
    }

    public static int[] Kabellengtes(Motor m) => Kabel(m).Lengtes;

    private static string Encoderkabel(Motor m, int meter, bool flex)
    {
        var f = flex ? "F" : "";
        var l = meter.ToString("000");
        if (m.Spanning != 400 && m.Toerental == 3000 && m.VermogenW <= 750) return $"R88A-CR1A{l}C{f}";
        if ((m.Toerental == 3000 && m.VermogenW >= 4000) || m.Toerental == 1500) return $"R88A-CR1B{l}V{f}";
        return $"R88A-CR1B{l}N{f}";
    }

    /// <summary>Het motornummer met de tekens voor rem (B), oliedichting (O) en spie (S2).</summary>
    public static string MotorModel(string basis, bool rem, bool olie, bool spie)
    {
        var s = (rem ? "B" : "") + (olie ? "O" : "") + (spie ? "S2" : "");
        return s.Length > 0 ? $"{basis}-{s}" : basis;
    }

    /// <summary>Alle typenummers en opmerkingen voor één as.</summary>
    public static Uitkomst Bepaal(Keuze k)
    {
        var m = k.Motor;
        var voeding = VoedingVan(k.VoedingId);
        var past = FasePast(m.DriveFasen, voeding.Fase);
        var motorModel = MotorModel(m.Basis, k.Rem, k.Olie, k.Spie);
        var drive = k.Ss1 ? m.Drive + "-51" : m.Drive;
        var kabel = Kabel(m);
        var op = new List<string>();

        if (!past) op.Add($"{m.Drive} is niet vrijgegeven voor deze voeding. Die drive is {(m.DriveFasen == "3" ? "alleen 3-fasig" : "alleen 1-fasig")}.");
        else if (m.DriveFasen == "1/3" && voeding.Fase == "1") op.Add("Deze drive mag op 1-fase én op 3-fase 200–240 VAC. Op 1-fase even de kaststroom nalopen.");
        if (m.DriveW != m.VermogenW)
            op.Add($"Motor is {Vermogen(m.VermogenW)}, de bijbehorende drive is {Vermogen(m.DriveW)}. Zo staat de combinatie in de 1S-tabel; niet zelf een drive met hetzelfde kW-getal kiezen.");
        if (k.Olie && m.OlieKoppelNm is double on && m.OlieVermogenW is int ow)
            op.Add($"Met oliedichting daalt het continuvermogen van dit frame naar {Vermogen(ow)} / {Koppel(on)}.");
        if (kabel.Soort == KabelSoort.Geen)
            op.Add("50 W valt buiten de standaard CA1A-voedings- en remkabel. De encoderkabel is wel een R88A-CR1A. Voeding en rem volgens de manual bedraden; geen CA1A bestellen.");
        if (kabel.Familie is "CA1H" or "CA1J" or "CA1K")
        {
            var e = kabel.Familie[^1];
            op.Add($"Dit frame levert Omron tot 20 m. Alleen als je die kabel echt verlengt: R88A-CA1{e}E10BF (10 m) of R88A-CA1{e}E20BF (20 m). Niet extra bestellen bovenop een kabel die al lang genoeg is.");
        }
        op.Add("Stuurspanning 24 VDC en de EtherCAT-kabel tussen de drives zitten niet in deze typenummers.");

        var regels = new List<Regel>
        {
            new("motor", "Servomotor", motorModel, $"{Vermogen(m.VermogenW)} · {Toeren(m.Toerental)} · {TraagheidTekst(m.Traagheid)} · max {Toeren(m.MaxToerental)}"),
            new("drive", "Servodrive", past ? drive : null, past ? $"EtherCAT · {(k.Ss1 ? "STO + SS1 + SLS" : "STO")} · voeding {voeding.Titel}" : "Geen geldige drive op deze voeding"),
        };
        if (k.Netfilter)
        {
            var f = FilterVoor(m.Drive, voeding.Fase);
            regels.Add(new("filter", "Netfilter", past ? f.Model : null, f.Detail));
            if (past && f.Waarschuwing is not null) op.Add(f.Waarschuwing);
        }

        int? meter = k.KabelM is int km && kabel.Lengtes.Contains(km) ? km : null;
        var soort = k.Flex ? "flexibel, kabelrups" : "vast, standaard";
        var fl = k.Flex ? "F" : "";
        var l = meter?.ToString("000") ?? "";
        if (kabel.Soort == KabelSoort.Geen)
        {
            regels.Add(new("power", "Motorvoedingskabel", null, "Geen standaardtypenummer voor 50 W"));
            if (k.Rem) regels.Add(new("brake", "Remkabel", null, "24 VDC-rem zit op de motor (-B), zonder standaard CA1A-kabel"));
        }
        else if (meter is null) regels.Add(new("power", "Motorvoedingskabel", null, "Kies een kabellengte"));
        else if (kabel.Soort == KabelSoort.Los)
        {
            regels.Add(new("power", "Motorvoedingskabel", $"R88A-{kabel.Familie}{l}S{fl}", $"{meter} m · {soort} · zonder remaders"));
            if (k.Rem) regels.Add(new("brake", "Remkabel", $"R88A-{kabel.Familie}{l}B{fl}", $"{meter} m · {soort} · los van de voedingskabel"));
        }
        else if (kabel.Soort == KabelSoort.Samen)
            regels.Add(new("power", k.Rem ? "Motorvoedingskabel met rem" : "Motorvoedingskabel", $"R88A-{kabel.Familie}{l}{(k.Rem ? "B" : "S")}{fl}", $"{meter} m · {soort}"));
        else if (k.Rem)
            regels.Add(new("power", "Motorvoedingskabel met rem", $"R88A-{kabel.RemFamilie}{l}B{fl}", $"{meter} m · {soort} · andere kabelfamilie dan zonder rem"));
        else
            regels.Add(new("power", "Motorvoedingskabel", $"R88A-{kabel.Familie}{l}S{fl}", $"{meter} m · {soort} · zonder remaders"));

        if (meter is null)
            regels.Add(new("encoder", "Encoderkabel", null, kabel.Soort == KabelSoort.Geen ? "Lengte nog kiezen; familie R88A-CR1A" : "Kies een kabellengte"));
        else
            regels.Add(new("encoder", "Encoderkabel", Encoderkabel(m, meter.Value, k.Flex), $"{meter} m · {soort} · batterijloze absolute encoder"));

        var uitlegMotor = new List<string>
        {
            "R88M-1 = AC-servomotor 1S",
            $"{m.Traagheid} = {TraagheidTekst(m.Traagheid)}",
            $"{VermogenCode[m.VermogenW]} = {Vermogen(m.VermogenW)}",
            $"{m.Toerental / 100} = {Toeren(m.Toerental)}",
            $"{m.Basis[^1]} = {m.Spanning} VAC, absolute encoder",
        };
        var tekens = new List<string>();
        if (k.Rem) tekens.Add("B = 24 VDC-rem");
        if (k.Olie) tekens.Add("O = oliedichting");
        if (k.Spie) tekens.Add("S2 = spie en tapgat");
        uitlegMotor.Add(tekens.Count > 0 ? string.Join(" · ", tekens) : "Geen suffix = rechte as, geen rem, geen oliedichting");

        var code = m.Drive.Replace("R88D-1SN", "").Replace("-ECT", "");
        var uitlegDrive = new List<string>
        {
            "R88D-1SN = servodrive 1S, EtherCAT",
            $"{code[..^1]} = nominaal {Vermogen(m.DriveW)}",
            code[^1] switch { 'L' => "L = 100 VAC", 'H' => "H = 200 VAC", _ => "F = 400 VAC" },
            k.Ss1 ? "-51 = SS1 en SLS erbij, bovenop STO" : "Zonder -51 = STO, geen SS1/SLS",
        };

        var kabelKlaar = kabel.Soort == KabelSoort.Geen ? meter is not null : regels.First(r => r.Sleutel == "power").Model is not null;
        return new Uitkomst(motorModel, past ? drive : "", regels, op, !past, kabelKlaar && past, uitlegMotor, uitlegDrive);
    }

    /// <summary>De motoren in dit toerental die het gevraagde koppel leveren (kleinste eerst), en of er een is die alleen op de fase afvalt.</summary>
    public static (List<Motor> Passend, bool AlleenAndereFase) VanuitKoppel(string voedingId, int toerental, double koppelNm, bool olie, double? werkToerental)
    {
        var v = VoedingVan(voedingId);
        var genoeg = MotorenVoor(v.Spanning, toerental)
            .Where(m => !(werkToerental is double wt && wt > m.MaxToerental))
            .Where(m => (olie && m.OlieKoppelNm is double o ? o : m.KoppelNm) + 1e-6 >= koppelNm).ToList();
        var passend = genoeg.Where(m => FasePast(m.DriveFasen, v.Fase)).ToList();
        return (passend, passend.Count == 0 && genoeg.Count > 0);
    }

    /// <summary>Eén as als tekst voor het klembord.</summary>
    public static string AsTekst(string naam, int aantal, IEnumerable<Regel> regels, IEnumerable<string> opmerkingen)
    {
        var r = regels.Select(x => $"{x.Label}: {(x.Model is null ? "—" : aantal > 1 ? $"{aantal}× {x.Model}" : x.Model)}");
        var o = opmerkingen.Select(x => "- " + x);
        return $"{naam} · {aantal} {(aantal == 1 ? "stuk" : "stuks")}\n" + string.Join("\n", r.Concat(o));
    }
}
