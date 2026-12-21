# Getting started

> From download to a running notch in a minute.

## At a glance

| | |
|---|---|
| **System** | Windows 11, 64-bit |
| **Needs** | .NET Framework 4.8 and the WebView2 runtime, both part of Windows 11 |
| **Installer** | None. The app runs from its own folder |
| **Administrator rights** | Not needed, except once for the optional phone sharing rule |

## Install

1. Download this repository (**Code**, then **Download ZIP**) and unpack it to a folder you can write to.
2. Run `GermuNotch.exe`. The settings window opens and the notch appears at the top of the screen.
3. In **General**, turn on **Start when I sign in** if you want it every day.

> [!NOTE]
> The program is not code-signed, so Windows SmartScreen may warn you the first time. If you prefer, [build it yourself](building.md) from the source.

## First steps

- Rest the cursor on the notch to open it.
- Press **Alt+Space** for Control Center.
- Pick your colour in **Appearance**; everything follows it.
- Turn the dock off in **Dock** if you want to keep the Windows taskbar.

## Update

Quit G-Notch from its tray icon, replace the files, and start it again. Keep the `data` folder: it holds your settings, tasks and notes.

## Remove

1. In **General**, turn off **Start when I sign in**, then turn off **G-Notch**. The Windows taskbar and volume pop-up come back.
2. Right-click the tray icon and choose **Quit G-Notch**.
3. If you used phone sharing, remove its firewall rule in PowerShell as administrator:

   ```powershell
   Remove-NetFirewallRule -DisplayName "G-Notch phone sharing"
   ```
4. Delete the folder.

---

[All pages](README.md) &nbsp;|&nbsp; [The notch →](notch.md)
