using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

// What Claude Code is doing on this PC: working, done, or waiting for you. Claude Code itself says so, through "hooks" in its settings
// file; each one hands its message to this PC only (127.0.0.1). Nothing is stored, and nothing is ever sent back to Claude.
static class ClaudeCode
{
    public class Session { public string Id, Folder, Ask, File; public State Now; public DateTime Since, Seen; }
    public enum State { Working, Waiting, Done }
    const int Port = 47619; static Http srv; static readonly Dictionary<string, Session> all = new Dictionary<string, Session>();   // touched on the UI thread only
    public static event Action Changed;
    public static bool On { get { return Settings.Bool("claude.on", false); } }
    public static List<Session> List { get { return all.Values.OrderBy(s => s.Now == State.Waiting ? 0 : s.Now == State.Working ? 1 : 2).ThenByDescending(s => s.Since).ToList(); } }
    internal static string SettingsFile { get { string d = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR"); return Path.Combine(string.IsNullOrEmpty(d) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude") : d, "settings.json"); } }
    public static bool Installed { get { return Directory.Exists(Path.GetDirectoryName(SettingsFile)); } }

    public static void Start() { Settings.Changed += Sync; Sync(); }
    static void Sync()
    {
        bool want = On && Settings.Enabled; if (want == (srv != null)) return;
        if (!want) { srv.Stop(); srv = null; all.Clear(); if (Changed != null) Changed(); return; }
        try { srv = new Http(IPAddress.Loopback, Port, "claude", Answer); } catch (Exception e) { App.Log("claude: " + e.Message); }
    }
    // the switch: writes the hooks or takes them out again. False: the file couldn't be changed, and nothing was
    public static bool Switch(bool on)
    {
        try
        {
            if (on && Settings.Get("claude.key", "").Length != 20) Settings.Set("claude.key", Http.Secret());
            string f = SettingsFile, was = System.IO.File.Exists(f) ? System.IO.File.ReadAllText(f) : "{}", now = Merge(was, on ? Settings.Get("claude.key", "") : null);
            if (now != null && (on || System.IO.File.Exists(f)))
            {
                string tmp = f + ".gnotch"; System.IO.File.WriteAllText(tmp, now, new UTF8Encoding(false));
                if (System.IO.File.Exists(f)) { System.IO.File.Copy(f, Path.Combine(Settings.DataDir, "claude-settings-before.json"), true); System.IO.File.Replace(tmp, f, null); } else System.IO.File.Move(tmp, f);   // the version before stays in G-Notch's data folder
            }
            Settings.Set("claude.on", on); return true;
        }
        catch (Exception e) { App.Log("claude settings: " + e.Message); return false; }
    }

    static readonly string[][] Events = { new[] { "UserPromptSubmit", null }, new[] { "Stop", null }, new[] { "StopFailure", null }, new[] { "SessionEnd", null }, new[] { "PreToolUse", "AskUserQuestion|ExitPlanMode" }, new[] { "Notification", "permission_prompt|elicitation_dialog|elicitation_url_dialog|agent_needs_input" } };
    const string Mark = "http://127.0.0.1:47619/claude?k=";
    // the settings with our hooks in them (key), or without (null). Everything else stays; null: nothing to change
    internal static string Merge(string json, string key)
    {
        var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; var root = json.Trim().Length == 0 ? new Dictionary<string, object>() : js.DeserializeObject(json) as Dictionary<string, object>; if (root == null) throw new InvalidDataException("not a settings file");
        object o; var hooks = root.TryGetValue("hooks", out o) ? o as Dictionary<string, object> : new Dictionary<string, object>(); if (hooks == null) throw new InvalidDataException("hooks has an unknown form"); bool changed = false;
        foreach (var ev in hooks.Keys.ToList())
        {
            var groups = hooks[ev] as object[]; if (groups == null) continue; var keep = new List<object>(); bool mine = false;
            foreach (var g in groups)
            {
                var d = g as Dictionary<string, object>; var list = d != null && d.TryGetValue("hooks", out o) ? o as object[] : null; if (list == null) { keep.Add(g); continue; }
                var rest = list.Where(h => !Ours(h)).ToArray(); if (rest.Length == list.Length) { keep.Add(g); continue; } mine = true; if (rest.Length > 0) { d["hooks"] = rest; keep.Add(d); }
            }
            if (!mine) continue; changed = true; if (keep.Count > 0) hooks[ev] = keep.ToArray(); else hooks.Remove(ev);
        }
        if (key != null)
        {
            string curl = Path.Combine(Environment.SystemDirectory, "curl.exe"); changed = true;   // in the background, 2 s at most: Claude never waits for it, and a closed G-Notch causes no message
            foreach (var e in Events)
            {
                var g = new Dictionary<string, object>(); if (e[1] != null) g["matcher"] = e[1];
                g["hooks"] = new object[] { new Dictionary<string, object> { { "type", "command" }, { "command", curl }, { "args", new object[] { "-s", "-m", "2", "--noproxy", "*", "-H", "Content-Type: application/json", "-H", "Expect:", "--data-binary", "@-", Mark + key } }, { "async", true } } };
                hooks[e[0]] = (hooks.TryGetValue(e[0], out o) && o is object[] ? (object[])o : new object[0]).Concat(new object[] { g }).ToArray();
            }
        }
        if (!changed) return null; if (hooks.Count > 0) root["hooks"] = hooks; else root.Remove("hooks"); var sb = new StringBuilder(); Write(root, sb, 0, js); return sb.Append('\n').ToString();
    }
    static bool Ours(object h) { var d = h as Dictionary<string, object>; object a; return d != null && d.TryGetValue("args", out a) && a is object[] && ((object[])a).Any(x => x is string && ((string)x).StartsWith(Mark)); }
    static void Write(object v, StringBuilder sb, int deep, JavaScriptSerializer js)
    {
        var d = v as Dictionary<string, object>; var a = v as object[]; string pad = "\n" + new string(' ', deep * 2 + 2), end = "\n" + new string(' ', deep * 2); bool first = true;
        if (d != null) { if (d.Count == 0) { sb.Append("{}"); return; } sb.Append('{'); foreach (var p in d) { sb.Append(first ? "" : ",").Append(pad).Append(Str(p.Key)).Append(": "); Write(p.Value, sb, deep + 1, js); first = false; } sb.Append(end).Append('}'); }
        else if (a != null) { if (a.Length == 0) { sb.Append("[]"); return; } sb.Append('['); foreach (var x in a) { sb.Append(first ? "" : ",").Append(pad); Write(x, sb, deep + 1, js); first = false; } sb.Append(end).Append(']'); }
        else if (v is string) sb.Append(Str((string)v)); else sb.Append(js.Serialize(v));
    }
    // as people write it: the serializer turns & < > ' into codes
    static string Str(string s)
    {
        var sb = new StringBuilder("\""); foreach (char c in s) if (c == '"' || c == '\\') sb.Append('\\').Append(c); else if (c == '\n') sb.Append("\\n"); else if (c == '\r') sb.Append("\\r"); else if (c == '\t') sb.Append("\\t"); else if (c < 32 || char.IsSurrogate(c)) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c);
        return sb.Append('"').ToString();
    }

    static Http.Res Answer(Http.Req q, IPAddress from)
    {
        if (q.Method != "POST" || q.Path != "/claude" || q.Head.ContainsKey("Origin") || !Http.Same(q.Q("k"), Settings.Get("claude.key", ""))) return Http.Res.No(403);   // a web page always sends an Origin
        var d = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(q.Text(4 << 20)) as Dictionary<string, object>; if (d == null) return Http.Res.No(400);
        App.UI.BeginInvoke(new Action(() => Heard(d))); return new Http.Res();
    }
    internal static void Heard(Dictionary<string, object> d)
    {
        Func<string, string> get = k => { object o; return d.TryGetValue(k, out o) ? o as string ?? "" : ""; }; string id = get("session_id"), ev = get("hook_event_name"); if (id.Length == 0) return;
        if (ev == "SessionEnd") { if (all.Remove(id) && Changed != null) Changed(); return; }
        Session s; if (!all.TryGetValue(id, out s)) all[id] = s = new Session { Id = id, Ask = "", Since = DateTime.Now }; if (all.Count > 40) all.Remove(all.Values.OrderBy(x => x.Seen).First().Id);
        s.Folder = get("cwd").TrimEnd('\\', '/').Split('\\', '/').Last(); s.File = get("transcript_path"); s.Seen = DateTime.Now; string name = s.Folder.Length > 0 ? s.Folder : "Claude Code";
        if (ev == "UserPromptSubmit") { s.Now = State.Working; s.Since = DateTime.Now; string ask = System.Text.RegularExpressions.Regex.Replace(get("prompt"), @"\s+", " ").Trim(); s.Ask = ask.Length > 90 ? ask.Substring(0, 88) + "\u2026" : ask; }
        else if (ev == "PreToolUse" || ev == "Notification") { if (s.Now != State.Waiting && !InFront()) Notify.Own("germu.claude", "Claude needs your answer", name, Tuple.Create<string, Action>("Open", Open)); s.Now = State.Waiting; }
        else if (ev == "Stop" || ev == "StopFailure")
        {
            var took = DateTime.Now - s.Since; bool worked = s.Now != State.Done; s.Now = State.Done; s.Since = DateTime.Now;
            if (worked && took.TotalSeconds > 10 && !InFront()) Notify.Own("germu.claude", ev == "Stop" ? "Claude is done" : "Claude stopped with an error", name + ", " + Took(took), Tuple.Create<string, Action>("Open", Open));
        }
        if (Changed != null) Changed();
    }
    // once a second, from the notch. An answered question and a stopped session send no message, but the conversation file shows both
    public static void Tick(DateTime now)
    {
        bool say = false;
        foreach (var s in all.Values.ToList())
        {
            if (s.Now == State.Done) { if ((now - s.Since).TotalHours > 12) { all.Remove(s.Id); say = true; } continue; } if (now.Second % 3 != 0) continue;
            DateTime wrote; try { wrote = System.IO.File.GetLastWriteTime(s.File); } catch (Exception) { wrote = s.Seen; }
            if (s.Now == State.Waiting) { if (wrote > s.Seen.AddSeconds(3)) { s.Now = State.Working; say = true; } } else if ((now - (wrote > s.Seen ? wrote : s.Seen)).TotalMinutes > 15) { s.Now = State.Done; s.Since = now; say = true; }   // shortcut: stopped with Esc shows as working for up to 15 min, add the Interrupt hook if that bothers
        }
        if (say && Changed != null) Changed();
    }
    // for the closed notch: "" when nothing is going on
    public static string Says { get { int w = all.Values.Count(s => s.Now == State.Waiting), n = all.Values.Count(s => s.Now == State.Working); return w > 0 ? "Answer" : n == 0 ? "" : n > 1 ? n.ToString() : Took(DateTime.Now - all.Values.First(s => s.Now == State.Working).Since); } }
    public static bool Waits { get { return all.Values.Any(s => s.Now == State.Waiting); } }
    internal static string Took(TimeSpan t) { return t.TotalSeconds < 60 ? (int)t.TotalSeconds + "s" : t.TotalMinutes < 60 ? (int)t.TotalMinutes + "m" : (int)t.TotalHours + "h " + t.Minutes + "m"; }
    static readonly string[] Homes = { "claude", "windowsterminal", "code", "cursor", "powershell", "pwsh", "cmd", "wezterm-gui", "alacritty" };
    static bool InFront() { try { uint pid; Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid); using (var p = System.Diagnostics.Process.GetProcessById((int)pid)) return Homes.Contains(p.ProcessName.ToLowerInvariant()); } catch (Exception) { return false; } }
    // shortcut: brings the first app that can hold a session, not the exact tab, until Claude Code tells which window it runs in
    public static void Open() { foreach (var n in Homes) foreach (var p in System.Diagnostics.Process.GetProcessesByName(n)) using (p) if (p.MainWindowHandle != IntPtr.Zero) { DockBar.Bring(p.MainWindowHandle); return; } }
}

