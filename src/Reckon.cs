using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

// Everyday sums in words: splitting a bill, discounts, loans, grades, ages, days between, and what you need in the last exam.
static class Reckon
{
    static double N(string s) { return double.Parse(s.Replace(",", ""), CultureInfo.InvariantCulture); }
    static string M(double v) { return Money.Says((decimal)Math.Round(v, 2)); } static string P(double v) { return Math.Round(v, 2).ToString("0.##", CultureInfo.InvariantCulture); }
    const string Num = @"(\d[\d,]{0,14}(?:\.\d+)?)";
    // the monthly part of a loan: amount, yearly percent, months
    internal static double Emi(double much, double rate, int months) { double r = rate / 1200; return r == 0 ? much / months : much * r * Math.Pow(1 + r, months) / (Math.Pow(1 + r, months) - 1); }
    internal static int Age(DateTime born, DateTime now) { int y = now.Year - born.Year; return born.AddYears(y) > now ? y - 1 : y; }
    // each line: the glyph, the answer, what it is, and what Enter copies
    internal static List<string[]> Of(string q, DateTime today, bool dayFirst)
    {
        var l = new List<string[]>(); q = Regex.Replace(q.Trim().ToLowerInvariant(), @"\s+", " "); Action<string, string, string> add = (t, k, c) => l.Add(new[] { "\uE8EF", t, k, c }); Match m;
        if ((m = Regex.Match(q, "^split " + Num + @" (?:by|among|between|for|in) (\d{1,3})(?: people)?(?: (?:with|\+) (\d{1,2}(?:\.\d+)?)% ?(?:tip)?)?$")).Success) { double all = N(m.Groups[1].Value), tip = m.Groups[3].Success ? N(m.Groups[3].Value) : 0; int n = int.Parse(m.Groups[2].Value); if (n > 0) { all *= 1 + tip / 100; add(M(all / n) + " each" + (tip > 0 ? ", " + M(all) + " with the tip" : ""), n + " people", P(all / n)); } }
        else if ((m = Regex.Match(q, "^" + Num + @"% off (?:of )?" + Num + "$")).Success || (m = Regex.Match(q, "^" + Num + @" (?:minus|less|with) (\d+(?:\.\d+)?)%(?: off)?$")).Success) { bool first = q.Contains("% off ") && Regex.IsMatch(q, @"^[\d.,]+%"); double pc = N(m.Groups[first ? 1 : 2].Value), much = N(m.Groups[first ? 2 : 1].Value); if (pc <= 100) add(M(much * (1 - pc / 100)) + ", you save " + M(much * pc / 100), "Discount", P(much * (1 - pc / 100))); }
        else if ((m = Regex.Match(q, "^(?:change )?from " + Num + " to " + Num + "$")).Success) { double a = N(m.Groups[1].Value), b = N(m.Groups[2].Value); if (a > 0) add((b >= a ? "Up " : "Down ") + P(Math.Abs(b - a) / a * 100) + "%", "Change", P((b - a) / a * 100)); }
        else if ((m = Regex.Match(q, @"^(?:emi|loan) " + Num + @" (?:at )?(\d+(?:\.\d+)?)% (?:for |over )?(\d{1,3}) ?(months?|years?|m|y)$")).Success) { double much = N(m.Groups[1].Value), rate = N(m.Groups[2].Value); int mo = int.Parse(m.Groups[3].Value) * (m.Groups[4].Value[0] == 'y' ? 12 : 1); if (mo > 0 && mo <= 1200) { double e = Emi(much, rate, mo); add(M(e) + " a month, " + M(e * mo - much) + " interest in all", "Loan", P(e)); } }
        else if ((m = Regex.Match(q, @"^(?:cgpa|gpa|sgpa|average|avg|mean) ([\d., ]+)$")).Success) { var v = m.Groups[1].Value.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => { double d; return double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : double.NaN; }).ToList(); if (v.Count > 1 && !v.Any(double.IsNaN)) add("Average " + P(v.Average()) + ", from " + P(v.Min()) + " to " + P(v.Max()), v.Count + " numbers, sum " + P(v.Sum()), P(v.Average())); }
        else if ((m = Regex.Match(q, @"^need (\d{1,3}(?:\.\d+)?)%? (?:have|with|got) (\d{1,3}(?:\.\d+)?)%? (?:final|exam|last) (\d{1,2}(?:\.\d+)?)%$")).Success) { double goal = N(m.Groups[1].Value), have = N(m.Groups[2].Value), w = N(m.Groups[3].Value) / 100; if (w > 0) { double x = (goal - have * (1 - w)) / w; add(x > 100 ? "Not possible any more, it would take " + P(x) + "%" : x <= 0 ? "You have it already, whatever comes" : "You need " + P(x) + "% in the last exam", "It counts " + P(w * 100) + "%", P(x)); } }
        else if ((m = Regex.Match(q, @"^(?:age|born)(?: on| of)? (.+)$")).Success) { DateTime b; if (Past(m.Groups[1].Value, today, dayFirst, out b)) { int y = Age(b, today); var next = b.AddYears(y + 1); int d = (next - today).Days; add(y + (y == 1 ? " year" : " years") + " old, " + ((today - b).Days).ToString("#,0") + " days", b.AddYears(y) == today && y > 0 ? "Happy birthday!" : "Birthday in " + d + (d == 1 ? " day" : " days"), y.ToString()); } }
        else if ((m = Regex.Match(q, @"^days (?:from|between) (.+?) (?:to|and) (.+)$")).Success) { DateTime a, b; if (Any(m.Groups[1].Value, today, dayFirst, out a) && Any(m.Groups[2].Value, today, dayFirst, out b)) { int d = Math.Abs((b - a).Days), work = 0; var f = a < b ? a : b; for (int i = 0; i < d && i < 40000; i++) if (f.AddDays(i).DayOfWeek != DayOfWeek.Saturday && f.AddDays(i).DayOfWeek != DayOfWeek.Sunday) work++; add(d.ToString("#,0") + (d == 1 ? " day, " : " days, ") + d / 7 + " weeks" + (d % 7 > 0 ? " and " + d % 7 : ""), work + " of them Monday to Friday", d.ToString()); } }
        else if ((m = Regex.Match(q, @"^bmi (\d{2,3}(?:\.\d+)?) ?kg (\d{2,3}(?:\.\d+)?) ?cm$")).Success) { double h = N(m.Groups[2].Value) / 100; if (h > .4) add("BMI " + P(N(m.Groups[1].Value) / (h * h)), "Weight for height, for adults", P(N(m.Groups[1].Value) / (h * h))); }
        else if ((m = Regex.Match(q, "^roman (\\d{1,4})$")).Success) { int v = int.Parse(m.Groups[1].Value); if (v > 0 && v < 4000) { string r = Roman(v); add(v + " is " + r, "Roman numerals", r); } }
        return l;
    }
    internal static string Roman(int v) { string r = ""; int[] n = { 1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1 }; string[] s = { "M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I" }; for (int i = 0; i < n.Length; i++) while (v >= n[i]) { r += s[i]; v -= n[i]; } return r; }
    // a day with its year, or one that BigDays reads (the next one of that name)
    static bool Any(string s, DateTime today, bool dayFirst, out DateTime d) { return BigDays.Date(s, today, dayFirst, out d); }
    static bool Past(string s, DateTime today, bool dayFirst, out DateTime d) { return BigDays.Date(s, today, dayFirst, out d) && d <= today && d.Year > 1890 && Regex.IsMatch(s, @"\d{4}"); }
    public static IEnumerable<Orders.Order> Say(string q) { return Of(q, DateTime.Today, BigDays.DayFirst).Select(x => new Orders.Order { Glyph = x[0], Text = x[1], Kind = x[2] + ", Enter copies", Act = () => Quick.Copy(x[3], false) }); }
}
