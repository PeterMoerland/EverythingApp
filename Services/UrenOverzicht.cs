using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>Een werkorder van een project met wat erop geschreven is.</summary>
public record UrenOverzichtWerkorder(int Id, string Nummer, string Omschrijving, decimal Uren, int Regels);

/// <summary>Een geboekte regel. Start en Eind zijn leeg als er alleen uren zijn ingevuld.</summary>
public record UrenOverzichtRegel(int Id, int WerkorderId, string Order, DateTime Datum, TimeSpan? Start, TimeSpan? Eind, decimal Uren,
                                 decimal Km, int WerknemerId, string Naam, string Omschrijving, string Uurtype);

/// <summary>
/// Projecten ▸ Project uren overzicht (punt van Arjen, 18-12-2026): de geboekte uren van een project, per werkorder,
/// om bijvoorbeeld een urenoverzicht naar een klant te sturen. Het scherm "Uren overzicht" uit Access, een laag dieper.
/// Alleen lezen; geen bedragen. Regels die een rekenregel zelf maakte (GeneratedByRule) tellen niet mee, zoals op het
/// scherm Service. Klant en project kiezen gaat via <see cref="IServiceRepository"/>.
/// </summary>
public class UrenOverzicht
{
    private readonly string? _cs;

    public UrenOverzicht(IConfiguration config) => _cs = config.GetConnectionString("MDE");

    public bool Beschikbaar => !string.IsNullOrWhiteSpace(_cs) && !_cs!.Contains("REPLACE_");

    private const string Nummer = "CONCAT(COALESCE(p.`Projectnumber`, ''), '-', LPAD(COALESCE(w.`Werkbonnummer`, 0), 2, '0'))";

    /// <summary>De werkorders van het project waar uren of kilometers op staan, op nummer.</summary>
    public async Task<List<UrenOverzichtWerkorder>> WerkordersAsync(int projectId)
    {
        var lijst = new List<UrenOverzichtWerkorder>();
        if (!Beschikbaar) return lijst;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand(
            $"SELECT w.`Werkbon-id`, {Nummer}, COALESCE(w.`Werkbonomschrijving`, ''), COALESCE(SUM(u.`Uren`), 0), COUNT(u.`Uren-id`) " +
            "  FROM `Workorders` w JOIN `Projects` p ON p.`Project-Id` = w.`Project-id` " +
            "  JOIN `Uren` u ON u.`werkorder` = w.`Werkbon-id` AND COALESCE(u.`GeneratedByRule`, 0) = 0 " +
            " WHERE w.`Project-id` = @p " +
            " GROUP BY w.`Werkbon-id`, p.`Projectnumber`, w.`Werkbonnummer`, w.`Werkbonomschrijving` " +
            " ORDER BY w.`Werkbonnummer`, w.`Werkbon-id`", cn);
        cmd.Parameters.AddWithValue("@p", projectId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            lijst.Add(new UrenOverzichtWerkorder(r.GetInt32(0), r.GetString(1), r.GetString(2).Trim(),
                                                 Convert.ToDecimal(r.GetValue(3)), Convert.ToInt32(r.GetValue(4))));
        return lijst;
    }

    /// <summary>Alle regels van het project (hooguit 20.000), op werkorder en datum. Filteren doet het scherm.</summary>
    public async Task<List<UrenOverzichtRegel>> RegelsAsync(int projectId)
    {
        var lijst = new List<UrenOverzichtRegel>();
        if (!Beschikbaar) return lijst;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand(
            $"SELECT u.`Uren-id`, w.`Werkbon-id`, {Nummer}, u.`StartDatum`, u.`StartTijd`, u.`Eindtijd`, COALESCE(u.`Uren`, 0), " +
            "       COALESCE(u.`Kilometers`, 0), u.`Werknemer-id`, COALESCE(n.`NaamVoluit`, CONCAT('#', u.`Werknemer-id`)), " +
            "       COALESCE(u.`Omschrijving`, ''), COALESCE(t.`Tariefsoort`, '') " +
            "  FROM `Uren` u JOIN `Workorders` w ON w.`Werkbon-id` = u.`werkorder` " +
            "  JOIN `Projects` p ON p.`Project-Id` = w.`Project-id` " +
            "  LEFT JOIN `Werknemers` n ON n.`Werknemer-id` = u.`Werknemer-id` " +
            "  LEFT JOIN `Tariefsoort` t ON t.`Tariefsoort-id` = u.`Tariefsoort-id` " +
            " WHERE w.`Project-id` = @p AND COALESCE(u.`GeneratedByRule`, 0) = 0 " +
            " ORDER BY w.`Werkbonnummer`, w.`Werkbon-id`, u.`StartDatum`, u.`StartTijd`, u.`Uren-id` LIMIT 20000", cn);
        cmd.Parameters.AddWithValue("@p", projectId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            lijst.Add(new UrenOverzichtRegel(r.GetInt32(0), r.GetInt32(1), r.GetString(2), Convert.ToDateTime(r.GetValue(3)).Date,
                                             Tijd(r.GetValue(4)), Tijd(r.GetValue(5)), Convert.ToDecimal(r.GetValue(6)),
                                             Convert.ToDecimal(r.GetValue(7)), Convert.ToInt32(r.GetValue(8)), r.GetString(9).Trim(),
                                             r.GetString(10).Trim(), r.GetString(11).Trim()));
        return lijst;
    }

    /// <summary>De tijd uit een TIME- of DATETIME-kolom; leeg (of 00:00 zonder betekenis bij een datum-tijd) = geen tijd.</summary>
    private static TimeSpan? Tijd(object waarde) => waarde switch
    {
        TimeSpan t => t,
        DateTime d => d.TimeOfDay,
        _ => null,
    };
}