class ClaudePanel : DropPanel
{
    readonly StackPanel rows = new StackPanel(); readonly DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    public ClaudePanel() : base(400)
    {
        Body.Children.Add(Kit.Title("Claude Code")); Body.Children.Add(rows); Action draw = Draw; ClaudeCode.Changed += draw; t.Tick += (s, e) => Draw(); t.Start(); Closed += (s, e) => { t.Stop(); ClaudeCode.Changed -= draw; }; Draw();
    }
    void Draw()
    {
        rows.Children.Clear(); var list = ClaudeCode.List;
        if (list.Count == 0) { var none = UI.Text("Quiet. A session shows here with your next message in Claude Code.", 13, UI.Grey, FontWeights.Normal); none.TextWrapping = TextWrapping.Wrap; none.Margin = new Thickness(2, 0, 2, 8); rows.Children.Add(none); return; }
        foreach (var s in list.Take(8))
        {
            bool waits = s.Now == ClaudeCode.State.Waiting, works = s.Now == ClaudeCode.State.Working; var line = new DockPanel(); string says = waits ? "Needs your answer" : works ? "Working, " + ClaudeCode.Took(DateTime.Now - s.Since) : "Done " + ClaudeCode.Took(DateTime.Now - s.Since) + " ago";
            var state = UI.Text(says, 12, waits ? UI.B(0xFFFFB454) : works ? UI.Accent : UI.Grey, FontWeights.SemiBold); state.VerticalAlignment = VerticalAlignment.Center; state.Margin = new Thickness(10, 0, 0, 0); DockPanel.SetDock(state, Dock.Right); line.Children.Add(state);
            var words = new StackPanel(); words.Children.Add(UI.Text(s.Folder.Length > 0 ? s.Folder : "Claude Code", 13.5, UI.White, FontWeights.SemiBold)); if (s.Ask.Length > 0) { var ask = UI.Text(s.Ask, 12, UI.Grey, FontWeights.Normal); ask.TextTrimming = TextTrimming.CharacterEllipsis; words.Children.Add(ask); } line.Children.Add(words);
            var row = new Tap { Background = UI.Tile, CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 8), Child = line }; row.Cursor = System.Windows.Input.Cursors.Hand; row.Hands.Press = () => { Close(); ClaudeCode.Open(); }; row.Hands.Give(row, 14, UI.Accent); row.MouseLeftButtonUp += (a, b) => row.Hands.Press(); rows.Children.Add(row);
        }
    }
}
