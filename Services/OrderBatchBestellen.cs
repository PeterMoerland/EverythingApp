using EverythingApp.Models;

namespace EverythingApp.Services;

/// <summary>
/// Inkooporders maken van regels uit de orderbatch (wens Peter 8-12-2026; in Access: de knop onder de orderbatch).
/// Per leverancier één bestelling; elke regel houdt zijn eigen werkorder en de kop krijgt de werkorder met de meeste
/// regels. Horen de werkorders bij verschillende BV's, dan wordt het per BV een eigen bestelling (de BV van een
/// bestelling volgt het project van zijn werkorder). De bestelling krijgt de standaardwaarden van de leverancier en
/// blijft in de status Aanmaken: nakijken en doorzetten (met de gewone goedkeuring) gebeurt in Bestellingen.
/// Regels die op een bestelling staan gaan uit de batch; wat is overgeslagen of mislukt blijft staan.
/// De prijs per regel gaat zoals in Bestellingen en VerkoopBestellen: bestelnummer, prijs per stuk en korting van deze
/// leverancier, anders de kostprijs van het artikel als schatting.
/// </summary>
public class OrderBatchBestellen
{
    private readonly IBestelRepository _bestel;
    private readonly IOrderBatchRepository _batch;
    private readonly IArtikelRepository _artikelen;
    private readonly IUrenRepository _uren;
    private static readonly System.Globalization.CultureInfo Nl = new("nl-NL");

    public OrderBatchBestellen(IBestelRepository bestel, IOrderBatchRepository batch, IArtikelRepository artikelen, IUrenRepository uren)
    {
        _bestel = bestel; _batch = batch; _artikelen = artikelen; _uren = uren;
    }

    /// <summary>Een bestelling die er gaat komen: leverancier, BV (0 = onbekend), de werkorder voor de kop en de regels.</summary>
    public sealed record Groep(int LeverancierId, string Leverancier, int Bv, int KopWerkorder, List<OrderBatchRegel> Regels)
    {
        public decimal Indicatie => Regels.Sum(r => r.Totaal);
        public int Werkorders => Regels.Select(r => r.OrderId).Distinct().Count();
    }

    /// <summary>Wat er gaat gebeuren: de bestellingen en de regels die niet meekunnen, met de reden.</summary>
    public sealed record Plan(List<Groep> Groepen, List<(OrderBatchRegel Regel, string Reden)> Overslaan)
    {
        public int Regels => Groepen.Sum(g => g.Regels.Count);
    }

    /// <summary>Een aangemaakte bestelling: PO-nummer, leverancier, aantal regels, totaal en wat er op te merken valt.</summary>
    public sealed record Gemaakt(int BestellingId, string Leverancier, int Regels, decimal Totaal, string? Let);

    /// <summary>Nagaan wat er van deze regels besteld kan worden. Leest alleen.</summary>
    public async Task<Plan> PlanAsync(IReadOnlyList<OrderBatchRegel> regels)
    {
        var overslaan = new List<(OrderBatchRegel, string)>();
        var goed = new List<(OrderBatchRegel Regel, int Bv)>();
        HashSet<int> geenRecht;
        try { geenRecht = await _bestel.WerkordersZonderBestelrechtAsync(); } catch { geenRecht = new(); }
        var perWerkorder = new Dictionary<int, (string? Niet, int Bv)>();

        foreach (var r in regels)
        {
            if (r.Aantal < 1) { overslaan.Add((r, "geen aantal")); continue; }
            if (r.LeverancierId is not int) { overslaan.Add((r, "geen leverancier bij het artikel")); continue; }
            if (r.OrderId is not int wo || wo <= 0) { overslaan.Add((r, "geen werkorder")); continue; }
            if (!perWerkorder.TryGetValue(wo, out var info))
            {
                string? niet = null;
                var bv = 0;
                try
                {
                    var w = await _uren.GetWorkorderAsync(wo);
                    if (w is null) niet = "de werkorder bestaat niet";
                    else if (!w.InkoopToegestaan) niet = $"op werkorder {w.Nummer} mag niet ingekocht worden";
                    else if (geenRecht.Contains(wo)) niet = $"de BV van werkorder {w.Nummer} mag niet bestellen";
                    else bv = await _bestel.ProjectBvAsync(wo) ?? 0;
                }
                catch (Exception ex) { niet = "werkorder controleren mislukt: " + ex.GetBaseException().Message; }
                perWerkorder[wo] = info = (niet, bv);
            }
            if (info.Niet is not null) { overslaan.Add((r, info.Niet)); continue; }
            goed.Add((r, info.Bv));
        }

        var groepen = goed.GroupBy(x => (Lev: x.Regel.LeverancierId!.Value, x.Bv))
            .Select(g =>
            {
                var lijst = g.Select(x => x.Regel).ToList();
                var kop = lijst.GroupBy(r => r.OrderId!.Value).OrderByDescending(w => w.Count()).ThenBy(w => w.Key).First().Key;
                return new Groep(g.Key.Lev, lijst[0].Leverancier, g.Key.Bv, kop, lijst);
            })
            .OrderBy(g => g.Leverancier, StringComparer.OrdinalIgnoreCase).ToList();
        return new Plan(groepen, overslaan);
    }

