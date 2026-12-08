using System.Globalization;
using System.Text.RegularExpressions;

namespace EverythingApp.Services;

// =====================================================================================================================
//  Prijslijst van een leverancier (Artikelen ▸ Prijslijsten leveranciers; wens Peter 8-12-2026)
//
//  Een leverancier (eerste: BJC Tools Tholen, bevestigingsmateriaal, bijna 20.000 regels) levert een Excel-lijst met
//  zijn artikelnummer, omschrijving, brutoprijs, prijseenheid ("100 stuks"), korting en nettoprijs. Het scherm filtert
//  die lijst, laat regels aanvinken en maakt er in één keer artikelen van. Hier staat wat daar geen database voor nodig
//  heeft: het bestand lezen, de artikelcode voorstellen en de prijseenheid omzetten naar een leveranciersregel.
// =====================================================================================================================

/// <summary>Een regel uit de lijst van de leverancier.</summary>
/// <param name="Factor">Voor hoeveel stuks de prijs geldt (100 bij "100 stuks").</param>
/// <param name="Korting">Als fractie: 0,6 = 60%.</param>
public sealed record LijstRegel(int Rij, string Nummer, string Omschrijving, string OudNummer, decimal Bruto, string Prijseenheid,
                                decimal Factor, decimal Verpakking, string Ean, decimal Korting, decimal Netto)
{
    /// <summary>De omschrijving in kleine letters, om in te zoeken.</summary>
    public string Zoek { get; } = Omschrijving.ToLowerInvariant();
    public decimal NettoPerStuk => Factor > 0 ? Netto / Factor : Netto;
}

public static class LeveranciersLijst
{
    public const int MaxCode = 45;          // Artikelen.ArtikelCodeMDE
    public const long MaxBestand = 25 * 1024 * 1024;

    // ------------------------------------------------------------------ lezen

    /// <summary>
    /// De lijst lezen uit een .xlsx of .xls. De kolommen worden aan hun kop herkend (Omschrijving, Prijs, Prijseenheid,
    /// Korting, netto prijs …); de eerste kolom met "nr" of "nummer" die niet "oud" heet is het artikelnummer van de
    /// leverancier. Gooit een <see cref="InvalidOperationException"/> met een leesbare tekst als dat niet lukt.
    /// </summary>
    public static (List<LijstRegel> Regels, List<string> Opmerkingen) Lees(byte[] bestand)
    {
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);   // nodig voor oude .xls
        var tabel = new List<object?[]>();
        try
        {
            using var lezer = ExcelDataReader.ExcelReaderFactory.CreateReader(new MemoryStream(bestand));
            while (lezer.Read())
            {
                var rij = new object?[lezer.FieldCount];
                for (var i = 0; i < rij.Length; i++) rij[i] = lezer.GetValue(i);
                tabel.Add(rij);
            }
        }
        catch (Exception ex) { throw new InvalidOperationException("Dit bestand is niet als Excel te lezen: " + ex.GetBaseException().Message); }

        static string Kop(object? v) => (Convert.ToString(v, CultureInfo.InvariantCulture) ?? "").Trim().ToLowerInvariant();
        var kopRij = tabel.Take(15).ToList().FindIndex(r => r.Any(c => Kop(c) == "omschrijving" || Kop(c).StartsWith("omschrijving")));
        if (kopRij < 0) throw new InvalidOperationException("In de eerste regels van het blad staat geen kolom Omschrijving; dit lijkt geen prijslijst.");
        var kop = tabel[kopRij].Select(Kop).ToList();
        int Vind(Func<string, bool> past) => kop.FindIndex(k => k.Length > 0 && past(k));

