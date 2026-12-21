# Getting started

> From download to a running notch in a minute.

## At a glance

| | |
|---|---|
| **System** | Windows 11, 64-bit |
| **Needs** | .NET Framework 4.8 and the WebView2 runtime, both part of Windows 11 |
| **Installer** | None. The app runs from its own folder |
| **Administrator rights** | Not needed. Two extras ask once: phone sharing and the frame rate in games |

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

In **General > Danger zone**, click **Terminate** and confirm. G-Notch gives Windows back its taskbar, animation, wallpaper, accent colour and lock screen, removes its start-up entry, shortcuts and permissions, and deletes itself with your settings, tasks and notes. This can't be undone.

Two things stay: files your phone sent, in **Downloads > From phone**, and the helper in Chrome, which you remove on Chrome's extensions page. If other files are in G-Notch's folder, they stay too, and G-Notch's own subfolders go to the Recycle Bin.

---

[All pages](README.md) &nbsp;|&nbsp; [The notch →](notch.md)