    /// <summary>
    /// Eén bestelling maken van een groep en de regels uit de batch halen. Gooit een fout als de bestelling zelf niet
    /// lukt; een regel die niet lukt blijft in de batch en staat in de opmerking.
    /// </summary>
    public async Task<Gemaakt> MaakAsync(Groep groep, int? door)
    {
        if (!_bestel.Beschikbaar) throw new InvalidOperationException("Bestellen kan alleen met de live database.");
        var id = await _bestel.NieuweBestellingAsync(groep.LeverancierId, groep.KopWerkorder, door);      // BV = die van het project van de werkorder
        if (id <= 0) throw new InvalidOperationException("De bestelling kon niet aangemaakt worden.");

        var vandaag = DateOnly.FromDateTime(DateTime.Today);
        DateOnly? leverdatum = null;
        try
        {
            if (await _bestel.LeverancierStandaardAsync(groep.LeverancierId) is { } standaard)
            {
                await _bestel.VulStandaardAsync(id, standaard, afleverenBijStandaard: false);
                leverdatum = standaard.Leverdatum(vandaag);
            }
        }
        catch { /* zonder standaardwaarden is het nog steeds een bestelling; de gebruiker vult ze in Bestellingen */ }
        try { await _bestel.VoegOpmerkingToeAsync(id, "Aangemaakt uit de orderbatch."); } catch { }

        decimal totaal = 0;
        var gelukt = new List<int>();
        var mislukt = 0;
        foreach (var r in groep.Regels)
        {
            try
            {
                ArtikelLeverancier? al = null;
                Artikel? art = null;
                try { al = (await _artikelen.LeveranciersAsync(r.ArtikelId)).FirstOrDefault(x => x.LeverancierId == groep.LeverancierId); } catch { }
                try { art = await _artikelen.GetAsync(r.ArtikelId); } catch { }
                var bestelnr = (al?.Artikelnummer ?? "").Trim();
                var fabriek = (art?.CodeFabrikant ?? "").Trim();
                var code = bestelnr.Length > 0 ? bestelnr : fabriek.Length > 0 ? fabriek : r.Code;
                var oms = r.Omschrijving;
                if (bestelnr.Length > 0 && fabriek.Length > 0 && fabriek != bestelnr && !oms.StartsWith(fabriek)) oms = fabriek + " " + oms;

                var regel = new Orderregel
                {
                    OrderId = id,
                    Aantal = r.Aantal,
                    EenheidId = 2,      // stuks
                    Artikelcode = code.Length > 100 ? code[..100] : code,
                    Omschrijving = oms.Length > 400 ? oms[..400] : oms,
                    MdeCode = r.ArtikelId.ToString(),
                    Leverdatum = leverdatum,
                    WerkorderId = r.OrderId,
                    Opmerking = r.Opmerking ?? "",
                };
                if (al is not null && al.PrijsPerVe > 0)
                {
                    regel.Prijs = al.StuksPerVe == 0 ? al.PrijsPerVe : Math.Round(al.PrijsPerVe / al.StuksPerVe, 4);
                    regel.Korting = al.Korting == 0 ? null : al.Korting;
                }
                else regel.Schatprijs = r.StuksPrijs;

                await _bestel.BewaarRegelAsync(regel);
                gelukt.Add(r.Id);
                totaal += Orderregel.Bereken(regel.Aantal, regel.Prijs ?? regel.Schatprijs, regel.Korting);
            }
            catch { mislukt++; }
        }
        // pas uit de batch als de regel echt op de bestelling staat
        if (gelukt.Count > 0) await _batch.VerwijderAsync(gelukt);

        var let = new List<string>();
        if (mislukt > 0) let.Add($"{mislukt} regel{(mislukt == 1 ? "" : "s")} niet gelukt, {(mislukt == 1 ? "die staat" : "die staan")} nog in de batch");
        try
        {
            if (await _bestel.FlowInfoAsync(id) is { } info && info.MinimumOrder > 0 && totaal < info.MinimumOrder)
                let.Add($"onder het minimum orderbedrag van {info.MinimumOrder.ToString("C2", Nl)}" +
                        (info.Orderkosten > 0 ? $" (toeslag {info.Orderkosten.ToString("C2", Nl)} niet toegevoegd)" : ""));
        }
        catch { }
        return new Gemaakt(id, groep.Leverancier, gelukt.Count, totaal, let.Count > 0 ? string.Join("; ", let) : null);
    }
}
