using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>Wie de kerstman op een dag gevonden heeft, en wanneer.</summary>
public record KerstVondst(int WerknemerId, string Naam, DateTime Op);

/// <summary>
/// De verstopte kerstman (idee van Peter, 2-12-2026): van 1 december tot en met 1 januari zit er elke dag op een andere
/// pagina van de app een klein kerstmannetje. Wie hem aanklikt, staat die dag op het lijstje.
/// Welke pagina en welke plek volgen uit de datum (voor iedereen gelijk, geen toeval per gebruiker). De vondsten staan in
/// de tabel <c>KerstVondsten</c> (KerstVondsten_MariaDB.sql); zonder die tabel, of met <c>Kerst:Geheugen</c>, alleen in
/// het geheugen van de app (weg na een herstart). Het scherm is Components/KerstmanSpel.razor.
/// </summary>
public class Kerstman
{
    /// <summary>Pagina's waar iedereen bij kan (het hoofdmenu), in een vaste, door elkaar gezette volgorde. De kerstman
    /// loopt deze lijst af, een pagina per dag, zodat hij nooit twee dagen op dezelfde pagina zit.</summary>
    private static readonly string[] Paginas =
    {
        "module/bestellingen", "wiki", "activityboard", "module/relaties", "planbord", "module/producten", "nieuw",
        "module/artikelen", "service", "module/projecten", "module/voorraad", "", "module/werknemers",
    };

    /// <summary>Het aantal plekken op het scherm waar hij kan zitten (km-plek0 … in app.css).</summary>
    public const int Plekken = 6;

    private readonly string? _cs;
    private readonly bool _geheugen;
    private readonly SemaphoreSlim _slot = new(1, 1);
    private readonly List<(DateTime Dag, KerstVondst V)> _mem = new();
    private bool? _tabel;
    private DateTime _dag;                      // de dag waarvan _vandaag de vondsten heeft
    private List<KerstVondst> _vandaag = new();
    private bool _geladen;

    /// <summary>Iemand heeft hem gevonden: de schermen die open staan werken het tellertje bij.</summary>
    public event Action? Gewijzigd;

    public Kerstman(IConfiguration config)
    {
        _cs = config.GetConnectionString("MDE");
        _geheugen = config.GetValue<bool>("Kerst:Geheugen");
    }

    public bool Geheugen => _geheugen;
    private bool Live => !_geheugen && !string.IsNullOrWhiteSpace(_cs) && !_cs!.Contains("REPLACE_");

    /// <summary>Kersttijd in de app: 1 december tot en met 1 januari.</summary>
    public static bool InSeizoen(DateTime dag) => dag.Month == 12 || (dag.Month == 1 && dag.Day == 1);

    /// <summary>De eerste dag van het seizoen waar deze dag in valt (1 december).</summary>
    public static DateTime Begin(DateTime dag) => new(dag.Month == 1 ? dag.Year - 1 : dag.Year, 12, 1);

    private static int Nummer(DateTime dag) => (dag.Date - Begin(dag)).Days + dag.Year * 5;

    /// <summary>De pagina waar hij op deze dag zit, zoals het adres zonder vraagteken ("" = de startpagina).</summary>
    public static string PaginaVan(DateTime dag) => Paginas[Nummer(dag) % Paginas.Length];

    /// <summary>De plek op het scherm op deze dag (0 … Plekken-1).</summary>
    public static int PlekVan(DateTime dag) => (Nummer(dag) * 5 + 2) % Plekken;

    private async Task<bool> TabelAsync()
    {
        if (!Live) return false;
        if (_tabel is { } t) return t;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'KerstVondsten'", cn);
        var er = Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        if (er) _tabel = true;       // "nee" niet onthouden: het script kan later gedraaid worden
        return er;
    }

