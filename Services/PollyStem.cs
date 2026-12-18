using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace EverythingApp.Services;

/// <summary>
/// Tekst naar spraak met Amazon Polly (wens gebruiker 18-12-2026: een vrouwelijke Vlaamse stem voor de omroep; Windows
/// heeft die niet). De tekst gaat naar AWS in de EU en komt als geluid terug. Staat aan zodra Omroep:Polly:Stem is
/// ingevuld (bv. "Lisa", nl-BE); leeg = alleen de Windows-stem. Aanmelden met IAM-sleutels: Omroep:Polly:AccessKey /
/// SecretKey, of anders die van Bedrock (een Bedrock API-sleutel werkt niet voor Polly). De IAM-gebruiker heeft het
/// recht polly:SynthesizeSpeech nodig. Geen AWS-pakket: dezelfde SigV4-ondertekening als BedrockClient.
/// Polly geeft PCM op 16 kHz; dat wordt omgerekend naar de 22,05 kHz van de rest van de omroep (WindowsStem.Hertz).
/// </summary>
public class PollyStem
{
    private const int PollyHertz = 16000;
    private readonly IConfiguration _config;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) };

    public PollyStem(IConfiguration config) { _config = config; }

    private string Lees(string naam, string? anders = null)
        => (_config["Omroep:Polly:" + naam] ?? "").Trim() is { Length: > 0 } w ? w : (anders ?? "").Trim();

    /// <summary>De naam van de Polly-stem, bv. Lisa. Leeg = Polly staat uit.</summary>
    public string Stem => Lees("Stem");
    private string Engine => Lees("Engine", "neural").ToLowerInvariant();
    private string Regio => Lees("Regio", "eu-central-1");
    private string AccessKey => Lees("AccessKey", _config["Bedrock:AccessKey"]);
    private string SecretKey => Lees("SecretKey", _config["Bedrock:SecretKey"]);
    private string SessionToken => Lees("SessionToken", _config["Bedrock:SessionToken"]);

    public bool Aan => Stem.Length > 0;

    /// <summary>Waarom Polly niet kan werken; leeg = in orde (voor zover hier te zien).</summary>
    public string Ontbreekt => !Aan ? "Omroep:Polly:Stem is niet ingevuld."
        : AccessKey.Length == 0 || SecretKey.Length == 0 ? "Er zijn geen IAM-sleutels (Omroep:Polly:AccessKey/SecretKey of die van Bedrock)."
        : "";

    /// <summary>Spreekt de tekst uit; geeft ruwe PCM (22,05 kHz, 16 bit, mono), zoals WindowsStem.</summary>
    public async Task<byte[]> SpreekAsync(string tekst, CancellationToken stop = default)
    {
        tekst = (tekst ?? "").Trim();
        if (tekst.Length == 0) throw new InvalidOperationException("Er is geen tekst om uit te spreken.");
        if (Ontbreekt.Length > 0) throw new InvalidOperationException(Ontbreekt);

        var json = new JsonObject
        {
            ["Engine"] = Engine,
            ["OutputFormat"] = "pcm",
            ["SampleRate"] = PollyHertz.ToString(),
            ["Text"] = tekst,
            ["TextType"] = "text",
            ["VoiceId"] = Stem,
        }.ToJsonString();
        var body = Encoding.UTF8.GetBytes(json);

        var host = $"polly.{Regio}.amazonaws.com";
        const string pad = "/v1/speech";
        var nu = DateTime.UtcNow;
        var amzDatum = nu.ToString("yyyyMMdd'T'HHmmss'Z'");
        var koppen = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["content-type"] = "application/json",
            ["host"] = host,
            ["x-amz-date"] = amzDatum,
        };
        if (SessionToken.Length > 0) koppen["x-amz-security-token"] = SessionToken;

        using var post = new HttpRequestMessage(HttpMethod.Post, $"https://{host}{pad}") { Content = new ByteArrayContent(body) };
        post.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        post.Headers.TryAddWithoutValidation("X-Amz-Date", amzDatum);
        if (SessionToken.Length > 0) post.Headers.TryAddWithoutValidation("X-Amz-Security-Token", SessionToken);
        post.Headers.TryAddWithoutValidation("Authorization",
            SigV4.Autorisatie("POST", pad, "", koppen, body, AccessKey, SecretKey, Regio, "polly", nu));

        using var antwoord = await _http.SendAsync(post, stop);
        var data = await antwoord.Content.ReadAsByteArrayAsync(stop);
        if (!antwoord.IsSuccessStatusCode)
            throw new InvalidOperationException($"Amazon Polly weigerde ({(int)antwoord.StatusCode}): {Melding(data)}");
        if (data.Length < 2) throw new InvalidOperationException("Amazon Polly gaf geen geluid terug.");
        return NaarHertz(data, PollyHertz, WindowsStem.Hertz);
    }

    /// <summary>De foutmelding van AWS ({"message": "..."}), kort.</summary>
    private static string Melding(byte[] data)
    {
        var tekst = Encoding.UTF8.GetString(data);
        try
        {
            using var doc = JsonDocument.Parse(tekst);
            foreach (var naam in new[] { "message", "Message" })
                if (doc.RootElement.TryGetProperty(naam, out var m) && m.GetString() is { Length: > 0 } s) return s;
        }
        catch { /* geen json: de ruwe tekst */ }
        return tekst.Length > 300 ? tekst[..300] : tekst;
    }

    /// <summary>16-bits mono PCM naar een andere bemonstering (rechte lijn tussen twee monsters; ruim goed genoeg voor spraak).</summary>
    public static byte[] NaarHertz(byte[] pcm, int van, int naar)
    {
        var aantal = pcm.Length / 2;
        if (van == naar || aantal < 2) return pcm;
        var uitAantal = (int)((long)aantal * naar / van);
        var uit = new byte[uitAantal * 2];
        for (var i = 0; i < uitAantal; i++)
        {
            var plek = (double)i * van / naar;
            var a = Math.Min((int)plek, aantal - 1);
            var b = Math.Min(a + 1, aantal - 1);
            var deel = plek - a;
            var waarde = (short)Math.Round(BitConverter.ToInt16(pcm, a * 2) * (1 - deel) + BitConverter.ToInt16(pcm, b * 2) * deel);
            uit[i * 2] = (byte)(waarde & 0xFF);
            uit[i * 2 + 1] = (byte)((waarde >> 8) & 0xFF);
        }
        return uit;
    }
}
