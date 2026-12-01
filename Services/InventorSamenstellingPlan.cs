namespace EverythingApp.Services;

// ============================================================================
//  Van een export uit Inventor naar ArtikelSamenstelling (wens gebruiker 30-11-2026): het rekenwerk, zonder database.
//
//  Elke samenstelling in de boom krijgt alleen zijn DIRECTE onderdelen; de hele boom volgt vanzelf, omdat elke
//  subsamenstelling zijn eigen lijst heeft. Het aantal in de export geldt per bovenliggende samenstelling
//  (Inventor: ItemQuantity). Alleen regels met InventorImport worden vergeleken en vervangen; wat met de hand is
//  toegevoegd (kabels en dergelijke) blijft altijd staan.
// ============================================================================

/// <summary>Een regel van de export: volgnummer, het volgnummer van de regel erboven, aantal en (als bekend) het artikel.
/// <see cref="Genegeerd"/> = een dummy (zelf genegeerd, of onder een genegeerde samenstelling): doet niet mee (1-12-2026).</summary>
public record InvImpInvoer(int Volgnummer, int? Ouder, int Aantal, int? ArtikelId, string Naam, bool Genegeerd = false);

/// <summary>Een regel die nu in ArtikelSamenstelling staat. <see cref="Inventor"/> = uit een eerdere import.</summary>
public record InvImpBestaand(int Id, int OuderId, int ArtikelId, double Aantal, bool Inventor, string Naam);

public enum InvImpSoort { Gelijk, Nieuw, Aantal, Weg }

/// <summary>Wat er met één onderdeel van een samenstelling gebeurt. <see cref="Was"/> = het aantal dat er stond.</summary>
public record InvImpRegel(InvImpSoort Soort, int ArtikelId, double Aantal, double? Was, int? RegelId, string Naam, bool OokHandmatig);

public class InvImpSamenstelling
{
    public int ArtikelId { get; init; }
    public string Naam { get; init; } = "";
    /// <summary>Er stonden nog geen regels uit Inventor bij dit artikel.</summary>
    public bool Eerste { get; init; }
    public List<InvImpRegel> Regels { get; } = new();
    public int Handmatig { get; init; }

    public int Nieuw => Regels.Count(r => r.Soort == InvImpSoort.Nieuw);
    public int Weg => Regels.Count(r => r.Soort == InvImpSoort.Weg);
    public int Anders => Regels.Count(r => r.Soort == InvImpSoort.Aantal);
    public int Gelijk => Regels.Count(r => r.Soort == InvImpSoort.Gelijk);
    public bool Gewijzigd => Nieuw + Weg + Anders > 0;
}

public class InvImpPlan
{
    public List<InvImpSamenstelling> Samenstellingen { get; } = new();
    /// <summary>Regels zonder artikel: die kunnen niet in de artikeldatabase. Zonder "overslaan" houden ze de import tegen.</summary>
    public List<string> Zonder { get; } = new();
    public List<string> Waarschuwingen { get; } = new();
    /// <summary>Het aantal regels dat genegeerd is (dummy) en daardoor niet meedoet.</summary>
    public int Genegeerd { get; init; }
    public bool Overslaan { get; init; }
    public bool Geblokkeerd => Zonder.Count > 0 && !Overslaan;
    public bool IetsTeDoen => Samenstellingen.Any(s => s.Gewijzigd);
}

public static class InventorSamenstellingPlan
{
    private const double Marge = 0.0001;

