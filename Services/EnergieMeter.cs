using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>De tellerstanden van de slimme meter op één moment. kWh en m3; <see cref="Vermogen"/> in W, negatief = teruglevering.</summary>
public record EnergieStand(DateTime Tijd, double AfnameT1, double AfnameT2, double TerugT1, double TerugT2, double? Gas, int Vermogen);

/// <summary>De laatste uitlezing: de standen plus wat alleen op dit moment geldt (per fase, spanning, welk tarief loopt).</summary>
public record EnergieNu(EnergieStand Stand, int[] Fase, double[] Spanning, int Tarief);

/// <summary>De prijzen vanaf een datum: euro per kWh (afname en teruglevering, tarief 1 = dal, 2 = normaal) en per m3 gas.</summary>
public record EnergieTarief(int Id, DateTime Vanaf, double StroomT1, double StroomT2, double TerugT1, double TerugT2, double Gas);

/// <summary>Het verbruik in één vak van de grafiek (een uur, dag of maand). Kosten = null als er voor die tijd geen tarief is.</summary>
public record EnergieBlok(DateTime Van, DateTime Tot, double AfnameT1, double AfnameT2, double TerugT1, double TerugT2, double Gas, double? Kosten, bool Gemeten)
{
    public double Afname => AfnameT1 + AfnameT2;
    public double Terug => TerugT1 + TerugT2;
}

/// <summary>
/// Energie (Gebouwbeheer ▸ Energie, <c>/gebouw/energie</c>; wens gebruiker 28-11-2026): leest de slimme meter uit via de
/// Xemex Smart A1/P1 Connect op het netwerk en bewaart elke vijf minuten de tellerstanden (Energie_MariaDB.sql).
///
/// Uitlezen: <c>GET https://adres/api/v1/telegram</c> geeft het hele P1-telegram (handleiding V1.8, hoofdstuk 5.2).
/// Inloggen met het wachtwoord van het etiket op de module, via <c>POST /api/v1/login</c> (zie <see cref="Module"/>). Bewust niet over
/// Modbus: daar staan alleen het totaal van afname en teruglevering in, geen gas en geen tarief 1 en 2.
///
/// Instellingen (<c>Energie</c> in appsettings): Adres, Wachtwoord, Seconden (hoe vaak lezen, standaard 10),
/// OpslaanMinuten (standaard 5). Met <c>Energie:Geheugen</c> draait een nagemaakte meter met een jaar historie in het
/// geheugen (lokaal testen): er wordt dan niets gelezen en niets geschreven.
/// </summary>
public class EnergieMeter : BackgroundService
{
    private readonly string? _cs;
    private readonly bool _geheugen;
    private readonly string _adres, _gebruiker, _wachtwoord;
    private readonly int _seconden, _opslaanMinuten;
    private readonly IHttpClientFactory _http;
    private readonly ILogger<EnergieMeter> _log;
    private bool _tabel;
    private DateTime _volgendeOpslag = DateTime.MinValue;

    private readonly object _slot = new();
    private List<EnergieStand> _proef = new();                  // de nagemaakte historie, op tijd
    private readonly List<EnergieTarief> _proefTarieven = new();
    private (DateTime Tot, List<EnergieTarief> Lijst)? _tarieven;

    public EnergieMeter(IConfiguration config, IHttpClientFactory http, ILogger<EnergieMeter> log)
    {
        _cs = config.GetConnectionString("MDE");
        _geheugen = config.GetValue<bool>("Energie:Geheugen");
        _adres = (config["Energie:Adres"] ?? "").Trim();
        _gebruiker = config["Energie:Gebruiker"] is { Length: > 0 } g ? g : "user";
        _wachtwoord = config["Energie:Wachtwoord"] ?? "";
        _seconden = Math.Clamp(config.GetValue("Energie:Seconden", 10), 2, 300);
        _opslaanMinuten = Math.Clamp(config.GetValue("Energie:OpslaanMinuten", 5), 1, 60);
        _http = http;
        _log = log;
        if (_geheugen)
        {
            MaakProef();
            _proefTarieven.Add(new(1, new DateTime(DateTime.Today.Year - 1, 1, 1), 0.21, 0.24, 0.07, 0.09, 1.25));
        }
    }

