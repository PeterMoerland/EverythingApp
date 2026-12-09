using System.Collections.Concurrent;
using libplctag;
using libplctag.DataTypes;

namespace EverythingApp.Services;

// libplctag 1.6 noemt Tag<Mapper, T> verouderd (CS0618, https://github.com/libplctag/libplctag.NET/issues/406); het werkt
// nog gewoon. Omzetten naar de kale Tag met GetBit/GetFloat64 verandert hoe een BOOL en een LREAL gelezen en geschreven
// worden, en dat is alleen te testen tegen de echte gebouw-PLC (licht, zonwering, alarm). Tot dat gedaan is: de
// waarschuwing hier uit (alleen in dit bestand) en de pakketversie vast in EverythingApp.csproj (melding gebruiker 23-11-2026).
#pragma warning disable CS0618

/// <summary>
/// Praat over EtherNet/IP met de Omron NJ van het gebouw.
///
/// De variabelen in de PLC staan op 'Publish Only' (netwerkpublicatie), waardoor
/// ze met hun naam op te vragen zijn — geen adressen dus, gewoon 'Up1' of
/// 'HMI_Light_Office1'.
///
/// Instellen in appsettings.json:
///   "Plc": { "Adres": "172.16.3.3" }
/// Blijft dat leeg, dan draait de app op DemoPlc en gebeurt er niets in het gebouw.
/// </summary>
public class OmronPlc : IPlc
{
    private readonly string _adres;
    private readonly int _timeoutSeconden;
    private readonly int _pulsMs;
    private readonly ILogger<OmronPlc> _log;

    // Eén tag-object per variabele hergebruiken: dat scheelt verbindingen opbouwen.
    private readonly ConcurrentDictionary<string, Tag<BoolPlcMapper, bool>> _tags = new(StringComparer.OrdinalIgnoreCase);

    // Getallen (LREAL, 8 bytes) hebben een eigen soort tag-object.
    private readonly ConcurrentDictionary<string, Tag<LrealPlcMapper, double>> _getallen = new(StringComparer.OrdinalIgnoreCase);

    // Eén bewerking tegelijk per tag-object (zie Doe).
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _sloten = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Een lees- of schrijfactie op een tag, één tegelijk per tag, synchroon op een eigen thread.
    /// Niet ReadAsync/WriteAsync: bij een time-out roept libplctag 1.6 daar Abort() aan vanuit de timer van de
    /// CancellationTokenSource, en als die ErrorAbort gooit, is dat een onafgevangen fout op een threadpool-thread die
    /// de hele app laat stoppen (fouten.txt 9-12-2026 13:29-13:31, de app viel steeds om en iedereen moest herladen).
    /// Read()/Write() gebruiken de time-out van libplctag zelf en gooien de fout gewoon naar de aanroeper.
    /// Twee schermen die tegelijk dezelfde lamp lezen, delen één tag-object; vandaar het slot per tag.
    /// </summary>
    private async Task Doe(string sleutel, Action actie)
    {
        var slot = _sloten.GetOrAdd(sleutel, _ => new SemaphoreSlim(1, 1));
        await slot.WaitAsync();
        try { await Task.Run(actie); }
        finally { slot.Release(); }
    }

    public OmronPlc(IConfiguration config, ILogger<OmronPlc> log)
    {
        _adres = config["Plc:Adres"] ?? "";
        _timeoutSeconden = int.TryParse(config["Plc:TimeoutSeconden"], out var t) ? Math.Clamp(t, 1, 30) : 5;
        _pulsMs = int.TryParse(config["Plc:PulsMs"], out var p) ? Math.Clamp(p, 50, 2000) : 300;
        _log = log;
    }

    public bool Echt => true;

    public string Beschrijf() => $"Verbonden met de gebouw-PLC op {_adres} (Omron NJ, EtherNet/IP).";

    private Tag<BoolPlcMapper, bool> Tag(string naam)
        => _tags.GetOrAdd(naam, n => new Tag<BoolPlcMapper, bool>
        {
            Name = n,
            Gateway = _adres,
            // Voor de NJ/NX-serie loopt de route via poort 18 naar hetzelfde adres.
            Path = "18," + _adres,
            PlcType = PlcType.Omron,
            Protocol = Protocol.ab_eip,
            Timeout = TimeSpan.FromSeconds(_timeoutSeconden),
        });

