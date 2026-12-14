using System.Globalization;
using System.Text.Json;

namespace EverythingApp.Services;

/// <summary>
/// De JLC3DP-app op het JLC Open Platform: eigen sleutels in appsettings onder Jlc3dp (AppId, AccessKey, SecretKey).
/// Zijn die leeg, dan die van Jlcpcb. Ondertekenen en versturen zoals JlcKoppeling.
/// </summary>
public class Jlc3dpKoppeling(IConfiguration config) : JlcKoppeling(config)
{
    private readonly IConfiguration _config = config;
    protected override string Sectie => string.IsNullOrWhiteSpace(_config["Jlc3dp:AppId"]) ? "Jlcpcb" : "Jlc3dp";
}

/// <summary>Eén JLC3DP-opdracht (een order in een batch): één model in één materiaal.</summary>
public sealed class Jlc3dpOpdracht
{
    public string BatchNum { get; set; } = "";
    public string OrderNo { get; set; } = "";
    public string Bestand { get; set; } = "";
    public string Materiaal { get; set; } = "";
    public string Proces { get; set; } = "";
    public string Kleur { get; set; } = "";
    public int Aantal { get; set; }
    public decimal X { get; set; }
    public decimal Y { get; set; }
    public decimal Z { get; set; }
    /// <summary>orderStatus: 0 beoordeling afgekeurd, 1 onbetaald en niet beoordeeld, 3 betaald en wacht op beoordeling,
    /// 30 wacht op beoordeling, 31 beoordeeld maar niet betaald, 4 naar de fabriek, 5 verzonden,
    /// 10 afgerond (niet gedocumenteerd; gezien 9-12-2026 bij verzonden bestellingen die al weken weg waren).</summary>
    public int Status { get; set; }
    public bool Betaald { get; set; }
    public decimal Totaal { get; set; }
    public decimal Product { get; set; }
    public decimal Verzending { get; set; }
    /// <summary>Productievoortgang van de opdracht, 0-100.</summary>
    public decimal Voortgang { get; set; }
    /// <summary>produceWipNumber: het aantal productiestappen dat de fabriek voor deze opdracht heeft klaargezet. 0 bij
    /// status 4 = betaald en goedgekeurd, maar nog niet ingepland: op de site "Data Preparation" (gezien 10-12-2026).</summary>
    public int Stappen { get; set; }
    public DateTime? Levering { get; set; }
    public DateTime? Gewijzigd { get; set; }
    public string PreviewUrl { get; set; } = "";
    public string Annulering { get; set; } = "";

    public bool Verzonden => Status is 5 or 10;
    /// <summary>Status 4 met alle productiestappen doorlopen (produceWipProportion 1): het onderdeel is klaar en wacht
    /// op de rest van de batch of op verzending (nagekeken op de ruwe gegevens, 11-12-2026).</summary>
    // status 6 (gezien 14-12-2026; staat niet in de documentatie): de site van JLC noemt die onderdelen gereed, nog niet verzonden
    public bool ProductieGereed => Status == 6 || (Status == 4 && Voortgang >= 100);
    public bool Lopend => !Verzonden && Annulering.Length == 0;

    public string StatusTekst => Status switch
    {
        0 => "Afgekeurd bij beoordeling",
        1 => "Niet betaald, nog niet beoordeeld",
        2 => "Betaald",
        3 => "Betaald, wacht op beoordeling",
        30 => "Wacht op beoordeling",
        31 => "Beoordeeld, nog niet betaald",
        4 => Stappen == 0 && Voortgang == 0 ? "Datavoorbereiding" : ProductieGereed ? "Productie gereed" : "In productie",
        6 => "Productie gereed",
        5 => "Verzonden",
        10 => "Afgerond",
        _ => $"Status {Status}",
    };
}

/// <summary>Een stap in de productie (order/process).</summary>
public sealed record Jlc3dpStap(int Nummer, string Naam, DateTime? Klaar);