    /// <summary>
    /// Het plan: per samenstelling wat erbij komt, weggaat, een ander aantal krijgt of gelijk blijft.
    /// <paramref name="bestaand"/> = alle regels die nu onder de betrokken artikelen staan (Inventor en handmatig).
    /// </summary>
    public static InvImpPlan Maak(IReadOnlyList<InvImpInvoer> regels, IReadOnlyList<InvImpBestaand> bestaand, bool overslaan)
    {
        var plan = new InvImpPlan { Overslaan = overslaan, Genegeerd = regels.Count(r => r.Genegeerd) };
        var nummers = regels.Select(r => r.Volgnummer).ToHashSet();
        var kinderen = regels.Where(r => r.Ouder is int o && o != r.Volgnummer && nummers.Contains(o))
                             .GroupBy(r => r.Ouder!.Value).ToDictionary(g => g.Key, g => g.ToList());
        var perOuder = bestaand.GroupBy(b => b.OuderId).ToDictionary(g => g.Key, g => g.ToList());
        var gehad = new Dictionary<int, string>();     // artikel van de samenstelling -> de inhoud, om een tweede plek te vergelijken

        foreach (var ouder in regels)
        {
            if (!kinderen.TryGetValue(ouder.Volgnummer, out var onder)) continue;
            // een genegeerde samenstelling (dummy) doet niet mee, met alles eronder
            if (ouder.Genegeerd) continue;
            if (ouder.ArtikelId is not int ouderId)
            {
                plan.Zonder.Add($"Samenstelling \"{ouder.Naam}\" heeft zelf geen artikel; de {onder.Count} onderdelen eronder kunnen nergens bij.");
                continue;
            }

            // gewenst: de directe onderdelen, per artikel opgeteld (twee parts kunnen via een alias hetzelfde artikel zijn)
            var gewenst = new Dictionary<int, (double Aantal, string Naam)>();
            foreach (var kind in onder)
            {
                // een dummy komt niet in de artikelsamenstelling en houdt de import niet tegen
                if (kind.Genegeerd) continue;
                if (kind.ArtikelId is not int kindId)
                {
                    // een samenstelling zonder artikel wordt hierboven al gemeld, met zijn onderdelen
                    if (!kinderen.ContainsKey(kind.Volgnummer)) plan.Zonder.Add($"\"{kind.Naam}\" (in {ouder.Naam}) heeft geen artikel.");
                    continue;
                }
                if (kindId == ouderId) { plan.Waarschuwingen.Add($"{ouder.Naam} bevat zichzelf als onderdeel; die regel is overgeslagen."); continue; }
                gewenst[kindId] = gewenst.TryGetValue(kindId, out var al) ? (al.Aantal + kind.Aantal, al.Naam) : (kind.Aantal, kind.Naam);
            }

            // dezelfde samenstelling op meer plekken in de boom: één keer verwerken
            var inhoud = string.Join(";", gewenst.OrderBy(x => x.Key).Select(x => $"{x.Key}x{x.Value.Aantal:0.####}"));
            if (gehad.TryGetValue(ouderId, out var eerder))
            {
                if (eerder != inhoud)
                    plan.Waarschuwingen.Add($"{ouder.Naam} staat meer dan eens in de boom met een andere inhoud; de eerste plek is gebruikt.");
                continue;
            }
            gehad[ouderId] = inhoud;

            var er = perOuder.GetValueOrDefault(ouderId) ?? new List<InvImpBestaand>();
            var handmatig = er.Where(b => !b.Inventor).Select(b => b.ArtikelId).ToHashSet();
            var s = new InvImpSamenstelling { ArtikelId = ouderId, Naam = ouder.Naam, Eerste = !er.Any(b => b.Inventor), Handmatig = er.Count(b => !b.Inventor) };

            var verwerkt = new HashSet<int>();
            foreach (var b in er.Where(b => b.Inventor).OrderBy(b => b.Id))
            {
                // een onderdeel dat niet meer in de export staat, of er dubbel in stond: weg
                if (!gewenst.TryGetValue(b.ArtikelId, out var g) || !verwerkt.Add(b.ArtikelId))
                    s.Regels.Add(new InvImpRegel(InvImpSoort.Weg, b.ArtikelId, b.Aantal, b.Aantal, b.Id, b.Naam, false));
                else if (Math.Abs(g.Aantal - b.Aantal) > Marge)
                    s.Regels.Add(new InvImpRegel(InvImpSoort.Aantal, b.ArtikelId, g.Aantal, b.Aantal, b.Id, g.Naam, handmatig.Contains(b.ArtikelId)));
                else
                    s.Regels.Add(new InvImpRegel(InvImpSoort.Gelijk, b.ArtikelId, g.Aantal, b.Aantal, b.Id, g.Naam, handmatig.Contains(b.ArtikelId)));
            }
            foreach (var (id, g) in gewenst.Where(x => !verwerkt.Contains(x.Key)))
                s.Regels.Add(new InvImpRegel(InvImpSoort.Nieuw, id, g.Aantal, null, null, g.Naam, handmatig.Contains(id)));

            foreach (var r in s.Regels.Where(r => r.OokHandmatig && r.Soort != InvImpSoort.Weg))
                plan.Waarschuwingen.Add($"{r.Naam} staat in {s.Naam} ook als handmatige regel: mogelijk dubbel.");
            plan.Samenstellingen.Add(s);
        }
        return plan;
    }
}
