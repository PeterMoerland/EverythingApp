namespace EverythingApp.Services;

/// <summary>
/// De stuklijst van een artikel (ArtikelSamenstelling) als regels voor de materiaallijst van een werkorder (wens Peter
/// 22-12-2026): uitgeklapt tot de losse onderdelen, met de aantallen vermenigvuldigd, maar stoppend bij een halffabricaat
/// (een producttype met een artikel, ProductNameExtra.ArtikelID): dat komt als één regel, zodat het uit voorraad
/// gereserveerd of door MPR gebouwd kan worden. Een onderdeel zonder eigen stuklijst (ook een gekocht deel) is één regel.
/// De regels gaan als import met bron STL op de lijst (MateriaalImport), per 1 stuk; de factor is het aantal.
/// </summary>
public static class StuklijstMateriaal
{
    public const string Bron = "STL";

    /// <summary>Wat er uit de stuklijst op de lijst komt, per 1 stuk van het artikel.</summary>
    /// <param name="Halffabricaten">Codes van de halffabricaten waar het uitklappen stopte.</param>
    public record Uitkomst(List<ImportBronRegel> Regels, List<string> Halffabricaten, bool Kringloop);

    public static Uitkomst Klap(SamenstellingKnoop wortel, IReadOnlySet<int> halffabricaten)
    {
        var regels = new List<ImportBronRegel>();
        var gestopt = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var kring = false;

        void Loop(SamenstellingKnoop ouder, double factor)
        {
            foreach (var k in ouder.Kinderen)
            {
                var aantal = factor * k.Aantal;
                if (aantal <= 0 || k.ArtikelId <= 0) continue;
                if (k.Kringloop) kring = true;
                var half = halffabricaten.Contains(k.ArtikelId);
                if (half) gestopt.Add(k.Code.Length > 0 ? k.Code : k.ArtikelId.ToString());
                if (k.Kinderen.Count > 0 && !half && !k.Kringloop) { Loop(k, aantal); continue; }
                regels.Add(new ImportBronRegel(k.Code.Length > 0 ? k.Code : k.ArtikelId.ToString(), k.Omschrijving, aantal,
                                               ouder.Code.Length > 0 ? ouder.Code : ouder.ArtikelId.ToString(), ouder.ArtikelId, k.ArtikelId));
            }
        }

        Loop(wortel, 1);
        return new Uitkomst(regels, gestopt.ToList(), kring);
    }
}