    private bool Live => !_geheugen && !string.IsNullOrWhiteSpace(_cs) && !_cs!.Contains("REPLACE_");

    /// <summary>Is er een meter ingesteld (of draait de proefstand)?</summary>
    public bool Ingesteld => _geheugen || _adres.Length > 0;
    public bool Proef => _geheugen;
    /// <summary>De laatste uitlezing; null zolang er nog niets gelezen is.</summary>
    public EnergieNu? Nu { get; private set; }
    /// <summary>Waarom het lezen of bewaren niet lukt; leeg = in orde.</summary>
    public string Fout { get; private set; } = "";
    /// <summary>Er is een nieuwe uitlezing.</summary>
    public event Action? Gewijzigd;

    // ------------------------------------------------------------------ de lus: lezen en bewaren

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        if (!Ingesteld) return;
        while (!stop.IsCancellationRequested)
        {
            try
            {
                if (_geheugen) LeesProef();
                else await LeesMeterAsync(stop);
                try { Gewijzigd?.Invoke(); } catch { /* een scherm dat net sluit mag het lezen niet stoppen */ }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                var tekst = "De energiemeter is niet te lezen: " + ex.GetBaseException().Message;
                if (tekst != Fout) _log.LogWarning(ex, "Energie: lezen mislukt");
                Fout = tekst;
            }
            try { await Task.Delay(TimeSpan.FromSeconds(_geheugen ? 5 : _seconden), stop); } catch (OperationCanceledException) { break; }
        }
    }

    /// <summary>
    /// De verbinding met de module. Gezien op 30-11-2026 (module op 172.16.7.100): over http geeft elke vraag alleen een
    /// pagina die naar https verwijst; de API staat op https met een certificaat dat de module zelf heeft gemaakt, en de
    /// webpagina logt in met POST /api/v1/login ({"password": ...}, antwoord 204) waarna de sessie in een cookie staat.
    /// Daarom een eigen client die de cookie bewaart en voor dit ene apparaat het certificaat niet controleert.
    /// </summary>
    private HttpClient? _module;

    private HttpClient Module() => _module ??= new HttpClient(new HttpClientHandler
    {
        UseCookies = true,
        CookieContainer = new System.Net.CookieContainer(),
        AllowAutoRedirect = false,
        // alleen voor de module op het eigen netwerk: zijn certificaat is zelf ondertekend en staat op zijn .local-naam
        ServerCertificateCustomValidationCallback = (_, _, _, _) => true,
    }) { Timeout = TimeSpan.FromSeconds(8) };

    private HttpRequestMessage TelegramVraag(string basis)
    {
        var vraag = new HttpRequestMessage(HttpMethod.Get, basis + "/api/v1/telegram");
        // ook de inlog uit de handleiding (V1.8: user met het wachtwoord van het etiket) meegeven, voor een module die dat nog wil
        vraag.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(_gebruiker + ":" + _wachtwoord)));
        return vraag;
    }

    private async Task LeesMeterAsync(CancellationToken stop)
    {
        // zonder http:// of https:// ervoor: https
        var basis = _adres.Contains("://") ? _adres.TrimEnd('/') : "https://" + _adres.TrimEnd('/');
        var client = Module();
        string tekst;
        using (var vraag = TelegramVraag(basis))
        {
            var antwoord = await client.SendAsync(vraag, stop);
            if ((int)antwoord.StatusCode == 401)
            {
                // nog niet ingelogd, of de sessie is verlopen: inloggen zoals de webpagina van de module en opnieuw vragen
                antwoord.Dispose();
                if (_wachtwoord.Length == 0) throw new InvalidOperationException("het wachtwoord van de module is niet ingevuld (Energie:Wachtwoord in appsettings.json)");
                using var inlog = new HttpRequestMessage(HttpMethod.Post, basis + "/api/v1/login")
                { Content = new StringContent(System.Text.Json.JsonSerializer.Serialize(new { password = _wachtwoord }), Encoding.UTF8, "application/json") };
                using (var ingelogd = await client.SendAsync(inlog, stop))
                    if (!ingelogd.IsSuccessStatusCode)
                        throw new InvalidOperationException($"inloggen op de module lukt niet (antwoord {(int)ingelogd.StatusCode}); klopt het wachtwoord in Energie:Wachtwoord?");
                using var opnieuw = TelegramVraag(basis);
                antwoord = await client.SendAsync(opnieuw, stop);
            }
            using (antwoord)
            {
                if (!antwoord.IsSuccessStatusCode)
                    throw new InvalidOperationException($"de module antwoordt met {(int)antwoord.StatusCode}" + ((int)antwoord.StatusCode == 401 ? " (ook na het inloggen)" : ""));
                tekst = await antwoord.Content.ReadAsStringAsync(stop);
            }
        }
        if (tekst.Contains("<html", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("de module geeft een webpagina in plaats van het telegram" + (basis.StartsWith("http://") ? "; gebruik https in Energie:Adres" : ""));
        var nu = Lees(tekst, DateTime.Now) ?? throw new InvalidOperationException("in het antwoord van de module staat geen P1-telegram met tellerstanden" +
                 (tekst.Trim().Length == 0 ? " (het antwoord is leeg: is de P1-kabel van de meter aangesloten?)" : $" (begin van het antwoord: {Begin(tekst)})"));
        Nu = nu;
        Fout = "";
        if (DateTime.Now >= _volgendeOpslag)
        {
            var n = DateTime.Now;
            _volgendeOpslag = new DateTime(n.Year, n.Month, n.Day, n.Hour, n.Minute / _opslaanMinuten * _opslaanMinuten, 0).AddMinutes(_opslaanMinuten);
            try { await BewaarAsync(nu.Stand); }
            catch (Exception ex) { _log.LogWarning(ex, "Energie: stand bewaren mislukt"); Fout = "De meterstand kon niet bewaard worden: " + ex.GetBaseException().Message; }
        }
    }

    /// <summary>De eerste tekens van een antwoord dat niet te lezen is, voor de melding (zonder regeleinden).</summary>
    private static string Begin(string tekst)
    {
        var kort = Regex.Replace(tekst.Trim(), @"\s+", " ");
        return kort.Length <= 120 ? kort : kort[..120] + "…";
    }

    // ------------------------------------------------------------------ het P1-telegram lezen

    private static readonly Regex Regel = new(@"(\d-\d:\d{1,2}\.\d{1,2}\.\d{1,3})\(([^()]*)\)(?:\(([^()]*)\))?", RegexOptions.Compiled);

    private static double? Getal(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var ster = s.IndexOf('*');
        if (ster >= 0) s = s[..ster];
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;
    }

    /// <summary>
    /// De waarden uit een P1-telegram (DSMR 4.2 of SMR 5). De module mag het telegram ook in JSON verpakken: er wordt
    /// alleen naar de OBIS-regels gezocht. Null = er staan geen tellerstanden in.
    /// </summary>
    public static EnergieNu? Lees(string telegram, DateTime nu)
    {
        var w = new Dictionary<string, double>();
        double? gas = null;
        foreach (Match m in Regel.Matches(telegram ?? ""))
        {
            var code = m.Groups[1].Value;
            // de gasmeter: 0-n:24.2.1(tijd)(stand*m3), n = het kanaal (1 tot 4)
            if (code.StartsWith("0-") && code.EndsWith(":24.2.1")) { if (m.Groups[3].Success && Getal(m.Groups[3].Value) is { } g && m.Groups[3].Value.Contains("m3")) gas = g; continue; }
            if (Getal(m.Groups[2].Value) is { } v) w[code] = v;
        }
        if (!w.ContainsKey("1-0:1.8.1") && !w.ContainsKey("1-0:1.8.2")) return null;
        double W(string code) => w.GetValueOrDefault(code);
        int Watt(string af, string terug) => (int)Math.Round((W(af) - W(terug)) * 1000);
        var stand = new EnergieStand(nu, W("1-0:1.8.1"), W("1-0:1.8.2"), W("1-0:2.8.1"), W("1-0:2.8.2"), gas, Watt("1-0:1.7.0", "1-0:2.7.0"));
        return new EnergieNu(stand,
            new[] { Watt("1-0:21.7.0", "1-0:22.7.0"), Watt("1-0:41.7.0", "1-0:42.7.0"), Watt("1-0:61.7.0", "1-0:62.7.0") },
            new[] { W("1-0:32.7.0"), W("1-0:52.7.0"), W("1-0:72.7.0") },
            (int)W("0-0:96.14.0"));
    }

    // ------------------------------------------------------------------ bewaren en lezen van de standen

    /// <summary>Staan de tabellen er (Energie_MariaDB.sql gedraaid)? In de proefstand altijd ja.</summary>
    public async Task<bool> AanwezigAsync()
    {
        if (_geheugen) return true;
        if (_tabel || !Live) return _tabel;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME IN ('EnergieStanden', 'EnergieTarieven')", cn);
        return _tabel = Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 2;
    }

    private async Task BewaarAsync(EnergieStand s)
    {
        if (!await AanwezigAsync()) return;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand(
            "INSERT IGNORE INTO `EnergieStanden` (`Tijd`, `AfnameT1`, `AfnameT2`, `TerugT1`, `TerugT2`, `Gas`, `Vermogen`) VALUES (@t, @a1, @a2, @t1, @t2, @g, @w)", cn);
        cmd.Parameters.AddWithValue("@t", new DateTime(s.Tijd.Year, s.Tijd.Month, s.Tijd.Day, s.Tijd.Hour, s.Tijd.Minute, s.Tijd.Second));
        cmd.Parameters.AddWithValue("@a1", s.AfnameT1); cmd.Parameters.AddWithValue("@a2", s.AfnameT2);
        cmd.Parameters.AddWithValue("@t1", s.TerugT1); cmd.Parameters.AddWithValue("@t2", s.TerugT2);
        cmd.Parameters.AddWithValue("@g", (object?)s.Gas ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@w", s.Vermogen);
        await cmd.ExecuteNonQueryAsync();
    }

    private static EnergieStand Stand(MySqlDataReader r) =>
        new(r.GetDateTime(0), Convert.ToDouble(r.GetValue(1)), Convert.ToDouble(r.GetValue(2)), Convert.ToDouble(r.GetValue(3)),
            Convert.ToDouble(r.GetValue(4)), r.IsDBNull(5) ? null : Convert.ToDouble(r.GetValue(5)), r.GetInt32(6));

    /// <summary>De eerste bewaarde stand op of na dit moment; null = er is er geen.</summary>
    private async Task<EnergieStand?> EersteVanafAsync(MySqlConnection? cn, DateTime moment)
    {
        if (_geheugen)
            lock (_slot)
            {
                int laag = 0, hoog = _proef.Count;
                while (laag < hoog) { var mid = (laag + hoog) / 2; if (_proef[mid].Tijd < moment) laag = mid + 1; else hoog = mid; }
                return laag < _proef.Count ? _proef[laag] : null;
            }
        await using var cmd = new MySqlCommand(
            "SELECT `Tijd`, `AfnameT1`, `AfnameT2`, `TerugT1`, `TerugT2`, `Gas`, `Vermogen` FROM `EnergieStanden` WHERE `Tijd` >= @t ORDER BY `Tijd` LIMIT 1", cn);
        cmd.Parameters.AddWithValue("@t", moment);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? Stand(r) : null;
    }

    /// <summary>
    /// Het verbruik in <paramref name="aantal"/> vakken vanaf <paramref name="van"/>; <paramref name="stap"/> = "uur",
    /// "dag" of "maand". Per vak het verschil tussen de stand aan het begin en aan het eind. Het vak dat nog loopt telt
    /// tot de laatste uitlezing; een vak in de toekomst of zonder standen is leeg (<see cref="EnergieBlok.Gemeten"/> false).
    /// </summary>
    public async Task<List<EnergieBlok>> BlokkenAsync(DateTime van, string stap, int aantal)
    {
        var blokken = new List<EnergieBlok>();
        if (!await AanwezigAsync()) return blokken;
        DateTime Grens(int i) => stap == "uur" ? van.AddHours(i) : stap == "maand" ? van.AddMonths(i) : van.AddDays(i);
        var tarieven = await TarievenAsync();
        var nu = Nu?.Stand;
        MySqlConnection? cn = null;
        try
        {
            if (!_geheugen) { cn = new MySqlConnection(_cs); await cn.OpenAsync(); }
            var standen = new EnergieStand?[aantal + 1];
            for (var i = 0; i <= aantal; i++)
            {
                var g = Grens(i);
                // een grens in de toekomst: de laatste uitlezing telt als het (voorlopige) einde van het lopende vak
                standen[i] = g > DateTime.Now ? (i > 0 && Grens(i - 1) <= DateTime.Now ? nu : null) : await EersteVanafAsync(cn, g) ?? nu;
            }
            for (var i = 0; i < aantal; i++)
            {
                EnergieStand? a = standen[i], b = standen[i + 1];
                if (a is null || b is null || b.Tijd <= a.Tijd) { blokken.Add(new(Grens(i), Grens(i + 1), 0, 0, 0, 0, 0, null, false)); continue; }
                double Plus(double x) => x > 0 ? x : 0;        // een meter die vervangen is begint opnieuw: geen negatief verbruik
                double a1 = Plus(b.AfnameT1 - a.AfnameT1), a2 = Plus(b.AfnameT2 - a.AfnameT2), t1 = Plus(b.TerugT1 - a.TerugT1), t2 = Plus(b.TerugT2 - a.TerugT2);
                var gas = a.Gas is double ga && b.Gas is double gb ? Plus(gb - ga) : 0;
                var tarief = tarieven.LastOrDefault(t => t.Vanaf.Date <= Grens(i).Date);
                double? kosten = tarief is null ? null : a1 * tarief.StroomT1 + a2 * tarief.StroomT2 - t1 * tarief.TerugT1 - t2 * tarief.TerugT2 + gas * tarief.Gas;
                blokken.Add(new(Grens(i), Grens(i + 1), a1, a2, t1, t2, gas, kosten, true));
            }
        }
        finally { if (cn is not null) await cn.DisposeAsync(); }
        return blokken;
    }

    // ------------------------------------------------------------------ tarieven

    /// <summary>Alle tarieven, oudste eerst.</summary>
    public async Task<List<EnergieTarief>> TarievenAsync()
    {
        if (_geheugen) lock (_slot) return _proefTarieven.OrderBy(t => t.Vanaf).ToList();
        if (_tarieven is { } al && al.Tot > DateTime.UtcNow) return al.Lijst;
        var lijst = new List<EnergieTarief>();
        if (!await AanwezigAsync()) return lijst;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand("SELECT `TariefID`, `Vanaf`, `StroomT1`, `StroomT2`, `TerugT1`, `TerugT2`, `Gas` FROM `EnergieTarieven` ORDER BY `Vanaf`", cn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            lijst.Add(new(r.GetInt32(0), r.GetDateTime(1), Convert.ToDouble(r.GetValue(2)), Convert.ToDouble(r.GetValue(3)),
                          Convert.ToDouble(r.GetValue(4)), Convert.ToDouble(r.GetValue(5)), Convert.ToDouble(r.GetValue(6))));
        _tarieven = (DateTime.UtcNow.AddMinutes(5), lijst);
        return lijst;
    }

    /// <summary>Een tarief toevoegen, of het tarief van dezelfde ingangsdatum vervangen.</summary>
    public async Task BewaarTariefAsync(EnergieTarief t)
    {
        if (_geheugen)
        {
            lock (_slot)
            {
                _proefTarieven.RemoveAll(x => x.Vanaf.Date == t.Vanaf.Date);
                _proefTarieven.Add(t with { Id = (_proefTarieven.Count == 0 ? 0 : _proefTarieven.Max(x => x.Id)) + 1, Vanaf = t.Vanaf.Date });
            }
            return;
        }
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand(
            "INSERT INTO `EnergieTarieven` (`Vanaf`, `StroomT1`, `StroomT2`, `TerugT1`, `TerugT2`, `Gas`) VALUES (@v, @s1, @s2, @t1, @t2, @g) " +
            "ON DUPLICATE KEY UPDATE `StroomT1` = @s1, `StroomT2` = @s2, `TerugT1` = @t1, `TerugT2` = @t2, `Gas` = @g", cn);
        cmd.Parameters.AddWithValue("@v", t.Vanaf.Date);
        cmd.Parameters.AddWithValue("@s1", t.StroomT1); cmd.Parameters.AddWithValue("@s2", t.StroomT2);
        cmd.Parameters.AddWithValue("@t1", t.TerugT1); cmd.Parameters.AddWithValue("@t2", t.TerugT2);
        cmd.Parameters.AddWithValue("@g", t.Gas);
        await cmd.ExecuteNonQueryAsync();
        _tarieven = null;
    }

    public async Task VerwijderTariefAsync(int id)
    {
        if (_geheugen) { lock (_slot) _proefTarieven.RemoveAll(x => x.Id == id); return; }
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand("DELETE FROM `EnergieTarieven` WHERE `TariefID` = @id", cn);
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync();
        _tarieven = null;
    }

    // ------------------------------------------------------------------ de proefstand: een nagemaakte meter

    /// <summary>Wat een nagemaakt bedrijfspand op dit moment doet: verbruik en zonnestroom in W, gas in m3 per uur.</summary>
    private static (double Last, double Zon, double Gas) Sim(DateTime t)
    {
        var uur = t.TimeOfDay.TotalHours;
        var werkdag = t.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);
        var seizoen = Math.Cos((t.DayOfYear - 172) / 365.0 * 2 * Math.PI);      // +1 midzomer, -1 midwinter
        var ruis = 0.5 + 0.5 * Math.Sin(t.Ticks / 6e9 * 1.7) * Math.Sin(t.Ticks / 6e9 * 0.31);
        var last = 1500 + (werkdag && uur >= 7 && uur < 17 ? 7500 + 2500 * ruis : 300 * ruis);
        var daglengte = 12 + 4.3 * seizoen;
        var op = 12.6 - daglengte / 2;
        var zon = uur > op && uur < op + daglengte
            ? Math.Sin((uur - op) / daglengte * Math.PI) * (8500 + 6500 * seizoen) * (0.55 + 0.45 * Math.Sin(t.DayOfYear * 2.1)) : 0;
        var gas = Math.Max(0, 0.35 - seizoen) * (werkdag && uur >= 6 && uur < 17 ? 3.2 : 0.9);
        return (last, Math.Max(0, zon), gas);
    }

    private static EnergieStand Verder(EnergieStand s, DateTime tot)
    {
        var uren = (tot - s.Tijd).TotalHours;
        var (last, zon, gas) = Sim(s.Tijd);
        var netto = last - zon;
        var kwh = Math.Abs(netto) / 1000 * uren;
        var dal = s.Tijd.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || s.Tijd.Hour < 7 || s.Tijd.Hour >= 23;
        return new(tot,
            s.AfnameT1 + (netto > 0 && dal ? kwh : 0), s.AfnameT2 + (netto > 0 && !dal ? kwh : 0),
            s.TerugT1 + (netto < 0 && dal ? kwh : 0), s.TerugT2 + (netto < 0 && !dal ? kwh : 0),
            (s.Gas ?? 0) + gas * uren, (int)Math.Round(netto));
    }

    private void MaakProef()
    {
        var n = DateTime.Now;
        var eind = new DateTime(n.Year, n.Month, n.Day, n.Hour, n.Minute / 5 * 5, 0);
        var s = new EnergieStand(eind.AddDays(-400), 12000, 18000, 3000, 9000, 4000, 0);
        var lijst = new List<EnergieStand>(120_000) { s };
        while (s.Tijd < eind) { s = Verder(s, s.Tijd.AddMinutes(5)); lijst.Add(s); }
        _proef = lijst;
    }

    private void LeesProef()
    {
        EnergieStand laatste;
        lock (_slot)
        {
            laatste = _proef[^1];
            while (laatste.Tijd.AddMinutes(5) <= DateTime.Now) { laatste = Verder(laatste, laatste.Tijd.AddMinutes(5)); _proef.Add(laatste); }
        }
        var nu = Verder(laatste, DateTime.Now);
        var (last, zon, _) = Sim(DateTime.Now);
        var netto = (int)Math.Round(last - zon);
        var dal = DateTime.Now.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || DateTime.Now.Hour < 7 || DateTime.Now.Hour >= 23;
        Nu = new EnergieNu(nu with { Vermogen = netto }, new[] { netto / 2, netto / 3, netto - netto / 2 - netto / 3 }, new[] { 231.4, 229.8, 232.1 }, dal ? 1 : 2);
    }
}
