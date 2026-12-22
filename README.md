<h1 align="center">
  <img src="docs/images/logo.png" alt="" width="112"><br>
  G-Notch
</h1>

<p align="center">A free and open source notch, dock and living desktop for Windows 11.</p>

<p align="center">
  <img src="https://img.shields.io/badge/version-1.10-FFD60A" alt="Version 1.10">
  <img src="https://img.shields.io/badge/Windows-11-0A84FF" alt="Windows 11">
  <img src="https://img.shields.io/badge/channel-beta-FF9F0A" alt="Beta">
  <a href="LICENSE"><img src="https://img.shields.io/badge/licence-GPL--3.0-34C759" alt="Licence: GPL-3.0"></a>
</p>

<p align="center">
  <a href="https://github.com/Strelizia-007/G-Notch/releases/latest">Download</a> &nbsp;|&nbsp;
  <a href="https://strelizia-007.github.io/G-Notch/demo/">Try it in your browser</a> &nbsp;|&nbsp;
  <a href="docs/setup.md">Setup</a> &nbsp;|&nbsp;
  <a href="docs/README.md">Documentation</a> &nbsp;|&nbsp;
  <a href="CHANGELOG.md">Changelog</a>
</p>

<p align="center">
  <a href="https://strelizia-007.github.io/G-Notch/demo/"><img src="docs/images/preview.webp" alt="G-Notch in motion: the notch opens, Germu fetches a photo from your phone, and the settings follow your colour" width="820"></a><br>
  <sub>The real app. Click it to try the notch, music scenes and phone effects in your browser.</sub>
</p>

---

## Features

- **Notch in six styles, each with its own dock.** Classic, Horizon, Droplet, Nook, Pulse, or Minimal, which springs between pages for music, timer, quick settings, notifications, calls and your phone. One-time codes get a **Copy** button.
- **Your choice of what shows.** Battery, Wi-Fi, volume, weather and more, in the notch, the dock or both, with Germu the dog in every style.
- **Drag to arrange.** Drag a window up to the notch and drop it into halves, thirds or quarters.
- **Command bar.** Press **Ctrl+Alt+F** and type `tea 5 min`, `20% of 850` or `volume 30`.
- **Switch and restore.** Alt+Tab with live pictures under the notch, and workspaces that bring your apps back where they were.
- **Germu looks after you.** Breaks for your eyes and legs, treats for finished tasks, and a card with your week.
- **Your own shortcuts, hot corners and Alt+drag.** Open apps, pages and panels or paste a text, and move windows from anywhere.
- **Living weather and an evening recap.** Rain, snow or stars move behind the notch, and at 9 PM it sums up your day.
- **Liquid glass dock.** The glass swells and lights up under your cursor, and windows minimize into their icons. Folders open their newest files right out of the dock.
- **Music on the desktop.** Seven scenes that move with the real sound, and lyrics word by word in nine styles. **Stage** fills your desktop with the album cover, or the video you play in Chrome; right-click any part of it to change it.
- **Phone sharing.** Throw photos from an iPhone or Android to your PC with one of eleven effects, or use the phone as a remote. Disconnect a phone from the notch.
- **Liked songs.** See and change the like of the song that is playing.
- **Living wallpaper.** Daily photo, live video or your photo as moving text, with eight clocks.
- **Yours to arrange.** Drag and resize the clock, scenes, lyrics and widgets on the desktop.
- **Reminders and daily tasks.** Your own, with a focus timer and a water goal.
- **Claude Code in the notch.** See when it is working, is done or needs an answer.
- **Tools.** Mirror, teleprompter, keep awake, screen recording to MP4 or GIF, search, colour picker for screen and camera, text from the screen with translation, unit and money converter, volume for each app, network speed, background apps, clipboard, a shelf that zips and converts files, and screen time.
- **One colour.** Pick it on a wheel and everything follows, or let the wallpaper decide.

## Installation

1. Download the zip from the [latest release](https://github.com/Strelizia-007/G-Notch/releases/latest) and unpack it to a folder of your own.
2. Run `GermuNotch.exe`.

You need Windows 11, 64-bit. There is no installer. New versions come through **General > Check for updates**.

### Setup

The app works right away. These parts need a step from you, all in [Setup](docs/setup.md):

| Part | What to do |
|---|---|
| [Liked songs and video on the desktop](docs/setup.md#3-chrome-helper) | Add the Chrome helper |
| [Photos from your phone](docs/setup.md#4-phone) | Turn it on, let phones in, scan the code |
| [Frame rate in games](docs/setup.md#5-frame-rate-in-games) | Allow it once, then sign in again |
| [Meetings](docs/setup.md#6-calendar) | Paste your calendar's address |

> [!IMPORTANT]
> `beta` is the test branch: new features land here first and can have rough edges.

## Usage

| Do this | To |
|---|---|
| Rest the cursor on the notch | Open it |
| Press **Alt+Space** | Open Control Center |
| Press **Ctrl+Alt+F** | Search, or say what to do |
| Right-click the notch | Hide it, or make it thin over full apps |
| Click the G-Notch icon | Open the settings |
| Drag the clock, music, lyrics or a widget on the desktop | Move it; **Ctrl + scroll** resizes |

## Documentation

| Page | About |
|---|---|
| [Getting started](docs/getting-started.md) | From download to a running notch in a minute. |
| [Setup](docs/setup.md) | Chrome helper, phone, frame rate and calendar, step by step. |
| [The notch](docs/notch.md) | One island at the top of the screen, in six styles. |
| [The dock](docs/dock.md) | An app bar of liquid glass, at the bottom, left or right. |
| [Wallpaper and clock](docs/desktop.md) | What is behind your icons: a photo, a video or text art, with a clock on top. |
| [Music and lyrics](docs/music-and-lyrics.md) | Scenes on the desktop that move with the real sound, and words as they are sung. |
| [Phone sharing](docs/phone-sharing.md) | Throw photos and files from an iPhone or Android to your PC, or use the phone as a remote. |
| [Control Center and panels](docs/control-center.md) | Quick switches, tasks, timers, clipboard, shelf and tools. |
| [Focus, water and reminders](docs/focus-and-reminders.md) | Your own reminders and daily tasks, a focus timer and a water goal. |
| [Settings](docs/settings.md) | One window that follows Windows' light or dark mode and your colour. |
| [Privacy](docs/privacy.md) | What leaves your PC, what stays, and who can reach it. |
| [How it works](docs/how-it-works.md) | The parts of the program and how they stay light. |
| [Building from source](docs/building.md) | One script, no SDK. |
| [Troubleshooting](docs/troubleshooting.md) | Common problems and what to do. |

## Building from source

```powershell
.\build.ps1
```

It uses the C# compiler that ships with Windows. More in [Building from source](docs/building.md).

## Contributing

Bug reports, ideas and code are welcome. Start with [Contributing](CONTRIBUTING.md) and the [code of conduct](CODE_OF_CONDUCT.md). Report security problems [privately](SECURITY.md).

## Acknowledgments

- [Microsoft Edge WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2), © Microsoft Corporation. Its two DLLs are included under [its own licence](THIRD-PARTY-NOTICES.md).
- [LRCLIB](https://lrclib.net) for lyrics, [Open-Meteo](https://open-meteo.com) for weather, [Wikimedia Commons](https://commons.wikimedia.org) for videos.

## Licence

G-Notch is free for everybody. You may use, study, share and change it under the [GNU General Public License v3.0](LICENSE); if you share a changed version, share its source under the same licence. It comes without a warranty.

Copyright © 2026 Strelizia-007 and contributors