/// <summary>Verzending van een batch (order/detail).</summary>
public sealed record Jlc3dpVerzending(string Methode, string Trackingnummer, decimal Invoerrechten, DateTime? Verzonden = null)
{
    /// <summary>De pagina van de vervoerder om de zending te volgen; onbekende vervoerder = 17TRACK (herkent zelf).</summary>
    public string? VolgUrl
    {
        get
        {
            if (Trackingnummer.Length == 0) return null;
            var n = Uri.EscapeDataString(Trackingnummer);
            var m = Methode.ToLowerInvariant();
            if (m.Contains("dhl")) return $"https://www.dhl.com/nl-nl/home/tracking/tracking-express.html?submit=1&tracking-id={n}";
            if (m.Contains("ups")) return $"https://www.ups.com/track?loc=nl_NL&tracknum={n}";
            if (m.Contains("fedex")) return $"https://www.fedex.com/fedextrack/?trknbr={n}";
            if (m.Contains("postnl")) return $"https://jouw.postnl.nl/track-and-trace/{n}-NL";
            return $"https://t.17track.net/nl#nums={n}";
        }
    }
}

/// <summary>
/// JLC3DP via de API (wens Peter 9-12-2026): de opdrachten met status en voortgang. Documentatie: de PDF's van JLC
/// (Order List, Order Details, Order Progress, …) onder /overseas/openapi/tdp/api/. Alleen lezen.
/// </summary>
public class Jlc3dp(Jlc3dpKoppeling jlc)
{
    private const string Basis = "/overseas/openapi/tdp/api/";

    public bool Beschikbaar => jlc.Beschikbaar;

    // Een minuut onthouden per periode: de lijst is een paar pagina's bij JLC en het scherm wordt vaak geopend.
    private readonly Dictionary<int, (DateTime Op, List<Jlc3dpOpdracht> Lijst)> _cache = new();
    private readonly object _slot = new();

    /// <summary>Alle opdrachten in de periode (orderStatisticsType: 1 = 30 dagen, 2 = 6 maanden, 3 = 12 maanden), nieuwste eerst.
    /// Eerst pagina 1 (geeft het aantal pagina's), daarna de rest, zes tegelijk; hooguit 60 pagina's van 10 batches.</summary>
    public async Task<(List<Jlc3dpOpdracht> Opdrachten, string? Fout)> OpdrachtenAsync(int periode = 2, bool vers = false)
    {
        lock (_slot)
            if (!vers && _cache.TryGetValue(periode, out var c) && DateTime.Now - c.Op < TimeSpan.FromMinutes(1)) return (c.Lijst, null);

        var (eerste, paginas, fout) = await PaginaAsync(1, periode);
        if (fout is not null) return (eerste, fout);
        var uit = new List<Jlc3dpOpdracht>(eerste);
        if (paginas > 1)
        {
            // JLC rekent langer naarmate de pagina groter is (50 batches: 20 s, 10 batches: 4 s; gemeten 9-12-2026):
            // kleine pagina's, zes tegelijk
            using var rem = new SemaphoreSlim(6);
            var rest = await Task.WhenAll(Enumerable.Range(2, Math.Min(paginas, 60) - 1).Select(async p =>
            {
                await rem.WaitAsync();
                try { return await PaginaAsync(p, periode); } finally { rem.Release(); }
            }));
            foreach (var r in rest)
            {
                if (r.Fout is not null) return (uit, r.Fout);
                uit.AddRange(r.Lijst);
            }
        }
        var lijst = uit.GroupBy(o => o.OrderNo).Select(g => g.First()).OrderByDescending(o => o.Gewijzigd ?? DateTime.MinValue).ToList();
        lock (_slot) _cache[periode] = (DateTime.Now, lijst);
        return (lijst, null);
    }

    private const int PerPagina = 10;

