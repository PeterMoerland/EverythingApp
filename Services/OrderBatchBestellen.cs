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
/// Afronden op hele verpakkingen (wens Peter 23-12-2026): de batch houdt per stuk bij wat er nodig is; hier wordt per
/// artikel, over alle werkorders van de bestelling samen, afgerond op de verpakking van deze leverancier (StuksPerVE).
/// Elke werkorder krijgt wat hij vroeg. Wat over is komt als eigen regel op de voorraadorder van dezelfde BV (de
/// grijpvoorraad; VoorraadOrders). Staat het artikel in deze bestelling al op een voorraadorder, dan komt het bij die
/// regel; is er voor de BV geen voorraadorder, dan bij de regel met het grootste aantal.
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
        public decimal Indicatie => Regels.Sum(r => r.Totaal) + Afrondingen.Sum(a => a.Over * (a.StuksPrijs ?? 0));
        public int Werkorders => Regels.Select(r => r.OrderId).Distinct().Count();
        /// <summary>De artikelen waarvan het aantal op de bestelling omhoog gaat naar hele verpakkingen.</summary>
        public List<Afronding> Afrondingen { get; init; } = new();
    }

    /// <summary>
    /// Eén artikel dat op hele verpakkingen wordt afgerond: <paramref name="Nodig"/> uit de batch, <paramref name="Besteld"/>
    /// op de bestelling. Het verschil komt bij de batchregel <paramref name="OpRegelId"/>, of (als die leeg is) als eigen
    /// regel op de voorraadorder <paramref name="VoorraadWerkorder"/>. <paramref name="NaarVoorraad"/> = het komt op een voorraadorder.
    /// </summary>
    public sealed record Afronding(int ArtikelId, string Code, string Omschrijving, int Nodig, decimal Ve, int Besteld,
                                   int? OpRegelId, int? VoorraadWerkorder, string VoorraadNaam, bool NaarVoorraad, decimal? StuksPrijs)
    {
        public int Over => Besteld - Nodig;
    }

    /// <summary>Het aantal naar boven op hele verpakkingen; een verpakking van 1 of minder rondt niet af.</summary>
    public static int OpVerpakking(int aantal, decimal ve)
        => ve <= 1 || aantal <= 0 ? aantal : (int)Math.Ceiling(Math.Ceiling(aantal / ve) * ve);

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

        // afronden op hele verpakkingen, per bestelling en per artikel
        Dictionary<int, List<BatchLeverancier>> levs;
        List<VoorraadWerkorder> voorraad;
        try { levs = await _batch.LeveranciersVanAsync(goed.Select(x => x.Regel.ArtikelId).Distinct()); } catch { levs = new(); }
        try { voorraad = (await _batch.VoorraadWerkordersAsync()).Where(v => !geenRecht.Contains(v.WerkorderId)).ToList(); } catch { voorraad = new(); }
        groepen = groepen.Select(g => g with { Afrondingen = Afrondingen(g, levs, voorraad) }).ToList();
        return new Plan(groepen, overslaan);
    }

    private static List<Afronding> Afrondingen(Groep g, Dictionary<int, List<BatchLeverancier>> levs, List<VoorraadWerkorder> voorraad)
    {
        var uit = new List<Afronding>();
        // de lijst staat al op voorkeur; een project zonder BV telt als de algemene voorraadorder
        var vanBv = voorraad.FirstOrDefault(v => v.Bv == g.Bv) ?? (g.Bv == 0 ? voorraad.FirstOrDefault() : null);
        foreach (var art in g.Regels.GroupBy(r => r.ArtikelId))
        {
            var ve = levs.GetValueOrDefault(art.Key)?.FirstOrDefault(l => l.LeverancierId == g.LeverancierId)?.StuksPerVe ?? 1;
            var nodig = art.Sum(r => r.Aantal);
            var besteld = OpVerpakking(nodig, ve);
            if (besteld <= nodig) continue;
            var eerste = art.First();
            // staat het artikel hier al op een voorraadorder, dan hoort het overschot bij die regel
            var alVoorraad = art.FirstOrDefault(r => voorraad.Any(v => v.WerkorderId == r.OrderId));
            if (alVoorraad is not null)
            {
                var v = voorraad.First(x => x.WerkorderId == alVoorraad.OrderId);
                uit.Add(new Afronding(art.Key, eerste.Code, eerste.Omschrijving, nodig, ve, besteld, alVoorraad.Id, v.WerkorderId, v.Naam, true, eerste.StuksPrijs));
            }
            else if (vanBv is not null)
                uit.Add(new Afronding(art.Key, eerste.Code, eerste.Omschrijving, nodig, ve, besteld, null, vanBv.WerkorderId, vanBv.Naam, true, eerste.StuksPrijs));
            else
            {
                var grootste = art.OrderByDescending(r => r.Aantal).ThenBy(r => r.Id).First();
                uit.Add(new Afronding(art.Key, eerste.Code, eerste.Omschrijving, nodig, ve, besteld, grootste.Id, null, "", false, eerste.StuksPrijs));
            }
        }
        return uit;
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

        // Een bestelregel voor dit artikel: bestelnummer, omschrijving en prijs van deze leverancier.
        async Task ZetRegelAsync(int artikelId, string artikelCode, string omschrijving, decimal? stuksPrijs,
                                 double aantal, int? werkorderId, string opmerking)
        {
            ArtikelLeverancier? al = null;
            Artikel? art = null;
            try { al = (await _artikelen.LeveranciersAsync(artikelId)).FirstOrDefault(x => x.LeverancierId == groep.LeverancierId); } catch { }
            try { art = await _artikelen.GetAsync(artikelId); } catch { }
            var bestelnr = (al?.Artikelnummer ?? "").Trim();
            var fabriek = (art?.CodeFabrikant ?? "").Trim();
            var code = bestelnr.Length > 0 ? bestelnr : fabriek.Length > 0 ? fabriek : artikelCode;
            var oms = omschrijving;
            if (bestelnr.Length > 0 && fabriek.Length > 0 && fabriek != bestelnr && !oms.StartsWith(fabriek)) oms = fabriek + " " + oms;

            var regel = new Orderregel
            {
                OrderId = id,
                Aantal = aantal,
                EenheidId = 2,      // stuks
                Artikelcode = code.Length > 100 ? code[..100] : code,
                Omschrijving = oms.Length > 400 ? oms[..400] : oms,
                MdeCode = artikelId.ToString(),
                Leverdatum = leverdatum,
                WerkorderId = werkorderId,
                Opmerking = opmerking,
            };
            if (al is not null && al.PrijsPerVe > 0)
            {
                regel.Prijs = al.StuksPerVe == 0 ? al.PrijsPerVe : Math.Round(al.PrijsPerVe / al.StuksPerVe, 4);
                regel.Korting = al.Korting == 0 ? null : al.Korting;
            }
            else regel.Schatprijs = stuksPrijs;

            await _bestel.BewaarRegelAsync(regel);
            totaal += Orderregel.Bereken(regel.Aantal, regel.Prijs ?? regel.Schatprijs, regel.Korting);
        }
        static string Per(decimal ve) => ve.ToString("0.##", Nl);
        static string Met(string opmerking, string erbij) => opmerking.Trim().Length == 0 ? erbij : opmerking.Trim() + " · " + erbij;

        var opRegel = groep.Afrondingen.Where(a => a.OpRegelId is not null).ToDictionary(a => a.OpRegelId!.Value);
        var artikelGelukt = new HashSet<int>();
        foreach (var r in groep.Regels)
        {
            try
            {
                double aantal = r.Aantal;
                var opm = r.Opmerking ?? "";
                if (opRegel.TryGetValue(r.Id, out var af))
                {
                    aantal += af.Over;
                    opm = Met(opm, $"{af.Over} erbij door afronden op de verpakking (per {Per(af.Ve)})");
                }
                await ZetRegelAsync(r.ArtikelId, r.Code, r.Omschrijving, r.StuksPrijs, aantal, r.OrderId, opm);
                gelukt.Add(r.Id);
                artikelGelukt.Add(r.ArtikelId);
            }
            catch { mislukt++; }
        }
        // wat door het afronden over is: een eigen regel op de voorraadorder (alleen als het artikel zelf op de bestelling staat)
        var afgerond = 0;
        var afrondenMislukt = 0;
        foreach (var af in groep.Afrondingen)
        {
            if (!artikelGelukt.Contains(af.ArtikelId)) continue;
            if (af.OpRegelId is int op) { if (gelukt.Contains(op)) afgerond++; else afrondenMislukt++; continue; }
            try
            {
                await ZetRegelAsync(af.ArtikelId, af.Code, af.Omschrijving, af.StuksPrijs, af.Over, af.VoorraadWerkorder,
                                    $"Voor de voorraad: over door afronden op de verpakking (per {Per(af.Ve)}; nodig {af.Nodig})");
                afgerond++;
            }
            catch { afrondenMislukt++; }
        }
        // pas uit de batch als de regel echt op de bestelling staat
        if (gelukt.Count > 0) await _batch.VerwijderAsync(gelukt);

        var let = new List<string>();
        if (afgerond > 0) let.Add($"{afgerond} artikel{(afgerond == 1 ? "" : "en")} afgerond op hele verpakkingen");
        if (afrondenMislukt > 0) let.Add($"bij {afrondenMislukt} artikel{(afrondenMislukt == 1 ? "" : "en")} is het afronden op de verpakking niet gelukt: kijk het aantal na");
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
