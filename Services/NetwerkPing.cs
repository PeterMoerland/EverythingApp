using System.Net;
using System.Net.NetworkInformation;

namespace EverythingApp.Services;

/// <summary>Uitkomst van één ping: antwoord of niet, de tijd en (bij een scan) de naam uit de DNS als die er is.</summary>
public sealed record PingUitkomst(string Ip, bool Antwoord, long? Ms, string Naam = "");

/// <summary>
/// Pingen vanaf de server van de app (punt Gerard, 9-12-2026): adressen uit de netwerklijst controleren, een groep scannen
/// op adressen die antwoorden maar niet in de lijst staan, en een vrij adres zoeken dat ook echt niet antwoordt.
/// Let op: veel apparaten (Windows-pc's met firewall, sommige PLC's) antwoorden niet op ping; geen antwoord betekent dus
/// niet zeker dat een adres vrij is. Alleen IPv4, alleen privé-adressen (10.x, 172.16-31.x, 192.168.x).
/// </summary>
public static class NetwerkPing
{
    /// <summary>Hooguit zoveel adressen in één scan (een /22).</summary>
    public const int MaxScan = 1024;

    public static bool Prive(string ip)
    {
        if (Netwerk.Getal(ip) is not uint x) return false;
        var a = x >> 24; var b = (x >> 16) & 255;
        return a == 10 || (a == 172 && b is >= 16 and <= 31) || (a == 192 && b == 168);
    }

    public static async Task<PingUitkomst> PingAsync(string ip, int timeoutMs = 800)
    {
        if (!Prive(ip)) return new PingUitkomst(ip, false, null);
        try
        {
            using var p = new Ping();
            var r = await p.SendPingAsync(ip, timeoutMs);
            return r.Status == IPStatus.Success ? new PingUitkomst(ip, true, r.RoundtripTime) : new PingUitkomst(ip, false, null);
        }
        catch { return new PingUitkomst(ip, false, null); }
    }

    /// <summary>Een reeks adressen tegelijk pingen (64 tegelijk). <paramref name="metNaam"/>: van wie antwoordt ook de DNS-naam opzoeken.</summary>
    public static async Task<List<PingUitkomst>> PingAlleAsync(IEnumerable<string> ips, int timeoutMs = 800, bool metNaam = false, CancellationToken stop = default)
    {
        using var rem = new SemaphoreSlim(64);
        var taken = ips.Distinct().Select(async ip =>
        {
            await rem.WaitAsync(stop);
            try
            {
                var u = await PingAsync(ip, timeoutMs);
                return u.Antwoord && metNaam ? u with { Naam = await NaamAsync(ip) } : u;
            }
            finally { rem.Release(); }
        });
        return (await Task.WhenAll(taken)).OrderBy(u => Netwerk.Getal(u.Ip)).ToList();
    }

    /// <summary>De naam uit de DNS (reverse lookup), hooguit 1,5 seconde; leeg als er geen is.</summary>
    public static async Task<string> NaamAsync(string ip)
    {
        try
        {
            var zoek = Dns.GetHostEntryAsync(ip);
            if (await Task.WhenAny(zoek, Task.Delay(1500)) != zoek) return "";
            var naam = (await zoek).HostName;
            return naam == ip ? "" : naam;
        }
        catch { return ""; }
    }

    /// <summary>Alle adressen in het bereik van de groep (zonder .0 en .255), of leeg als het bereik ongeldig of te groot is.</summary>
    public static List<string> Bereik(IpGroep g)
    {
        if (Netwerk.Getal(g.Van) is not uint van || Netwerk.Getal(g.Tot) is not uint tot || tot < van || tot - van >= MaxScan) return new();
        var uit = new List<string>();
        for (var x = van; x <= tot; x++)
        {
            if ((x & 255) is not (0 or 255)) uit.Add(Netwerk.Tekst(x));
            if (x == uint.MaxValue) break;
        }
        return uit;
    }

    /// <summary>
    /// Het eerste adres in de groep dat niet in de lijst staat én niet op ping antwoordt (hooguit 40 proberen).
    /// Geeft ook de adressen die wel antwoordden maar niet in de lijst staan.
    /// </summary>
    public static async Task<(string Vrij, List<string> InGebruik)> EersteVrijeGetestAsync(IpGroep g, IEnumerable<IpAdres> adressen)
    {
        var bezet = adressen.Select(a => Netwerk.Getal(a.Ip)).OfType<uint>().ToHashSet();
        var kandidaten = Bereik(g).Where(ip => !bezet.Contains(Netwerk.Getal(ip)!.Value)).Take(40).ToList();
        var inGebruik = new List<string>();
        // per acht tegelijk, zodat het eerste vrije snel gevonden is
        for (var i = 0; i < kandidaten.Count; i += 8)
        {
            var blok = await PingAlleAsync(kandidaten.Skip(i).Take(8), 600);
            foreach (var u in blok)
            {
                if (!u.Antwoord) return (u.Ip, inGebruik);
                inGebruik.Add(u.Ip);
            }
        }
        return ("", inGebruik);
    }
}
