namespace EverythingApp.Services;

// ============================================================================
//  Onderdelen uit een Inventor-export negeren (wens gebruiker 1-12-2026): het rekenwerk, zonder database.
//
//  Een genegeerd onderdeel ("dummy") is niet rood in de Inventor-boom en komt niet in de artikelsamenstelling.
//  De sleutel is het bestand uit Inventor (InventorReference = GUID + bestandsnaam), niet de regel van een export:
//  zo geldt het ook voor elke volgende export. De GUID alleen is niet genoeg, want een kopie van een part houdt de
//  GUID van het origineel. Een regel zonder bestand (virtuele component, of een export van voor 30-11-2026) wordt
//  op zijn naam genegeerd.
//
//  Negeren geldt onder één samenstelling (OuderReferentie) of overal (OuderReferentie leeg). Een genegeerde
//  samenstelling neemt alles eronder mee. De samenstelling van de export zelf wordt nooit genegeerd.
// ============================================================================

/// <summary>
/// Een regel uit de tabel InventorNegeer. <see cref="OuderReferentie"/> leeg = overal; <see cref="Referentie"/> leeg =
/// op naam (<see cref="Partnummer"/>), voor een regel zonder bestand.
/// </summary>
public record InventorNegeerRegel(int Id, string OuderReferentie, string Referentie, string Partnummer, string Reden, string Door, DateTime? Op);

public static class InventorNegeren
{
    /// <summary>Geldt deze negeer-regel voor een onderdeel met dit bestand en deze naam, onder deze samenstelling?</summary>
    public static bool Past(InventorNegeerRegel n, string referentie, string partnummer, string ouderReferentie)
    {
        referentie ??= ""; partnummer ??= ""; ouderReferentie ??= "";
        var onderdeel = n.Referentie.Length > 0
            ? string.Equals(n.Referentie, referentie, StringComparison.OrdinalIgnoreCase)
            // op naam geldt alleen voor een regel die zelf geen bestand heeft
            : referentie.Length == 0 && n.Partnummer.Length > 0 && string.Equals(n.Partnummer, partnummer, StringComparison.OrdinalIgnoreCase);
        if (!onderdeel) return false;
        return n.OuderReferentie.Length == 0
            || (ouderReferentie.Length > 0 && string.Equals(n.OuderReferentie, ouderReferentie, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Zet bij elke regel van een export of hij genegeerd is: zelf (<see cref="InventorRegel.Negeer"/>) of doordat hij
    /// onder een genegeerde samenstelling hangt (<see cref="InventorRegel.DummyVia"/>). De volgorde blijft gelijk.
    /// Staan er twee regels voor hetzelfde onderdeel, dan gaat de regel voor deze samenstelling voor op "overal".
    /// </summary>
    public static List<InventorRegel> Bepaal(IReadOnlyList<InventorRegel> regels, IReadOnlyList<InventorNegeerRegel> negeer)
    {
        if (negeer.Count == 0) return regels.ToList();

        var opNummer = new Dictionary<int, InventorRegel>();
        foreach (var r in regels) opNummer.TryAdd(r.Volgnummer, r);

        var klaar = new Dictionary<int, InventorRegel>();       // volgnummer -> de regel met zijn stand

        InventorRegel Zet(InventorRegel r, int diepte)
        {
            // de regel erboven eerst; die is er bijna altijd al, want ouders staan voor hun kinderen
            InventorRegel? ouder = null;
            if (r.Ouder is int o && o != r.Volgnummer && diepte < 60 && opNummer.TryGetValue(o, out var ruw))
            {
                if (!klaar.TryGetValue(o, out ouder)) klaar[o] = ouder = Zet(ruw, diepte + 1);
            }
            // zonder regel erboven is dit de samenstelling van de export zelf: die telt altijd mee
            if (ouder is null) return r with { Negeer = null, DummyVia = null };

            var eigen = negeer.Where(n => Past(n, r.Referentie, r.Partnummer, ouder.Referentie))
                              .OrderByDescending(n => n.OuderReferentie.Length > 0).ThenBy(n => n.Id)
                              .FirstOrDefault();
            var via = ouder.Negeer is not null ? Naam(ouder) : ouder.DummyVia;
            return r with { Negeer = eigen, DummyVia = via };
        }

        var uit = new List<InventorRegel>(regels.Count);
        foreach (var r in regels)
        {
            // twee regels met hetzelfde volgnummer hoort niet, maar dan krijgt elk zijn eigen stand
            var eerste = ReferenceEquals(opNummer[r.Volgnummer], r);
            if (eerste && klaar.TryGetValue(r.Volgnummer, out var al)) { uit.Add(al); continue; }
            var gezet = Zet(r, 0);
            if (eerste) klaar[r.Volgnummer] = gezet;
            uit.Add(gezet);
        }
        return uit;
    }

    private static string Naam(InventorRegel r)
        => r.Partnummer.Length > 0 ? r.Partnummer : r.ArtikelCode.Length > 0 ? r.ArtikelCode
         : r.ArtikelId is int a ? "artikel " + a : "(zonder naam)";
}