    /// <summary>De vondsten van vandaag, in de volgorde waarin hij gevonden is.</summary>
    public async Task<IReadOnlyList<KerstVondst>> VandaagAsync()
    {
        var dag = DateTime.Today;
        await _slot.WaitAsync();
        try
        {
            if (!_geladen || _dag != dag)
            {
                var lijst = new List<KerstVondst>();
                if (await TabelAsync())
                {
                    await using var cn = new MySqlConnection(_cs);
                    await cn.OpenAsync();
                    await using var cmd = new MySqlCommand("SELECT `WerknemerID`, `Naam`, `Op` FROM `KerstVondsten` WHERE `Dag` = @d ORDER BY `Op`", cn);
                    cmd.Parameters.AddWithValue("@d", dag);
                    await using var r = await cmd.ExecuteReaderAsync();
                    while (await r.ReadAsync()) lijst.Add(new KerstVondst(r.GetInt32(0), r.GetString(1), r.GetDateTime(2)));
                }
                else lijst.AddRange(_mem.Where(m => m.Dag == dag).Select(m => m.V).OrderBy(v => v.Op));
                _vandaag = lijst; _dag = dag; _geladen = true;
            }
            return _vandaag.ToList();
        }
        finally { _slot.Release(); }
    }

    /// <summary>Deze werknemer heeft hem vandaag gevonden. Geeft zijn plaats terug (1 = de eerste); een tweede klik telt niet.</summary>
    public async Task<int> GevondenAsync(int werknemerId, string naam)
    {
        await VandaagAsync();
        var dag = DateTime.Today;
        var nieuw = false;
        int plaats;
        await _slot.WaitAsync();
        try
        {
            plaats = _vandaag.FindIndex(v => v.WerknemerId == werknemerId) + 1;
            if (plaats == 0)
            {
                var v = new KerstVondst(werknemerId, naam.Length > 100 ? naam[..100] : naam, DateTime.Now);
                if (await TabelAsync())
                {
                    await using var cn = new MySqlConnection(_cs);
                    await cn.OpenAsync();
                    await using var cmd = new MySqlCommand("INSERT IGNORE INTO `KerstVondsten` (`Dag`, `WerknemerID`, `Naam`, `Op`) VALUES (@d, @w, @n, @o)", cn);
                    cmd.Parameters.AddWithValue("@d", dag);
                    cmd.Parameters.AddWithValue("@w", v.WerknemerId);
                    cmd.Parameters.AddWithValue("@n", v.Naam);
                    cmd.Parameters.AddWithValue("@o", v.Op);
                    await cmd.ExecuteNonQueryAsync();
                }
                else _mem.Add((dag, v));
                _vandaag.Add(v);
                plaats = _vandaag.Count;
                nieuw = true;
            }
        }
        finally { _slot.Release(); }
        if (nieuw) Gewijzigd?.Invoke();
        return plaats;
    }

    /// <summary>De stand van dit seizoen: per persoon op hoeveel dagen hij gevonden is en hoe vaak als eerste; de meeste dagen bovenaan.</summary>
    public async Task<List<(string Naam, int Dagen, int Eerste)>> StandAsync()
    {
        var begin = Begin(DateTime.Today);
        var alles = new List<(DateTime Dag, KerstVondst V)>();
        if (await TabelAsync())
        {
            await using var cn = new MySqlConnection(_cs);
            await cn.OpenAsync();
            await using var cmd = new MySqlCommand("SELECT `Dag`, `WerknemerID`, `Naam`, `Op` FROM `KerstVondsten` WHERE `Dag` >= @b ORDER BY `Op`", cn);
            cmd.Parameters.AddWithValue("@b", begin);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) alles.Add((r.GetDateTime(0).Date, new KerstVondst(r.GetInt32(1), r.GetString(2), r.GetDateTime(3))));
        }
        else
        {
            await _slot.WaitAsync();
            try { alles.AddRange(_mem.Where(m => m.Dag >= begin)); }
            finally { _slot.Release(); }
        }
        var eersten = alles.GroupBy(a => a.Dag).Select(g => g.OrderBy(a => a.V.Op).First().V.WerknemerId).ToList();
        return alles.GroupBy(a => a.V.WerknemerId)
            .Select(g => (Naam: g.OrderByDescending(a => a.V.Op).First().V.Naam, Dagen: g.Select(a => a.Dag).Distinct().Count(), Eerste: eersten.Count(e => e == g.Key)))
            .OrderByDescending(x => x.Dagen).ThenByDescending(x => x.Eerste).ThenBy(x => x.Naam).ToList();
    }
}
