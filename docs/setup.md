# Setup

> Everything you can connect or allow, step by step. Only the first part is needed.

## At a glance

| Step | Needed for | Takes |
|---|---|---|
| [1. Install](#1-install) | Everything | 1 minute |
| [2. Start with Windows](#2-start-with-windows) | Having it every day | A click |
| [3. Chrome helper](#3-chrome-helper) | Liked songs, and video on the desktop | 2 minutes |
| [4. Phone](#4-phone) | Photos and files from your phone, remote | 2 minutes |
| [5. Frame rate](#5-frame-rate-in-games) | FPS in the notch | A click, then sign in again |
| [6. Calendar](#6-calendar) | Meetings in the notch | 1 minute |

## 1. Install

1. Open the [latest release](https://github.com/xJoyal/G-Notch/releases/latest) and download **G-Notch-v….zip**.
2. Right-click the file, choose **Extract All**, and pick a folder of your own, for example `Documents\G-Notch`. Not Program Files: G-Notch keeps its settings beside itself.
3. Open the folder and run `GermuNotch.exe`.
4. Pick a notch style, say what may change in Windows, and press **Start**. See [Getting started](getting-started.md#install).

> [!NOTE]
> The program is not code-signed, so Windows may say **Windows protected your PC**. Click **More info**, then **Run anyway**. That warning means Windows does not know who made the file, not that it found something bad. The release is built on GitHub from the public source, and you can [build it yourself](building.md).

### Check the file

GitHub shows a **sha256** beside the zip on the release page. Compare it with your download in PowerShell, before you unpack it:

```powershell
Get-FileHash .\G-Notch-v1.23.zip
```

The two must be the same, letter for letter (big or small letters don't matter). You can also right-click the zip and scan it with Microsoft Defender.

## 2. Start with Windows

Say yes in the welcome window, or turn on **General > Start when I sign in**.

## 3. Chrome helper

1. In **Music and lyrics**, click **Add to Chrome**. It opens Chrome's extensions page and shows you the folder.
2. Turn on **Developer mode**, at the top right.
3. Click **Load unpacked** and choose the `extension` folder inside G-Notch's folder.
4. Reload the tab your music plays in.

The line in **Music and lyrics** then says **Added and live**. Works with Spotify, YouTube, YouTube Music, Apple Music and SoundCloud on the web. Leave G-Notch's folder where it is: Chrome reads the helper from there.

## 4. Phone

1. In **Phone sharing**, turn on **Let my phone send files**.
2. Click **Let phones in**. Windows asks once.
3. Scan the code with the phone's camera. PC and phone must be on the same Wi-Fi.

More in [Phone sharing](phone-sharing.md).

## 5. Frame rate in games

1. In **Notch**, choose any style but **Classic**.
2. Start a game in full screen. The notch asks **Count this game's frames per second?** Click **Allow**, or tap **FPS** in **Notch > Alerts**.
3. Windows asks you to confirm. Then sign out of Windows and in again, once.

## 6. Calendar

Outlook and other calendars that Windows knows work by themselves. For an online calendar, copy its secret **.ics** address and paste it in **Notch > Alerts > Online calendar**, then press **Save**.

## Update

**General > Check for updates**, then **Download new version**. G-Notch checks the file, swaps it in and restarts. Your settings stay.

---

[← Getting started](getting-started.md) &nbsp;|&nbsp; [All pages](README.md) &nbsp;|&nbsp; [The notch →](notch.md)
