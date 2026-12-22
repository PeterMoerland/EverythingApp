namespace EverythingApp.Services;

/// <summary>Bedragen en getallen uit een invoerveld lezen.</summary>
public static class Bedragen
{
    /// <summary>
    /// Een bedrag uit een invoerveld. Nederlandse notatie is de norm ("1.250,00"),
    /// maar geplakte tekst uit een PDF staat er soms Engels in ("1,250.00").
    /// Het láátste scheidingsteken is het decimaalteken; de rest is duizendtal.
    ///
    /// Blind de punt door een komma vervangen zou fataal zijn: van "1.250" wordt
    /// dan € 1,25 in plaats van € 1250.
    /// </summary>
    public static decimal? Lees(string tekst)
    {
        var s = tekst.Replace("€", "").Replace("%", "").Replace(" ", "").Replace(" ", "").Trim();
        if (s.Length == 0) return null;
        if (s[0] == '=') return Reken(s[1..]);       // een som, zoals in Excel: =1146/30 (wens Peter 22-12-2026)

        int komma = s.LastIndexOf(','), punt = s.LastIndexOf('.');

        if (komma >= 0 && punt >= 0)
            s = komma > punt ? s.Replace(".", "").Replace(',', '.')    // 1.250,00
                             : s.Replace(",", "");                      // 1,250.00
        else if (komma >= 0) s = s.Replace(',', '.');
        else if (punt >= 0)
        {
            // Alleen een punt: decimaalteken ("2.02", "12.5", "0.125"), behalve als het er
            // uitziet als een duizendtalscheiding: precies drie cijfers achter elke punt en
            // een getal ervoor dat niet 0 is ("1.250", "12.500.000").
            var delen = s.TrimStart('-', '+').Split('.');
            var duizendtal = delen.Length >= 2 && delen.Skip(1).All(d => d.Length == 3)
                             && delen[0].Length is >= 1 and <= 3 && delen[0].TrimStart('0').Length > 0;
            if (duizendtal || delen.Length > 2) s = s.Replace(".", "");
        }

        return decimal.TryParse(s,
            System.Globalization.NumberStyles.AllowLeadingSign |
            System.Globalization.NumberStyles.AllowDecimalPoint,
            System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    /// <summary>
    /// Rekent een som uit: getallen (komma of punt, zoals <see cref="Lees"/>), + - * / (ook x en :) en haakjes, met de
    /// gewone voorrang (eerst haakjes, dan * en /, dan + en -), afgerond op 4 decimalen. Fout in de som of delen door nul = null.
    /// </summary>
    public static decimal? Reken(string som)
    {
        try
        {
            var p = new Rekenaar(som.Replace(" ", ""));
            var uitkomst = p.Optelling();
            return p.Klaar ? Math.Round(uitkomst, 4, MidpointRounding.AwayFromZero) : null;   // 4 decimalen, zoals de prijzen getoond worden
        }
        catch (Exception ex) when (ex is FormatException or DivideByZeroException or OverflowException) { return null; }
    }

    private sealed class Rekenaar(string s)
    {
        private int _i;
        public bool Klaar => _i == s.Length;

        public decimal Optelling()
        {
            var v = Vermenigvuldiging();
            while (_i < s.Length && s[_i] is '+' or '-')
            {
                var op = s[_i++];
                var r = Vermenigvuldiging();
                v = op == '+' ? v + r : v - r;
            }
            return v;
        }

        private decimal Vermenigvuldiging()
        {
            var v = Factor();
            while (_i < s.Length && s[_i] is '*' or '/' or 'x' or 'X' or ':')
            {
                var op = s[_i++];
                var r = Factor();
                v = op is '/' or ':' ? v / r : v * r;
            }
            return v;
        }

        private decimal Factor()
        {
            if (_i >= s.Length) throw new FormatException();
            if (s[_i] == '-') { _i++; return -Factor(); }
            if (s[_i] == '+') { _i++; return Factor(); }
            if (s[_i] == '(')
            {
                _i++;
                var v = Optelling();
                if (_i >= s.Length || s[_i] != ')') throw new FormatException();
                _i++;
                return v;
            }
            var begin = _i;
            while (_i < s.Length && (char.IsDigit(s[_i]) || s[_i] is ',' or '.')) _i++;
            if (_i == begin) throw new FormatException();
            return Lees(s[begin.._i]) ?? throw new FormatException();
        }
    }
}
