using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Windows.Devices.Geolocation;

// Open-Meteo (free, no key). Location: Windows location if allowed, named by bigdatacloud.net; else the city of your IP (ipwho.is), which can be a district away.
static class Weather
{
    public static double Temp = double.NaN, Max, Min;
    public static int Code;
    public static string City = ""; public static double Lat = double.NaN, Lon, Utc;   // Utc: hours that place's clock is ahead of UTC
    static string chosen = "", named = "";   // named: the coordinates City was looked up for
    public static List<Tuple<DateTime, int, double, double>> Days = new List<Tuple<DateTime, int, double, double>>();
    public static event Action Changed;
    static DateTime fetched = DateTime.MinValue;
    static bool busy;

    public static string Summary()
    {
        if (double.IsNaN(Temp)) return "";
        return Describe(Code) + " " + Math.Round(Temp) + "°" + (City.Length > 0 ? " · " + City : "");
    }

    public static void RefreshIfOld()
    {
        if (double.IsNaN(Lat)) Known(); if (busy || Settings.Get("weather.city", "") == chosen && DateTime.Now - fetched < TimeSpan.FromMinutes(30)) return;
        busy = true;
        Fetch().ContinueWith(t => { busy = false; if (t.Exception != null) App.Log("weather failed: " + t.Exception.InnerException.Message); });
    }

    // the place of last time, so prayer times are there without internet
    internal static void Known()
    {
        var p = Settings.Get("weather.at", "").Split(' '); double a, b, c; var n = System.Globalization.NumberStyles.Float; var i = System.Globalization.CultureInfo.InvariantCulture;
        if (p.Length == 3 && double.TryParse(p[0], n, i, out a) && double.TryParse(p[1], n, i, out b) && double.TryParse(p[2], n, i, out c)) { Lat = a; Lon = b; Utc = c; }
    }

    static async Task Fetch()
    {
        double lat = double.NaN, lon = double.NaN; string city = "", mine = Settings.Get("weather.city", "");
        if (mine.Length > 0) using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) }) { var p = await World.Find(http, mine); if (p != null) { lat = p.Lat; lon = p.Lon; city = p.Name; } }
        if (city.Length == 0) try
        {
            if (await WinRt.Run(Geolocator.RequestAccessAsync()) == GeolocationAccessStatus.Allowed)
            {
                var pos = await WinRt.Run(new Geolocator().GetGeopositionAsync(TimeSpan.FromHours(1), TimeSpan.FromSeconds(10)));
                lat = pos.Coordinate.Point.Position.Latitude; lon = pos.Coordinate.Point.Position.Longitude;
            }
        }
        catch (Exception) { }   // location off or timed out: fall back to IP
        if (city.Length == 0 && double.IsNaN(lat) && named.Length > 0 && chosen == mine) { lat = Lat; lon = Lon; }   // no answer this time: where Windows last said you are beats the IP
        string here = city.Length > 0 || double.IsNaN(lat) ? "" : string.Format(System.Globalization.CultureInfo.InvariantCulture, "latitude={0:F2}&longitude={1:F2}", lat, lon);
        var js = new JavaScriptSerializer();
        using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) })
        {
            if (here.Length > 0)
            {
                if (here == named) city = City;
                else try { city = District(js.Deserialize<Dictionary<string, object>>(await http.GetStringAsync("https://api.bigdatacloud.net/data/reverse-geocode-client?localityLanguage=en&" + here))); }
                catch (Exception e) { App.Log("place name: " + e.Message); }   // no name is better than a wrong one; asked again next time
            }
            else if (city.Length == 0)
            {
                var ip = js.Deserialize<Dictionary<string, object>>(await http.GetStringAsync("https://ipwho.is/?fields=city,latitude,longitude"));
                city = ip.ContainsKey("city") ? (string)ip["city"] : "";
                lat = Convert.ToDouble(ip["latitude"]); lon = Convert.ToDouble(ip["longitude"]);
            }
            string url = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "https://api.open-meteo.com/v1/forecast?latitude={0:F2}&longitude={1:F2}&current=temperature_2m,weather_code&daily=weather_code,temperature_2m_max,temperature_2m_min,uv_index_max&timezone=auto&forecast_days=5", lat, lon);
            var w = js.Deserialize<Dictionary<string, object>>(await http.GetStringAsync(url));
            var cur = (Dictionary<string, object>)w["current"];
            var daily = (Dictionary<string, object>)w["daily"];
            var days = new List<Tuple<DateTime, int, double, double>>();
            var t = (ArrayList)daily["time"]; var c = (ArrayList)daily["weather_code"]; var hi = (ArrayList)daily["temperature_2m_max"]; var lo = (ArrayList)daily["temperature_2m_min"];
            for (int i = 0; i < t.Count; i++) days.Add(Tuple.Create(DateTime.Parse((string)t[i], System.Globalization.CultureInfo.InvariantCulture), Convert.ToInt32(c[i]), Convert.ToDouble(hi[i]), Convert.ToDouble(lo[i])));
            App.UI.BeginInvoke(new Action(() =>
            {
                Temp = Convert.ToDouble(cur["temperature_2m"]); Code = Convert.ToInt32(cur["weather_code"]);
                City = city; chosen = mine; named = city.Length > 0 ? here : "";
                Lat = lat; Lon = lon; Utc = Convert.ToDouble(w["utc_offset_seconds"]) / 3600; string at = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:F2} {1:F2} {2}", lat, lon, Utc); if (at != Settings.Get("weather.at", "")) Settings.Set("weather.at", at);
                Air.UvMax = Air.Most(daily); Days = days; if (days.Count > 0) { Max = days[0].Item3; Min = days[0].Item4; }
                fetched = DateTime.Now;
                if (Changed != null) Changed();
            }));
            await Air.Fetch(http, lat, lon, () => { if (Changed != null) Changed(); });
        }
    }

    // The district where a country has them (India), else the city.
    internal static string District(Dictionary<string, object> r)
    {
        object info, list; var parts = r.TryGetValue("localityInfo", out info) && ((Dictionary<string, object>)info).TryGetValue("administrative", out list) ? (ArrayList)list : new ArrayList();
        foreach (Dictionary<string, object> a in parts) { string n = a["name"] as string; if (Convert.ToInt32(a["adminLevel"]) == 5 && n != null && n.EndsWith(" district")) return n.Substring(0, n.Length - 9); }
        foreach (var k in new[] { "city", "locality", "principalSubdivision" }) { object v; if (r.TryGetValue(k, out v) && !string.IsNullOrEmpty(v as string)) return (string)v; }
        return "";
    }

    // WMO weather codes, as Open-Meteo returns them.
    public static string Describe(int c)
    {
        if (c == 0) return "Clear";
        if (c <= 2) return "Partly cloudy";
        if (c == 3) return "Cloudy";
        if (c <= 48) return "Fog";
        if (c <= 57) return "Drizzle";
        if (c <= 67) return "Rain";
        if (c <= 77) return "Snow";
        if (c <= 82) return "Showers";
        return "Thunderstorm";
    }

    public static string Icon(int c)
    {
        if (c == 0) return "\uE706";        // sun (brightness glyph)
        if (c <= 3) return "\uE753";        // cloud
        if (c <= 48) return "\uE753";
        if (c <= 82) return "\uE753";       // shortcut: the icon font has no rain glyph, so rain shows a cloud (the text says "Rain")
        return "\uE945";                    // lightning
    }
}
