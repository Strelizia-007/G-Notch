# Privacy

> What leaves your PC, what stays, and who can reach it.

## What goes online

| What | Where | When |
|---|---|---|
| Daily photos | bing.com | At sign-in |
| Videos | commons.wikimedia.org | Only with live video and no file of your own |
| Weather | open-meteo.com | While the app runs |
| Cities you type | geocoding-api.open-meteo.com | Only if you set a weather city or World weather |
| Web search | google.com, in your browser | Only when you press "Search the web" |
| Your city | ipwho.is | Only if Windows location is off |
| Song title and artist | lrclib.net | Only with lyrics on |
| Your calendar | The address you paste | Only if you paste one |
| Song and video clips | Spotify's and Apple's picture servers | Only with Stage on and such a clip playing |
| Text you translate | mymemory.translated.net | Only when you press a language |
| Exchange rates | ecb.europa.eu | Only when you convert money, at most twice a day |
| New versions | api.github.com and github.com | Only when you press **Check for update** |
| Web widgets | The address you type | Only if you add one |

Colours from the camera are read on your PC. The camera is on only while that tab is open, and no picture is saved.

No accounts, no ads, no tracking.

## What listens on your PC

| Port | For | Who gets in |
|---|---|---|
| 47616 | Phone sharing, off by default | Devices on your network that have the secret code |
| 47617 | The Chrome helper | Browser extensions on this PC only, never websites |
| Random | The beat for the desktop page | This PC only, with a secret address |

## What the Chrome helper sees

It runs only on Spotify, YouTube, YouTube Music, Apple Music and SoundCloud. It reads the title and the like button, and with Stage on it passes the picture of the playing video to G-Notch on your own PC. It sends nothing anywhere else.

## What is stored

Settings, tasks, reminders, notes, shelf links and recent apps, as plain text in `data`; screen time too, if you turn it on. With Stage on, your last five songs in `lively\recent.js`. Clipboard history stays in memory, and one-time codes you copy from the notch are left out of it. Sound is measured, never recorded. Screen recordings are made only when you start one and stay in `Videos\G-Notch`; reading text from the screen happens on this PC.

---

[← Settings](settings.md) &nbsp;|&nbsp; [All pages](README.md) &nbsp;|&nbsp; [How it works →](how-it-works.md)
