# Getting started

> From download to a running notch in a minute.

## At a glance

| | |
|---|---|
| **System** | Windows 11, 64-bit |
| **Needs** | .NET Framework 4.8 and the WebView2 runtime, both part of Windows 11 |
| **Installer** | None. The app runs from its own folder |
| **Administrator rights** | Not needed. Three extras ask once: phone sharing, the frame rate in games and the network use of apps |

## Install

1. Download the zip from the [latest release](https://github.com/xJoyal/G-Notch/releases/latest) and unpack it to a folder you can write to.
2. Run `GermuNotch.exe`. A small welcome window opens. Nothing in Windows has been changed yet.
3. Pick a notch style, and say what G-Notch may change:

<p align="center"><picture><source media="(prefers-color-scheme: light)" srcset="images/welcome-light.png"><img src="images/welcome-dark.png" alt="The welcome window: four questions, all off" width="480"></picture></p>

| Question | If you say yes |
|---|---|
| **Dock in place of the taskbar** | The dock is there and the Windows taskbar is hidden |
| **A new wallpaper at every sign-in** | A photo from Bing on the desktop and the lock screen, and Windows' accent colour to match |
| **Messages, volume and Alt+Tab in the notch** | They show in the notch in place of Windows' own, with Do not disturb on, and dragging a window up opens layouts |
| **Start when I sign in** | It is there every day |

All four are off until you turn them on. If you close the window, they stay off. Press **Start** and the notch goes up to its place.

> [!NOTE]
> The program is not code-signed, so Windows SmartScreen may warn you the first time. [How to check the file](setup.md#check-the-file). If you prefer, [build it yourself](building.md) from the source.

## First steps

- Follow [Setup](setup.md) for the Chrome helper, your phone and the frame rate.
- Rest the cursor on the notch for two seconds to open it, or click it.
- Press **Ctrl+Alt+F** to search or say what to do, and **Alt+Space** for Control Center.
- Right-click the notch, or the G-Notch icon beside the clock, for a menu. **Settings** is in the second.
- Pick your colour in **Appearance**; everything follows it.
- Changed your mind? The dock is in **Dock**, the wallpaper in **Wallpaper and clock**, messages and volume in **Notch > Alerts**, Alt+Tab and arranging in **Notch > Extras**, and the start in **General**.
- No mouse? **Tab** goes from one thing to the next, **Space** or **Enter** presses it, the arrow keys move a slider, and **Esc** closes. Screen readers hear the names.

## Update

Click **Check** in **General > Check for updates**. The window shows what changed. If there is a new version, **Download new version** fetches it, checks it with its fingerprint and Microsoft Defender, installs it and restarts G-Notch. If anything goes wrong, the old files go back. Your `data` folder is never touched.

## What it changes in Windows

Only what you turn on. The switch puts it back, and so does **Terminate**.

| Change | Comes from | Turn it off in |
|---|---|---|
| The taskbar is hidden, and Windows' minimize animation is off | The dock | **Dock > Show the dock**, or quit G-Notch |
| Wallpaper, lock screen and accent colour | The wallpaper | **Wallpaper and clock > Wallpaper from G-Notch** |
| Do not disturb is on | Messages in the notch | **Notch > Alerts > Messages**, or quit |
| Windows' own volume pop-up is hidden | Volume in the notch | **Notch > Alerts > Volume** |
| Windows' snap bar at the top edge is off | Arrange | **Notch > Extras > Arrange**, or quit |
| Alt+Tab shows G-Notch's switcher | Switcher | **Notch > Extras > Switcher** |
| Light or dark mode changes by the hour | Dark mode by itself, off at first | **Appearance** |
| A start-up entry for your account | Start when I sign in | **General** |
| A firewall rule for phone sharing | **Let phones in**; Windows asks | **Terminate** removes it |
| Your account joins **Performance Log Users** | Frame rate in games, or network use of apps; Windows asks | **Terminate** takes it out |
| A few lines in Claude Code's settings file | Claude | **Notch > Alerts > Claude** |

To stop everything for a while, turn off **G-Notch** at the top of **General**: the notch and dock go, and Windows' taskbar and volume pop-up are back. **Quit G-Notch** in the tray menu closes it.

## Remove

In **General > Danger zone**, click **Terminate** and confirm. G-Notch gives Windows back its taskbar, animation, wallpaper, accent colour and lock screen, removes its start-up entry, shortcuts and permissions, and deletes itself with your settings, tasks and notes. This can't be undone.

Some things stay: files your phone sent, in **Downloads > From phone**; screen recordings in `Videos\G-Notch` and voice notes in `Music\G-Notch`; and the helper in Chrome, which you remove on Chrome's extensions page. If other files are in G-Notch's folder, they stay too, and G-Notch's own subfolders go to the Recycle Bin.

---

[All pages](README.md) &nbsp;|&nbsp; [Setup →](setup.md)