    public async Task<bool> LeesAsync(string tag)
    {
        try
        {
            var t = Tag(tag);
            var waarde = false;
            await Doe("b:" + tag, () => { t.Read(); waarde = t.Value; });
            return waarde;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Lezen van {Tag} mislukte", tag);
            throw new InvalidOperationException(Uitleg(tag, ex));
        }
    }

    public async Task<double> LeesGetalAsync(string tag)
    {
        try
        {
            var t = _getallen.GetOrAdd(tag, n => new Tag<LrealPlcMapper, double>
            {
                Name = n,
                Gateway = _adres,
                Path = "18," + _adres,
                PlcType = PlcType.Omron,
                Protocol = Protocol.ab_eip,
                Timeout = TimeSpan.FromSeconds(_timeoutSeconden),
            });
            var waarde = 0d;
            await Doe("g:" + tag, () => { t.Read(); waarde = t.Value; });
            return waarde;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Lezen van {Tag} mislukte", tag);
            throw new InvalidOperationException(Uitleg(tag, ex));
        }
    }

    public async Task<Dictionary<string, bool>> LeesAsync(IEnumerable<string> tags)
    {
        var uit = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        // Naast elkaar lezen; anders duurt een scherm met twintig lampen te lang.
        var lijst = tags.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var taken = lijst.Select(async naam =>
        {
            try
            {
                var t = Tag(naam);
                var waarde = false;
                await Doe("b:" + naam, () => { t.Read(); waarde = t.Value; });
                return (naam, waarde, gelukt: true);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Lezen van {Tag} mislukte", naam);
                return (naam, waarde: false, gelukt: false);
            }
        });

        var uitkomsten = await Task.WhenAll(taken);
        foreach (var (naam, waarde, _) in uitkomsten) uit[naam] = waarde;

        // Lukt er helemaal niets, dan is de PLC niet bereikbaar en moet dat blijken
        if (uitkomsten.Length > 0 && uitkomsten.All(u => !u.gelukt))
            throw new InvalidOperationException(
                $"Geen contact met de PLC op {_adres}. Staat hij aan en is hij bereikbaar vanaf de server?");

        return uit;
    }

    public async Task SchrijfAsync(string tag, bool waarde)
    {
        try
        {
            var t = Tag(tag);
            await Doe("b:" + tag, () => { t.Value = waarde; t.Write(); });
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Schrijven van {Tag} mislukte", tag);
            throw new InvalidOperationException(Uitleg(tag, ex));
        }
    }

    /// <summary>
    /// Even aan en weer uit, net als het indrukken en loslaten van een knop op het
    /// HMI-paneel. De PLC reageert op de opgaande flank.
    ///
    /// De bit gaat altijd weer laag, ook als er tussendoor iets misgaat: bleef hij
    /// hoog, dan ziet de PLC de volgende druk niet als nieuwe flank.
    /// </summary>
    public async Task PulsAsync(string tag, int milliseconden = 300)
    {
        var duur = milliseconden == 300 ? _pulsMs : milliseconden;

        await SchrijfAsync(tag, true);
        try
        {
            await Task.Delay(Math.Clamp(duur, 50, 2000));
        }
        finally
        {
            try { await SchrijfAsync(tag, false); }
            catch (Exception ex) { _log.LogError(ex, "Bit {Tag} kon niet laag gemaakt worden", tag); }
        }
    }

    private string Uitleg(string tag, Exception ex)
    {
        var melding = ex.Message ?? "";

        if (melding.Contains("ErrorNotFound", StringComparison.OrdinalIgnoreCase)
            || melding.Contains("not found", StringComparison.OrdinalIgnoreCase))
            return $"De PLC kent de variabele '{tag}' niet. Staat hij op 'Publish Only' " +
                   "in de variabelentabel van Sysmac Studio?";

        // Een naam met een punt (programma.variabele of structuur.lid) kan libplctag bij een Omron niet opvragen.
        if (melding.Contains("ErrorBadParam", StringComparison.OrdinalIgnoreCase) && tag.Contains('.'))
            return $"'{tag}' is zo niet te lezen: een variabele in een programma of een lid van een structuur kan niet " +
                   "over EtherNet/IP. Maak een globale variabele met Network Publish 'Publish Only' en gebruik die naam.";

        if (melding.Contains("timeout", StringComparison.OrdinalIgnoreCase))
            return $"Geen antwoord van de PLC op {_adres} binnen {_timeoutSeconden} seconden. " +
                   "Controleer of de server bij dat netwerk kan.";

        return $"Fout bij '{tag}': {melding}";
    }
}
