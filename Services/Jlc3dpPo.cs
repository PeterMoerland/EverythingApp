using System.Globalization;
using System.Xml.Linq;
using EverythingApp.Models;

namespace EverythingApp.Services;

/// <summary>Een regel die uit een JLC-bestelling in een nieuwe PO komt.</summary>
public sealed record Jlc3dpPoRegel(int? ArtikelId, string Omschrijving, int Aantal, decimal? PrijsEuro, DateOnly? Leverdatum);

/// <summary>Wat er in de PO komt: de regels, de koers en eventueel waarom er geen prijzen zijn.</summary>
public sealed record Jlc3dpPoVoorstel(string Batch, List<Jlc3dpPoRegel> Regels, decimal? Koers, DateOnly? KoersDatum, string? Melding)
{
    /// <summary>"1 USD = € 0,8857 (ECB 10-11-2026)".</summary>
    public string KoersTekst => Koers is decimal k
        ? $"1 USD = € {(1m / k).ToString("0.0000", new CultureInfo("nl-NL"))} (ECB {KoersDatum:d-M-yyyy})" : "zonder koers";
}

/// <summary>
/// Een PO vullen vanuit een JLC3DP-bestelling (wens Peter 9-12-2026): per opdracht een regel (artikel uit de bestandsnaam,
/// aantal, stuksprijs in euro), een regel voor de verzending, en het W-nummer in de opmerking (dan koppelt ExterneOrders
/// de PO vanzelf). JLC rekent in dollars; omgerekend met de ECB-koers van de dag van betalen (anders van vandaag).
/// De PO zelf (leverancier, werkorder) maakt Bestellingen, zoals elke nieuwe bestelling.
/// </summary>
public class Jlc3dpPo(Jlc3dp jlc, IBestelRepository repo)
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static (DateTime Op, Dictionary<DateOnly, decimal> Koersen)? _ecb;

    /// <summary>De regels voor de PO, zonder iets te bewaren.</summary>
    public async Task<Jlc3dpPoVoorstel> VoorstelAsync(string batch)
    {
        var opdrachten = await OpdrachtenAsync(batch);
        if (opdrachten.Count == 0) return new(batch, new(), null, null, $"JLC-bestelling {batch} niet gevonden (laatste 12 maanden).");

        // de koers van de besteldag (staat in het W-nummer: W20261111… = 11-11-2026); in het weekend de vrijdag ervoor
        var dag = BestelDag(batch) ?? DateOnly.FromDateTime(DateTime.Today);
        // zonder leverdatum van JLC: tien dagen na de bestelling (ongeveer wat JLC met DHL Express nodig heeft)
        var standaardLever = dag.AddDays(10);
        var (koers, koersDag, koersFout) = await KoersAsync(dag);

        decimal? Euro(decimal usd, int aantal) => koers is decimal k && aantal > 0 ? Math.Round(usd / aantal / k, 4) : null;
        var regels = new List<Jlc3dpPoRegel>();
        foreach (var o in opdrachten.OrderBy(o => o.Bestand, StringComparer.OrdinalIgnoreCase))
        {
            var art = ExterneOrders.ArtikelUitBestand(o.Bestand);
            regels.Add(new Jlc3dpPoRegel(art, Omschrijving(o), o.Aantal, Euro(o.Product, o.Aantal),
                o.Levering is DateTime l ? DateOnly.FromDateTime(l) : standaardLever));
        }
        var verzending = opdrachten.Sum(o => o.Verzending);
        if (verzending > 0)
            regels.Add(new Jlc3dpPoRegel(null, $"Verzending JLC3DP {batch}", 1, Euro(verzending, 1), regels.Max(r => r.Leverdatum)));
        return new(batch, regels, koers, koersDag, koersFout);
    }

    /// <summary>De regels in de PO zetten en het W-nummer in de opmerking. Geeft een korte uitleg terug.</summary>
    public async Task<string> VulAsync(int orderId, string batch)
    {
        var v = await VoorstelAsync(batch);
        if (v.Regels.Count == 0) return v.Melding ?? "Geen regels gevonden.";
        foreach (var r in v.Regels)
        {
            await repo.BewaarRegelAsync(new Orderregel
            {
                OrderId = orderId,
                Aantal = r.Aantal,
                EenheidId = 2,                      // stuks
                Artikelcode = r.ArtikelId?.ToString() ?? "",
                MdeCode = r.ArtikelId?.ToString() ?? "",
                Omschrijving = r.Omschrijving.Length > 400 ? r.Omschrijving[..400] : r.Omschrijving,
                Leverdatum = r.Leverdatum,
                Prijs = r.PrijsEuro,
            });
        }
        await repo.VoegOpmerkingToeAsync(orderId, "Ordernr: " + batch);
        var opdrachten = v.Regels.Count(r => !r.Omschrijving.StartsWith("Verzending JLC3DP"));
        return $"{opdrachten} regel{(opdrachten == 1 ? "" : "s")} uit {batch}{(v.Regels.Count > opdrachten ? " en de verzending" : "")}, {v.KoersTekst}"
            + (v.Melding is null ? "" : ". " + v.Melding);
    }

    private async Task<List<Jlc3dpOpdracht>> OpdrachtenAsync(string batch)
    {
        foreach (var periode in new[] { 2, 3 })
        {
            var (lijst, fout) = await jlc.OpdrachtenAsync(periode);
            if (fout is not null) throw new InvalidOperationException(fout);
            var uit = lijst.Where(o => o.BatchNum == batch && o.Status != 0).ToList();
            if (uit.Count > 0) return uit;
        }
        return new();
    }

    /// <summary>De besteldag uit het W-nummer ("W2026111115365541" -> 11-11-2026), of null.</summary>
    public static DateOnly? BestelDag(string batch)
        => batch.Length >= 9 && DateOnly.TryParseExact(batch.Substring(1, 8), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    /// <summary>"56362 Prnt01 Base06 twister Reeses NCP.stl" -> "Prnt01 Base06 twister Reeses NCP" (zoals de PO-regels nu).</summary>
    private static string Omschrijving(Jlc3dpOpdracht o)
    {
        var naam = Path.GetFileNameWithoutExtension(o.Bestand ?? "").Trim();
        if (ExterneOrders.ArtikelUitBestand(naam) is int a) naam = naam[(naam.IndexOf(a.ToString(), StringComparison.Ordinal) + a.ToString().Length)..].Trim(' ', '-', '_');
        return naam.Length > 0 ? naam : o.Bestand ?? o.OrderNo;
    }

    /// <summary>De ECB-koers (USD per euro) van de dag, of de laatste dag ervoor; een uur onthouden.</summary>
    public static async Task<(decimal? Koers, DateOnly? Dag, string? Fout)> KoersAsync(DateOnly dag)
    {
        try
        {
            if (_ecb is not { } c || DateTime.Now - c.Op > TimeSpan.FromHours(1))
            {
                var xml = XDocument.Parse(await Http.GetStringAsync("https://www.ecb.europa.eu/stats/eurofxref/eurofxref-hist-90d.xml"));
                var koersen = new Dictionary<DateOnly, decimal>();
                foreach (var d in xml.Descendants().Where(e => e.Name.LocalName == "Cube" && e.Attribute("time") is not null))
                {
                    var usd = d.Elements().FirstOrDefault(e => (string?)e.Attribute("currency") == "USD");
                    if (usd is not null && DateOnly.TryParse((string)d.Attribute("time")!, CultureInfo.InvariantCulture, out var t)
                        && decimal.TryParse((string?)usd.Attribute("rate"), NumberStyles.Any, CultureInfo.InvariantCulture, out var r))
                        koersen[t] = r;
                }
                _ecb = (DateTime.Now, koersen);
            }
            var lijst = _ecb.Value.Koersen;
            if (lijst.Count == 0) return (null, null, "Geen ECB-koers gevonden: de PO-regels hebben nog geen prijs.");
            var beste = lijst.Keys.Where(k => k <= dag).DefaultIfEmpty(lijst.Keys.Min()).Max();
            return (lijst[beste], beste, null);
        }
        catch (Exception ex) { return (null, null, "ECB-koers ophalen mislukt (" + ex.Message + "): de PO-regels hebben nog geen prijs."); }
    }
}