    private async Task<(List<Jlc3dpOpdracht> Lijst, int Paginas, string? Fout)> PaginaAsync(int pagina, int periode)
    {
        var uit = new List<Jlc3dpOpdracht>();
        var (tekst, fout) = await jlc.PostAsync(Basis + "order/list",
            JsonSerializer.Serialize(new { currentPage = pagina, pageRows = PerPagina, orderStatisticsType = periode }));
        if (fout is not null) return (uit, 0, fout);
        using var doc = JsonDocument.Parse(tekst!);
        if (Fout(doc.RootElement) is { } f) return (uit, 0, f);
        if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object) return (uit, 0, null);
        if (data.TryGetProperty("list", out var lijst) && lijst.ValueKind == JsonValueKind.Array)
            foreach (var batch in lijst.EnumerateArray())
                foreach (var soort in new[] { "paidOrderList", "noPayOrderList" })
                    if (batch.TryGetProperty(soort, out var orders) && orders.ValueKind == JsonValueKind.Array)
                        foreach (var o in orders.EnumerateArray()) uit.Add(LeesOpdracht(o));
        return (uit, (int)Getal(data, "pages"), null);
    }

    /// <summary>De productiestappen van een opdracht (order/process).</summary>
    public async Task<(List<Jlc3dpStap> Stappen, string? Fout)> VoortgangAsync(string orderNo)
    {
        var (tekst, fout) = await jlc.PostAsync(Basis + "order/process", JsonSerializer.Serialize(new { orderNo }));
        if (fout is not null) return (new(), fout);
        using var doc = JsonDocument.Parse(tekst!);
        if (Fout(doc.RootElement) is { } f) return (new(), f);
        var uit = new List<Jlc3dpStap>();
        if (doc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
            foreach (var s in data.EnumerateArray())
                uit.Add(new Jlc3dpStap((int)Getal(s, "progress"), Tekst(s, "progressName"), Tijd(s, "endTime")));
        return (uit.OrderBy(s => s.Nummer).ToList(), null);
    }

    /// <summary>Verzendmethode en trackingnummer van een batch (order/detail); null als er (nog) niets is.</summary>
    // verzendgegevens met een trackingnummer veranderen niet meer: die blijven onthouden (per W-nummer)
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Jlc3dpVerzending> _verzonden = new();

    /// <summary>De verzending van een reeks batches, zes tegelijk (order/detail kost ~3 s per batch).</summary>
    public async Task<Dictionary<string, Jlc3dpVerzending>> VerzendingenAsync(IEnumerable<string> batches)
    {
        using var rem = new SemaphoreSlim(6);
        var uit = await Task.WhenAll(batches.Where(b => b.Length > 0).Distinct().Select(async b =>
        {
            await rem.WaitAsync();
            try { return (b, (await VerzendingAsync(b)).Verzending); }
            catch { return (b, (Jlc3dpVerzending?)null); }
            finally { rem.Release(); }
        }));
        return uit.Where(x => x.Item2 is not null).ToDictionary(x => x.b, x => x.Item2!);
    }

    public async Task<(Jlc3dpVerzending? Verzending, string? Fout)> VerzendingAsync(string batchNum)
    {
        if (_verzonden.TryGetValue(batchNum, out var bekend)) return (bekend, null);
        var (tekst, fout) = await jlc.PostAsync(Basis + "order/detail", JsonSerializer.Serialize(new { batchNum }));
        if (fout is not null) return (null, fout);
        using var doc = JsonDocument.Parse(tekst!);
        if (Fout(doc.RootElement) is { } f) return (null, f);
        if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object
            || !data.TryGetProperty("tdpOrderDetail", out var lijst) || lijst.ValueKind != JsonValueKind.Array) return (null, null);
        foreach (var d in lijst.EnumerateArray())
        {
            var track = Tekst(d, "expressNo");
            var methode = Tekst(d, "freightModeName");
            if (track.Length > 0 || methode.Length > 0)
            {
                // deliveryTime staat hier als tekst ("2026-12-05 13:54:26"), in de lijst als milliseconden
                DateTime? op = DateTime.TryParseExact(Tekst(d, "deliveryTime"), "yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var t) ? t : Tijd(d, "deliveryTime");
                var v = new Jlc3dpVerzending(methode, track, Getal(d, "tariffChargesMoney"), op);
                if (track.Length > 0) _verzonden[batchNum] = v;
                return (v, null);
            }
        }
        return (null, null);
    }

    /// <summary>De opdrachten als regels voor de koppeling met PO's (ExterneOrders): W-nummer, artikel uit de bestandsnaam, aantal.
    /// Afgekeurde opdrachten tellen niet mee.</summary>
    public static IEnumerable<ExterneRegel> Regels(IEnumerable<Jlc3dpOpdracht> opdrachten)
        => opdrachten.Where(o => o.Status != 0)
            .Select(o => new ExterneRegel(o.BatchNum, ExterneOrders.ArtikelUitBestand(o.Bestand), o.Aantal, o.Gewijzigd));

    // ---- lezen ----
    private static Jlc3dpOpdracht LeesOpdracht(JsonElement o)
    {
        var p = o.TryGetProperty("productInfo", out var pi) && pi.ValueKind == JsonValueKind.Object ? pi : default;
        bool Heeft(JsonElement e) => e.ValueKind == JsonValueKind.Object;
        return new Jlc3dpOpdracht
        {
            BatchNum = Tekst(o, "batchNum"),
            OrderNo = Tekst(o, "orderNo"),
            Bestand = Heeft(p) && Tekst(p, "fileName") is { Length: > 0 } fn ? fn : Tekst(o, "fileName"),
            Materiaal = Heeft(p) && Tekst(p, "materialName") is { Length: > 0 } mn ? mn : Tekst(o, "materialType"),
            Proces = Heeft(p) ? Tekst(p, "materialTechnicsName") : "",
            Kleur = Heeft(p) ? Tekst(p, "materialColor") : "",
            Aantal = Heeft(p) ? (int)Getal(p, "quantity") : 0,
            X = Heeft(p) ? Getal(p, "sizeX") : 0, Y = Heeft(p) ? Getal(p, "sizeY") : 0, Z = Heeft(p) ? Getal(p, "sizeZ") : 0,
            Status = (int)Getal(o, "orderStatus"),
            Betaald = Tekst(o, "payStatus") == "paySuccess",
            Totaal = Getal(o, "orderTotal"),
            Product = Getal(o, "productFee"),
            Verzending = Getal(o, "shippingCharge"),
            Voortgang = Getal(o, "produceWipProportion") is var v && v <= 1 ? v * 100 : v,
            Stappen = (int)Getal(o, "produceWipNumber"),
            Levering = Tijd(o, "deliveryTime"),
            Gewijzigd = Tijd(o, "updateTime"),
            PreviewUrl = Tekst(o, "previewUrl").Trim(),
            Annulering = Tekst(o, "closeReason"),
        };
    }

    /// <summary>code ≠ 200: de melding van JLC.</summary>
    private static string? Fout(JsonElement wortel)
    {
        if (wortel.ValueKind != JsonValueKind.Object || !wortel.TryGetProperty("code", out var c)) return null;
        var code = c.ValueKind == JsonValueKind.Number ? c.GetInt32() : int.TryParse(c.GetString(), out var n) ? n : 0;
        return code == 200 ? null : $"JLC3DP: {Tekst(wortel, "msg")} (code {code})";
    }

    private static string Tekst(JsonElement e, string veld)
        => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(veld, out var v) && v.ValueKind is JsonValueKind.String or JsonValueKind.Number
            ? (v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : v.GetRawText()) : "";

    private static decimal Getal(JsonElement e, string veld)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(veld, out var v)) return 0;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var d)) return d;
        return v.ValueKind == JsonValueKind.String && decimal.TryParse(v.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var s) ? s : 0;
    }

    /// <summary>Tijdstempel in milliseconden (UTC) naar lokale tijd.</summary>
    private static DateTime? Tijd(JsonElement e, string veld)
    {
        var ms = Getal(e, veld);
        return ms > 0 ? DateTimeOffset.FromUnixTimeMilliseconds((long)ms).LocalDateTime : null;
    }
}