        var kOms = Vind(k => k.StartsWith("omschrijving"));
        var kOud = Vind(k => k.Contains("oud"));
        var kNr = Vind(k => !k.Contains("oud") && !k.Contains("ean") && (k.Contains("nr") || k.Contains("nummer") || k.Contains("artikelcode")));
        var kEan = Vind(k => k.Contains("ean"));
        var kNetto = Vind(k => k.Contains("netto"));
        var kBruto = Vind(k => k is "prijs" or "brutoprijs" or "bruto prijs" or "bruto");
        var kEenheid = Vind(k => k.StartsWith("prijseenheid") || k == "eenheid");
        var kFactor = Vind(k => k.Contains("prfact") || k.Contains("prijsfactor"));
        var kVerp = Vind(k => k.StartsWith("verpakking"));
        var kKorting = Vind(k => k.StartsWith("korting"));
        if (kNr < 0) throw new InvalidOperationException("De lijst heeft geen kolom met het artikelnummer van de leverancier.");
        if (kBruto < 0 && kNetto < 0) throw new InvalidOperationException("De lijst heeft geen kolom Prijs of netto prijs.");

        var opmerkingen = new List<string>();
        var regels = new List<LijstRegel>();
        var gezien = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int leeg = 0, dubbel = 0;
        for (var i = kopRij + 1; i < tabel.Count; i++)
        {
            var r = tabel[i];
            object? Cel(int k) => k >= 0 && k < r.Length ? r[k] : null;
            var nr = Tekst(Cel(kNr));
            var oms = Regex.Replace(Tekst(Cel(kOms)), @"\s+", " ").Trim();
            if (nr.Length == 0 || oms.Length == 0) { leeg++; continue; }
            if (!gezien.Add(nr)) { dubbel++; continue; }
            var korting = Getal(Cel(kKorting)) ?? 0;
            if (korting > 1) korting /= 100;                        // 60 = 60%
            var bruto = Getal(Cel(kBruto));
            var netto = Getal(Cel(kNetto));
            bruto ??= netto ?? 0;
            if (kBruto < 0) korting = 0;                            // alleen een nettoprijs: die is de prijs
            netto ??= bruto.Value * (1 - korting);
            var eenheid = Tekst(Cel(kEenheid));
            var factor = Getal(Cel(kFactor)) ?? (Regex.Match(eenheid, @"^\s*(\d+)") is { Success: true } m ? decimal.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 1);
            if (factor <= 0) factor = 1;
            regels.Add(new LijstRegel(i + 1, nr, oms, Tekst(Cel(kOud)), bruto.Value, eenheid, factor, Getal(Cel(kVerp)) ?? 0, Tekst(Cel(kEan)),
                                      Math.Clamp(korting, 0, 1), netto.Value));
        }
        if (regels.Count == 0) throw new InvalidOperationException("Er staan geen regels met een artikelnummer en een omschrijving in de lijst.");
        if (leeg > 0) opmerkingen.Add($"{leeg} regels zonder artikelnummer of omschrijving overgeslagen");
        if (dubbel > 0) opmerkingen.Add($"{dubbel} regels met een artikelnummer dat al eerder in de lijst stond overgeslagen");
        if (kKorting < 0 && kBruto >= 0 && kNetto < 0) opmerkingen.Add("geen kolom Korting: de prijs is als nettoprijs genomen");
        return (regels, opmerkingen);
    }

    private static string Tekst(object? v) => v switch
    {
        null => "",
        double d => d == Math.Floor(d) && Math.Abs(d) < 1e15 ? ((long)d).ToString(CultureInfo.InvariantCulture) : d.ToString(CultureInfo.InvariantCulture),
        _ => (Convert.ToString(v, CultureInfo.InvariantCulture) ?? "").Trim(),
    };

    private static decimal? Getal(object? v)
    {
        switch (v)
        {
            case null: return null;
            case double d: return Math.Round((decimal)d, 6);
            case int n: return n;
            case decimal m: return m;
        }
        var s = (Convert.ToString(v, CultureInfo.InvariantCulture) ?? "").Replace("€", "").Replace("%", "").Trim();
        if (s.Length == 0) return null;
        // "1.234,56" of "12,5" is Nederlands; "12.5" niet
        if (s.Contains(',')) s = s.Replace(".", "").Replace(',', '.');
        return decimal.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var g) ? g : null;
    }

    // ------------------------------------------------------------------ zoeken

    /// <summary>De woorden van de zoektekst, in kleine letters. Elk woord moet in de omschrijving voorkomen.</summary>
    public static string[] Woorden(string zoek)
        => (zoek ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static bool Past(LijstRegel r, string[] woorden) => woorden.All(w => r.Zoek.Contains(w, StringComparison.Ordinal));

    // ------------------------------------------------------------------ artikelcode

    private static readonly Regex Norm = new(@"\b((?:DIN|ISO|EN)\s?\d[\w/\-]*)\s+(.*)$", RegexOptions.Compiled);

    /// <summary>Het eerste woord van een omschrijving: daar hangt de afkorting aan.</summary>
    public static string EersteWoord(string omschrijving)
    {
        var i = omschrijving.IndexOf(' ');
        return i < 0 ? omschrijving : omschrijving[..i];
    }

    /// <summary>
    /// De afkorting die we zelf voorstellen voor een eerste woord: "…schroef" wordt "…schr." en "Zeskant…" wordt
    /// "Zesk.…"; de rest blijft. De gebruiker kan er in het scherm een eigen afkorting overheen zetten.
    /// </summary>
    public static string StandaardAfkorting(string woord)
    {
        var w = woord;
        if (w.StartsWith("Zeskant", StringComparison.Ordinal) && w.Length > 7) w = "Zesk." + w[7..];
        if (w.EndsWith("schroef", StringComparison.OrdinalIgnoreCase) && w.Length > 7) w = w[..^7] + "schr.";
        return w;
    }

    /// <summary>
    /// De voorgestelde artikelcode: het (afgekorte) eerste woord en dan alles vanaf de norm, bv.
    /// "Stelschroef kegelpunt DIN914 A2 M3X8MM" wordt "Stelschr. DIN914 A2 M3x8MM". Zonder norm in de omschrijving blijft
    /// de omschrijving zoals hij is. Hooguit <see cref="MaxCode"/> tekens.
    /// </summary>
    public static string Code(string omschrijving, IReadOnlyDictionary<string, string> afkortingen)
    {
        var oms = omschrijving.Trim();
        string code;
        if (Norm.Match(oms) is { Success: true } m && m.Index > 0)
        {
            var eerste = EersteWoord(oms);
            var afk = afkortingen.TryGetValue(eerste, out var eigen) && eigen.Trim().Length > 0 ? eigen.Trim() : StandaardAfkorting(eerste);
            var rest = Regex.Replace(m.Groups[2].Value.Trim(), @"(?<=\d)X(?=\d)", "x");
            code = $"{afk} {m.Groups[1].Value} {rest}";
        }
        else code = Regex.Replace(oms, @"(?<=\d)X(?=\d)", "x");
        return code.Length > MaxCode ? code[..MaxCode].TrimEnd() : code;
    }

    // ------------------------------------------------------------------ prijseenheid

    /// <summary>
    /// De prijseenheid van de leverancier als leveranciersregel (ArtikelSupplier): de verpakkingseenheid uit de tabel VE
    /// (1 = meter, 2 = stuks, 4 = zak, 5 = doos) en het aantal per verpakking. "100 stuks" is een doos van 100, zoals de
    /// bestaande regels in de database. <c>Bijzonder</c> = geen prijs per aantal stuks (doos, pak, kg): nakijken.
    /// </summary>
    public static (int VeId, decimal Stuks, bool Bijzonder) Eenheid(LijstRegel r)
    {
        var e = r.Prijseenheid.Trim().ToLowerInvariant();
        if (e.Contains("meter")) return (1, r.Factor, false);
        if (e.Length == 0 || e.Contains("stuk")) return r.Factor == 1 ? (2, 1, false) : (5, r.Factor, false);
        if (e.Contains("zak")) return (4, 1, true);
        return (5, 1, true);        // doos, pak, set, blister, kg: de prijs geldt per zo'n eenheid
    }
}
