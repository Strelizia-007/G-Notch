using System;
using System.Linq;
using WF = System.Windows.Forms;

// What the closed notch and Horizon's dock bar show. Each thing can be in one of them, in both or in neither (Settings > Notch > What shows where).
static class Shown
{
    public class Spot { public string Id, Name, Short, Glyph, Says; public bool Top, Bar, CanTop = true, CanBar = true; }   // Top, Bar: as long as you haven't chosen
    public static readonly Spot[] All =
    {
        new Spot { Id = "clock", Glyph = "\uE823", Name = "Time", Top = true }, new Spot { Id = "date", Glyph = "\uE787", Name = "Date" }, new Spot { Id = "zone", Glyph = "\uE774", Short = "World", Name = "World clock", Says = "The time of the first place in Settings, World clock.", CanBar = false }, new Spot { Id = "weather", Glyph = "\uE706", Name = "Weather", Top = true },
        new Spot { Id = "battery", Glyph = "\uE83F", Name = "Battery", Bar = true }, new Spot { Id = "wifi", Glyph = "\uE701", Name = "Wi-Fi", Bar = true }, new Spot { Id = "sound", Glyph = "\uE767", Name = "Volume", Bar = true }, new Spot { Id = "notes", Glyph = "\uEA8F", Short = "Bell", Name = "Notifications", Bar = true },
        new Spot { Id = "buds", Glyph = "\uE7F6", Short = "Earbuds", Name = "Headphones", Says = "Their battery, while they are connected.", Top = true, Bar = true }, new Spot { Id = "song", Glyph = "\uE8D6", Name = "Song", Says = "The notch always shows the song that is playing.", Bar = true, CanTop = false },
        new Spot { Id = "apps", Glyph = "\uE71D", Short = "Apps", Name = "Background apps", Says = "The notch has them on its open page.", Bar = true, CanTop = false }
    };
    static Spot Of(string id) { return All.First(s => s.Id == id); }
    // Classic never had the weather in the closed notch, and always its battery
    public static bool Top(string id) { bool d = Of(id).Top; if (!Notch.Mini) d = id == "battery" || d && id != "weather"; return Settings.Bool("top." + id, d); }
    public static bool Bar(string id) { return Settings.Bool("bar." + id, Of(id).Bar); }

    // glyphs and words, the same in both places
    public static string BatteryGlyph(double part, bool charging) { return ((char)((charging ? 0xEBAB : 0xEBA0) + Math.Max(0, Math.Min(10, (int)(part * 100) / 10)))).ToString(); }
    public static bool HasBattery { get { var p = WF.SystemInformation.PowerStatus; return !p.BatteryChargeStatus.HasFlag(WF.BatteryChargeStatus.NoSystemBattery) && p.BatteryLifePercent <= 1; } }
    static DateTime asked; static bool online = true;
    public static string NetGlyph { get { if (DateTime.UtcNow - asked > TimeSpan.FromSeconds(5)) { asked = DateTime.UtcNow; online = System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable(); } return online ? "\uE701" : "\uF384"; } }
    public static string SoundGlyph(double v, bool muted) { return muted ? "\uE74F" : v < .34 ? "\uE993" : v < .67 ? "\uE994" : "\uE995"; }
}
