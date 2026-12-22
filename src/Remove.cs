using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;

// Settings > General > Danger zone: gives Windows back everything G-Notch changed, then deletes G-Notch and its data.
// Only G-Notch's own files go. When its folder also holds other things, its subfolders go to the Recycle Bin instead of
// being erased: a "docs" or "data" folder there might have been yours first.
static class Remove
{
    static readonly string[] Own = { "data", "docs", "effects", "extension", "lively", "phone", "src", "thumbs", "wallpapers", ".github", ".gitignore", "GermuNotch.exe", "Microsoft.Web.WebView2.Core.dll", "WebView2Loader.dll", "app.manifest", "build.ps1", "germu.ico", "germu.log", "taskbar-state.txt", "dock.off",
        "README.md", "CHANGELOG.md", "LICENSE", "CONTRIBUTING.md", "CODE_OF_CONDUCT.md", "SECURITY.md", "THIRD-PARTY-NOTICES.md" };

    public const string Says = "This gives Windows back its taskbar, wallpaper and colours, and then deletes for good:\n\n\u2022 the app\n\u2022 your settings, tasks, notes and reminders\n\u2022 downloaded wallpapers and videos\n\u2022 the start-up entry and shortcuts\n\u2022 the phone sharing and frame rate permissions, if you gave them (Windows asks you to confirm)\n\nFiles from your phone in Downloads stay.\nChrome keeps the G-Notch helper until you remove it on its Extensions page.\n\nThis can't be undone. Delete everything?";

    public static void Everything()
    {
        Action<string, Action> step = (what, f) => { try { f(); } catch (Exception e) { App.Log("remove: " + what + ": " + e.Message); } };
        // what needs an administrator first: if you say no, those permissions stay and the rest still goes
        string admin = (Phone.Allowed_() ? "Get-NetFirewallRule -DisplayName '" + Phone.RuleName + "' -ErrorAction SilentlyContinue | Remove-NetFirewallRule;" : "") + (Fps.Granted ? Fps.Command(false) : "");
        if (admin.Length > 0) step("permissions", () => Admin.Run(admin, true));
        step("off", () => App.SetEnabled(false));
        step("Claude Code", () => { if (ClaudeCode.On) ClaudeCode.Switch(false); });
        step("start-up", () => { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)) if (k != null) k.DeleteValue("GermuNotch", false); });
        step("sign-in task", () => { var p = Process.Start(new ProcessStartInfo("schtasks.exe", "/Delete /TN GermuNotch /F") { CreateNoWindow = true, UseShellExecute = false }); p.WaitForExit(10000); });
        step("widgets key", () => { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Internet Explorer\Main\FeatureControl\FEATURE_BROWSER_EMULATION", true)) if (k != null) k.DeleteValue("GermuNotch.exe", false); });
        step("lock screen", () => { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", true)) if (k != null) k.SetValue("RotatingLockScreenEnabled", 1, RegistryValueKind.DWord); });
        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        foreach (var dir in new[] { @"Microsoft\Windows\Start Menu\Programs", @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar" }) step("shortcut", () => File.Delete(Path.Combine(roaming, dir, App.FullName + ".lnk")));
        step("colour", () => Theme.SetWindowsAccent(System.Drawing.Color.FromArgb(0, 120, 212)));
        step("wallpaper", () => Native.SystemParametersInfo(0x0014, 0, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Web\Wallpaper\Windows\img0.jpg"), 3));
        step("files", () => Files(Wallpaper.Root, Process.GetCurrentProcess().Id));
        System.Windows.Application.Current.Shutdown();
    }

    // A program can't delete itself, so Windows' own PowerShell does it once G-Notch has closed (some files stay open a little longer: it tries for 20 s).
    internal static Process Files(string root, int waitFor)
    {
        root = Path.GetFullPath(root).TrimEnd('\\'); if (!File.Exists(Path.Combine(root, "GermuNotch.exe")) || Path.GetPathRoot(root).TrimEnd('\\') == root) throw new InvalidOperationException("not G-Notch's folder: " + root);
        bool alone = Directory.GetFileSystemEntries(root).All(f => Own.Contains(Path.GetFileName(f), StringComparer.OrdinalIgnoreCase));
        Func<string, string> q = s => "'" + s.Replace("'", "''") + "'";
        string cmd = (waitFor == 0 ? "" : "Wait-Process -Id " + waitFor + " -Timeout 20 -ErrorAction SilentlyContinue;") + "Add-Type -AssemblyName Microsoft.VisualBasic; $all = @(" + string.Join(",", Own.Select(n => q(Path.Combine(root, n)))) + ");"
            + "for ($i = 0; $i -lt 20; $i++) { $left = @($all | Where-Object { Test-Path -LiteralPath $_ }); if (-not $left) { break }; foreach ($f in $left) { "
            + (alone ? "" : "if (Test-Path -LiteralPath $f -PathType Container) { try { [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteDirectory($f, 'OnlyErrorDialogs', 'SendToRecycleBin') } catch { }; continue }; ")
            + "Remove-Item -LiteralPath $f -Recurse -Force -ErrorAction SilentlyContinue }; Start-Sleep 1 };"
            + "if (-not (Get-ChildItem -LiteralPath " + q(root) + " -Force)) { Remove-Item -LiteralPath " + q(root) + " -Force }";
        return Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -WindowStyle Hidden -EncodedCommand " + Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(cmd))) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() });
    }
}
