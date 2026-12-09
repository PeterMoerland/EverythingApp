using System.Numerics;
using System.Text.RegularExpressions;

namespace EverythingApp.Services;

/// <summary>
/// Controles op IBAN en BIC, en de BIC van een Nederlandse IBAN afleiden uit de bankcode. Gebruikt om de bankgegevens
/// van een leverancier aan te vullen vanuit een uitgelezen factuur: een verkeerd gelezen IBAN mag er nooit in komen.
/// </summary>
public static class Bankgegevens
{
    /// <summary>
    /// Hoofdletters, zonder spaties, streepjes of punten. Ook onzichtbare tekens (harde spatie, tab, zero-width) gaan
    /// eruit: die komen mee als je een rekeningnummer uit een PDF kopieert (melding Michiel 9-12-2026).
    /// </summary>
    public static string Schoon(string? s)
        => new string((s ?? "").Where(c => !char.IsWhiteSpace(c) && c is not ('-' or '.' or '​' or '‌' or '‍' or '﻿'))
                               .ToArray()).ToUpperInvariant();

    /// <summary>Klopt het controlegetal van deze IBAN (ISO 13616, mod 97)?</summary>
    public static bool IbanGeldig(string? iban)
    {
        var i = Schoon(iban);
        if (i.Length < 15 || i.Length > 34 || !Regex.IsMatch(i, "^[A-Z]{2}[0-9]{2}[A-Z0-9]+$")) return false;
        if (Lengtes.TryGetValue(i[..2], out var lengte) && i.Length != lengte) return false;
        var omgezet = string.Concat((i[4..] + i[..4]).Select(c => char.IsLetter(c) ? (c - 'A' + 10).ToString() : c.ToString()));
        return BigInteger.Parse(omgezet) % 97 == 1;
    }

    /// <summary>Lengte van een IBAN per land (de gangbare landen; een onbekend land wordt alleen op mod 97 getoetst).</summary>
    private static readonly Dictionary<string, int> Lengtes = new()
    {
        ["NL"] = 18, ["BE"] = 16, ["DE"] = 22, ["FR"] = 27, ["LU"] = 20, ["GB"] = 22, ["IE"] = 22, ["AT"] = 20,
        ["CH"] = 21, ["DK"] = 18, ["SE"] = 24, ["NO"] = 15, ["FI"] = 18, ["ES"] = 24, ["IT"] = 27, ["PT"] = 25,
        ["PL"] = 28, ["CZ"] = 24, ["SK"] = 24, ["HU"] = 28, ["SI"] = 19, ["EE"] = 20, ["LT"] = 20, ["LV"] = 21,
    };

    /// <summary>
    /// Een gelezen IBAN die te lang is voor zijn land (de AI plakt er soms een nummer achter, bv. het KBO-nummer):
    /// het begin met de juiste lengte, maar alleen als dat het controlegetal haalt. Anders null.
    /// </summary>
    public static string? Ingekort(string? iban)
    {
        var i = Schoon(iban);
        if (i.Length < 2 || IbanGeldig(i) || !Lengtes.TryGetValue(i[..2], out var lengte) || i.Length <= lengte) return null;
        return IbanGeldig(i[..lengte]) ? i[..lengte] : null;
    }

    public static bool BicGeldig(string? bic) => Regex.IsMatch(Schoon(bic), "^[A-Z]{4}[A-Z]{2}[A-Z0-9]{2}([A-Z0-9]{3})?$");

    /// <summary>
    /// De BIC uit wat er geplakt is, ook als er tekst omheen staat, bijvoorbeeld "DHBKHKHH (DHBKHKHHXXX * If 11
    /// characters are required)": het eerste woord dat een BIC kan zijn. Anders de schoongemaakte tekst.
    /// </summary>
    public static string BicUit(string? tekst)
    {
        var schoon = Schoon(tekst);
        if (schoon.Length == 0 || BicGeldig(schoon)) return schoon;
        var woorden = Regex.Split((tekst ?? "").ToUpperInvariant(), "[^A-Z0-9]+");
        return woorden.FirstOrDefault(w => BicGeldig(w)) ?? schoon;
    }

    /// <summary>Het land van een BIC (letter 5 en 6), bv. HK voor DHBKHKHH.</summary>
    public static string BicLand(string? bic) => Schoon(bic) is { Length: >= 6 } b ? b[4..6] : "";

    /// <summary>
    /// Een rekeningnummer zonder IBAN, voor een bank in een land dat geen IBAN kent (Hong Kong, China, VS…): alleen
    /// letters en cijfers, 5-34 tekens, en de BIC hoort bij een land dat niet in de IBAN-lijst staat. Zo'n rekening kan
    /// niet via SEPA betaald worden, wel herkend en met de hand betaald.
    /// </summary>
    public static bool BuitenlandsRekeningnummer(string? nummer, string? bic)
    {
        var n = Schoon(nummer);
        if (n.Length < 5 || n.Length > 34 || !Regex.IsMatch(n, "^[A-Z0-9]+$") || Regex.IsMatch(n, "^[A-Z]{2}[0-9]{2}")) return false;
        var land = BicLand(bic);
        return BicGeldig(bic) && land.Length == 2 && !IbanLanden.Contains(land);
    }

    /// <summary>Landen die IBAN gebruiken: daar moet het een echte IBAN zijn (de lengtes hierboven plus de rest van de lijst).</summary>
    private static readonly HashSet<string> IbanLanden = new(new[]
    {
        "AD", "AE", "AL", "AZ", "BA", "BG", "BH", "BR", "BY", "CR", "CY", "DO", "EG", "FO", "GE", "GI", "GL", "GR", "GT", "HR",
        "IL", "IQ", "IS", "JO", "KW", "KZ", "LB", "LC", "LI", "LY", "MC", "MD", "ME", "MK", "MR", "MT", "MU", "PK", "PS", "QA",
        "RO", "RS", "SA", "SC", "SM", "ST", "SV", "TL", "TN", "TR", "UA", "VA", "VG", "XK",
    }.Concat(Lengtes.Keys));

    /// <summary>De grote Nederlandse banken: bankcode in de IBAN (positie 5-8) → BIC.</summary>
    private static readonly Dictionary<string, string> NlBanken = new()
    {
        ["ABNA"] = "ABNANL2A", ["INGB"] = "INGBNL2A", ["RABO"] = "RABONL2U", ["SNSB"] = "SNSBNL2A",
        ["ASNB"] = "ASNBNL21", ["RBRB"] = "RBRBNL21", ["TRIO"] = "TRIONL2U", ["KNAB"] = "KNABNL2H",
        ["BUNQ"] = "BUNQNL2A", ["FVLB"] = "FVLBNL22", ["HAND"] = "HANDNL2A", ["DEUT"] = "DEUTNL2A",
        ["NNBA"] = "NNBANL2G", ["BNPA"] = "BNPANL2A", ["COBA"] = "COBANL2X", ["ABNC"] = "ABNCNL2A",
    };

    /// <summary>BIC uit een (geldige) Nederlandse IBAN; null als de bank niet in de lijst staat of het geen NL-IBAN is.</summary>
    public static string? BicUitIban(string? iban)
    {
        var i = Schoon(iban);
        if (!i.StartsWith("NL") || !IbanGeldig(i)) return null;
        return NlBanken.TryGetValue(i[4..8], out var bic) ? bic : null;
    }
}
