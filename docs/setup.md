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

1. Open the [latest release](https://github.com/Strelizia-007/G-Notch/releases/latest) and download **G-Notch-v….zip**.
2. Right-click the file, choose **Extract All**, and pick a folder of your own, for example `Documents\G-Notch`. Not Program Files: G-Notch keeps its settings beside itself.
3. Open the folder and run `GermuNotch.exe`.

> [!NOTE]
> The program is not code-signed, so Windows may say **Windows protected your PC**. Click **More info**, then **Run anyway**. The release is built on GitHub from the public source, and you can [build it yourself](building.md).

## 2. Start with Windows

**General > Start when I sign in**.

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

1. In **Notch**, choose the **Minimal** style.
2. Start a game in full screen. The notch asks **Count this game's frames per second?** Click **Allow**, or turn on **Notch > Alerts > Frame rate in games**.
3. Windows asks you to confirm. Then sign out of Windows and in again, once.

## 6. Calendar

Outlook and other calendars that Windows knows work by themselves. For an online calendar, copy its secret **.ics** address and paste it in **Notch > Alerts**.

## Update

**General > Check for updates**, then **Download new version**. G-Notch checks the file, swaps it in and restarts. Your settings stay.

<p align="center"><img src="images/update.png" alt="The update window: what changed, the version, and the button" width="300"></p>

---

[← Getting started](getting-started.md) &nbsp;|&nbsp; [All pages](README.md) &nbsp;|&nbsp; [The notch →](notch.md)
