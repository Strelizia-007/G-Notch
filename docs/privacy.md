# Privacy

> What leaves your PC, what stays, and who can reach it.

## What goes online

| What | Where | When |
|---|---|---|
| Daily photos | bing.com | At sign-in or when you press **Next photo**, only with **Wallpaper from G-Notch** on |
| Videos | commons.wikimedia.org and upload.wikimedia.org | Only with live video and no file of your own |
| Weather | open-meteo.com | While the app runs |
| Air quality and UV | air-quality-api.open-meteo.com | With the weather, unless **Air** is off |
| A word you look up | dictionaryapi.dev | Only when you type `define` and a word in the search bar |
| Cities you type | geocoding-api.open-meteo.com | Only if you set a weather city or World weather, or look for a clock of a city Windows does not know |
| Web search | google.com, in your browser | Only when you press "Search the web" |
| The name of your district | bigdatacloud.net | When Windows location is on and your place changes |
| Your sites | The addresses you watch | Every five minutes, only if you add one |
| Reading list | The page you save | Once, for its title |
| Names of cities on the day and night map | geocoding-api.open-meteo.com | Once for each city that G-Notch does not know the place of |
| Page of the day | api.wikimedia.org and Wikimedia's picture servers | Only while it is open |
| References | api.crossref.org for a DOI or a title, openlibrary.org for an ISBN, or the page you paste | Only when you look one up |
| Wallpapers you browse | wallhaven.cc for photos, motionbgs.com for live videos: the kind or the words you type | Only while you browse, at sign-in if you chose a new one each time, and once a day with **A new video every day** (then only a kind such as "space" is asked for) |
| Podcasts | itunes.apple.com for what you search, then the show itself for its episodes and pictures | Only while you use Podcasts |
| Radio | radio-browser.info for the list: what you search for, or your country under **Near you**. Then the station itself | Only while you use Radio |
| Trivia | opentdb.com | When you start a round |
| News | The feeds you choose (bbci.co.uk at first), api.wikimedia.org | Only while News is open |
| Speed test | speed.cloudflare.com | Only when you start one |
| Your city | ipwho.is | Only if Windows location is off |
| Song title, artist and length | lrclib.net | Only with lyrics on, and only for songs whose lyrics are not kept on your PC yet, or when you open **Other lyrics** |
| Your calendar | The address you paste | Only if you paste one |
| Song and video clips | Spotify's and Apple's picture servers | Only with Stage on and such a clip playing |
| Text you translate | mymemory.translated.net | Only when you press a language |
| Exchange rates | ecb.europa.eu | Only when you convert money, at most twice a day |
| New versions | api.github.com and github.com | When you open Settings > General, at most every 6 hours, or press **Check** |
| Your music server | The address you type, in your browser | Only when you press its button |
| Web widgets | The address you type | Only if you add one |

Lyrics that were found are kept in `data\lyrics` on your PC: one small file for each song and app, with the lines, your shift and your choice, the last 300 songs. The file names are codes, not titles. Delete the folder whenever you like.

Colours from the camera are read on your PC. The camera is on only while that tab, **What colour is it?** or the **Letters mirror** is open, and no picture is saved unless you press **Keep this picture**.

The weather services get your place rounded to two decimals, about a kilometre. Every service sees your IP address, as with any web page. Read aloud, reading text from the screen and prayer times work on your PC.

No accounts, no ads, no tracking.

## What listens on your PC

| Port | For | Who gets in |
|---|---|---|
| 47616 | Phone sharing, off by default | Devices on your network that have the secret code |
| 47617 | The Chrome helper | Browser extensions on this PC only, never websites |
| 47619 | Claude Code, off by default | This PC only, with a secret key; never websites |
| Random | The beat for the desktop page | This PC only, with a secret address |

## What the Chrome helper sees

It runs only on Spotify, YouTube, YouTube Music, Apple Music and SoundCloud. It reads the title and the like button, and with Stage on it passes the picture of the playing video to G-Notch on your own PC. It sends nothing anywhere else.

## What it hears from Claude Code

Only when you turn it on: the folder, your last message, and whether a session is working, done or waiting. It stays in memory, and nothing is sent back to Claude Code.

## What is stored

Everything is in G-Notch's own folder, unless the table says otherwise. The text files in `data` are plain text, so keep no passwords there.

| What | Where |
|---|---|
| Settings, with your calendar's address if you paste one | `data` |
| Tasks, reminders, notes, timetable, big days, quiz cards, shortcuts, saved texts, teleprompter text, workspaces (which apps, where, their open folders), shelf links and recent apps | `data` |
| Focus minutes and their subjects, treats, tasks and quiz rounds, as numbers for each day | `data` |
| Screen time, only if you turn it on, for two weeks | `data` |
| Today's song titles; and for your month in music, each song's title, artist and listening time, for this month and the one before | `data`, in `songs.txt` and `music-2026-12.txt` and so on. Turn **Recap** off to stop counting |
| Lyrics of the last 300 songs | `data\lyrics` |
| Clipboard entries you pin, encrypted by Windows for your account | `data` |
| Your last five songs, with **Stage** on | `lively\recent.js` |
| Downloaded wallpapers | `wallpapers` |
| The wallpaper and lock screen picture you had before, to give them back | `data` |
| Messages about errors; can contain names of songs and files | `germu.log` |
| Screen recordings | `Videos\G-Notch` |
| Voice notes | `Music\G-Notch` |
| Files from your phone | `Downloads\From phone` |

The rest of the clipboard history stays in memory and is gone when G-Notch closes. One-time codes you copy from the notch and what password managers mark as private are left out of it. The mirror shows the camera and keeps nothing. Recent files and unread notifications in the dock are read from Windows and not stored. The sound of your speakers is measured, never recorded; the microphone is recorded only for a voice note you start.

[How to remove everything](getting-started.md#remove).

---

[← Settings](settings.md) &nbsp;|&nbsp; [All pages](README.md) &nbsp;|&nbsp; [How it works →](how-it-works.md)
