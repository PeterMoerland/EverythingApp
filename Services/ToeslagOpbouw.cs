using System.Globalization;
using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>
/// De toeslag van inkoop naar verkoop en waaruit hij bestaat (verzoek van Peter, 9-12-2026):
/// overhead en marge, gestapeld. Verkoop = inkoop × (1 + overhead/100) × (1 + marge/100);
/// met overhead 22 % en marge 30 % is de toeslag samen 58,6 %.
/// <para>
/// De percentages staan in General_settings (OverheadPercentage, MargePercentage; script
/// ToeslagOverheadMarge_MariaDB.sql). De uitkomst staat daarnaast in de oude kolom
/// ToeslagInkoopVerkoop, zodat Access en alles wat die kolom leest hetzelfde rekent. Zolang de
/// nieuwe kolommen er niet zijn of leeg zijn, geldt ToeslagInkoopVerkoop zoals altijd.
/// </para>
/// </summary>
public sealed record ToeslagOpbouw(decimal? Overhead, decimal? Marge, decimal Totaal)
{
    public const string KolomOverhead = "OverheadPercentage";
    public const string KolomMarge = "MargePercentage";
    public const string KolomToeslag = "ToeslagInkoopVerkoop";

    private static readonly CultureInfo Nl = new("nl-NL");

    /// <summary>Overhead en marge zijn allebei ingevuld; anders geldt alleen het totaal.</summary>
    public bool Gesplitst => Overhead is not null && Marge is not null;

    /// <summary>De toeslag in procenten uit overhead en marge, gestapeld (afgerond op 3 decimalen, zoals de kolom).</summary>
    public static decimal Bereken(decimal overhead, decimal marge)
        => Math.Round(((1 + overhead / 100m) * (1 + marge / 100m) - 1) * 100m, 3);

    /// <summary>Verkoopprijs bij deze toeslag, op centen.</summary>
    public decimal Verkoop(decimal inkoop) => Math.Round(inkoop * (1 + Totaal / 100m), 2);

    public static string Procent(decimal waarde) => waarde.ToString("0.##", Nl) + " %";

    /// <summary>"58,6 % (overhead 22 % en marge 30 %)", of alleen "43 %" zonder opbouw.</summary>
    public string Tekst
        => Gesplitst ? $"{Procent(Totaal)} (overhead {Procent(Overhead!.Value)} en marge {Procent(Marge!.Value)})"
                     : Procent(Totaal);

    /// <summary>Uit de velden van General_settings (kolomnaam → waarde).</summary>
    public static ToeslagOpbouw Uit(IReadOnlyDictionary<string, object?> velden)
    {
        var overhead = Getal(velden, KolomOverhead);
        var marge = Getal(velden, KolomMarge);
        if (overhead is not null && marge is not null)
            return new ToeslagOpbouw(overhead, marge, Bereken(overhead.Value, marge.Value));
        return new ToeslagOpbouw(overhead, marge, Getal(velden, KolomToeslag) ?? 0);
    }

    /// <summary>Leest de ene regel van General_settings; ontbrekende kolommen tellen als leeg.</summary>
    public static async Task<ToeslagOpbouw> LeesAsync(MySqlConnection cn)
    {
        var velden = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        await using var cmd = new MySqlCommand("SELECT * FROM `General_settings` ORDER BY `SettingsID` LIMIT 1", cn);
        await using var r = await cmd.ExecuteReaderAsync();
        if (await r.ReadAsync())
            for (var i = 0; i < r.FieldCount; i++)
                velden[r.GetName(i)] = r.IsDBNull(i) ? null : r.GetValue(i);
        return Uit(velden);
    }

    private static decimal? Getal(IReadOnlyDictionary<string, object?> velden, string kolom)
    {
        if (!velden.TryGetValue(kolom, out var v) || v is null) return null;
        try { return Convert.ToDecimal(v, CultureInfo.InvariantCulture); }
        catch { return Bedragen.Lees(v.ToString() ?? ""); }
    }
}
