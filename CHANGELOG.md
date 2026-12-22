# Changelog

All changes to G-Notch, newest first, grouped by date.

## 2026-12-22

### v1.12

#### Changed
- **Stage:** YouTube videos in 4K or 8K play at 1080p on a Full HD screen, so Chrome holds less memory. With YouTube Premium they play in the best quality the video has.

#### Fixed
- **Stage:** no video, and no like button, for songs with two spaces in their title.

### v1.11

#### Added
- **Phone sharing:** two new effects, Fireworks and Genie.
- **Settings and panels:** scrolling glides and gives a little at the ends, instead of jumping in steps.
- **Notch:** four more styles, each with its own movement: Horizon (clear glass with a dashboard), Droplet (wobbles and splits in two), Nook (rolls down, with a file tray) and Pulse (an edge that beats with the music).
- **Dock:** every notch style now has its own dock. Minimal's is a small bar that springs open when the cursor comes near.
- **Tools:** record the screen, or a part of it, as a video or a GIF.
- **Tools:** read the text in any part of the screen, copy it or translate it.
- **Tools:** convert units and money, like `5 km in miles` or `100 usd in inr`.
- **Shelf:** right-click a file to zip it, make a picture or video smaller, or change a picture to PNG or JPG. The original stays.
- **Control Center:** battery of Bluetooth mice, keyboards and headphones and of Xbox controllers, with a warning at 15%.
- **Stage:** right-click the clock, lyrics, songs, covers or player to change its style, hide it or reset it. Right-click an empty spot to add a widget. Six clock styles and four lyric styles.
- **Lyrics:** Barrel, one word at a time on a turning drum. Also a lyric style on Stage.
- **Music:** choose the player the notch follows. A button in the open notch for your own Navidrome or Jellyfin server.
- **Search:** a big bar in the middle of the screen for apps, recent files and the web. From the dock or with Ctrl+Alt+F.
- **Start menu:** a drawer with every app as a big icon, in three sizes.
- **Dock:** drop files on an app's icon to open them with it, or hold them there and its window comes up. Right-click a window's preview to minimize, maximize or close it.
- **Notch:** right-click it to hide it, or to make it a thin line over full-screen and maximized apps. Notifications can stay shorter or longer.
- **Colour picker:** HEX, RGB, HSL and CMYK, shades, how well text reads on the colour, and your last eight. Also reads colours through the camera.
- **Widgets:** World weather, and Prayer times worked out on your PC. Choose the city for the weather.
- **Standby:** can come by itself when nobody uses the PC.

#### Changed
- **Stage:** the whole album cover fits the screen, from every player. Black bars and Spotify's card around it are taken off.
- **Stage:** a bolder clock of polished metal in the song's colour.
- **Stage:** the light around the edge now moves with the real sound: flowing colour, comets that leap on the beat, waves and sparks.
- **Stage:** videos come in up to 1080p, sharp from the first second. YouTube is asked for 1080p when its tab picked less.
- **Stage:** over a video the effects step back to a soft edge that follows the beat, in the video's own colours.
- **Updates:** the window is smaller, nearly square and round, and springs open.

#### Removed
- **Phone sharing:** the Fetch and Dig effects.

## 2026-12-21

### v1.10

#### Fixed
- **Updates:** after an update, phone sharing and the Chrome helper stayed off until the next restart.

### v1.9

#### Fixed
- **Updates:** the check could say it couldn't reach GitHub, when nothing else had used the internet yet.

### v1.8

#### Added
- **Updates:** **General > Check for updates** opens a small window with what changed. It downloads a new version, checks it, installs it and restarts G-Notch.
- **Releases:** the app now comes as a download on GitHub's Releases page, built and tested there from the source.
- **Phone sharing:** seven more effects, in groups: Aurora, Meteor, Wave, Plane, and Fetch, Dig and Balloons with Germu.
- **Germu:** she sits on the phone page of the Minimal notch: curious while she waits, happy when a phone connects, with a treat when a file lands.
- **Move and resize:** every piece of the Stage scene (clock, words, list, covers, player), and desktop widgets by the dot at their corner or **Ctrl + scroll**.
- **Codes:** a one-time code in a notification gets a **Copy** button.
- **App volume:** each app on its own, in Control Center and in Tools.
- **Network speed:** download and upload in Tools and in the system monitor widget.
- **Screen time:** which apps you used, for the last seven days. Off until you turn it on, and only on this PC.
- **Frame rate:** the Minimal notch asks for your permission in the first game, with a switch in the settings.
- **Chrome helper:** Germu's icon.
- **Project:** a setup guide, and a page to try G-Notch in your browser.

#### Changed
- The program file is no longer kept in the source code.

#### Fixed
- **Spotify:** its web player changed, so the helper no longer saw the liked mark or the song's clip.
- **Desktop:** the clock, music and lyrics sometimes couldn't be dragged for a few seconds after you changed the scene or colour.
- **Settings:** picking a colour could raise hundreds of errors in the log and slow the window down.

### v1.7

#### Added
- **Desktop:** a seventh music scene, **Stage**: clock, words, recent songs and a player over your song's cover. A video playing in Chrome (YouTube, or a song's video on Spotify and Apple Music) plays on the desktop, without sound of its own.
- **Phone sharing:** connected phones show in the notch and in the settings, each with **Disconnect**.
- **Notch:** frame rate in the game strip of the Minimal notch, after you allow it once.
- **Music and lyrics:** shows whether the Chrome helper is added, live or has an update.
- **General:** a **Danger zone** that removes G-Notch and everything it changed.
- **Liked songs:** YouTube.
- **Project:** GPL-3.0 licence, contributing guide, code of conduct, security policy, issue forms and third-party notices.

#### Changed
- The menu, dock, Start menu and tray say **Germu Notch** again; the window's title bar says G-Notch and the version.
- Each phone gets its own pass, so one can be disconnected without the others.
- The Chrome helper loads its own updates from version 1.1 on.

### v1.6

#### Added
- **Notch:** a second style, **Minimal**, with a spring animation and pages for music, timer, quick settings, notifications, calls and phone. Classic stays the default.
- **Notch:** call timer with one mute button, notification history, and a strip with processor, graphics and memory in full-screen games (Minimal).
- **Notch:** liked mark by the song for Spotify, YouTube Music, Apple Music and SoundCloud, through a Chrome helper.
- **Phone sharing:** send photos and files from iPhone or Android over Wi-Fi with four effects; phone as a remote.
- **Desktop:** two music scenes, **Half record** and **Cascade**.
- **Dock:** liquid glass that swells and lights up under the cursor.
- **Focus and health:** your own reminders and daily tasks, with Done and In 10 min in the notch.
- **Project:** documentation, changelog and README.

#### Changed
- The app is now called **G-Notch**, and shows its version.
- New settings window: light or dark with Windows, tinted by your colour, with a picture for every choice.
- Wallpaper: photo, live video and text art are now one choice.
- Notch: all alerts are in one list. Colour and surface are on one page. Music has its own page.

#### Fixed
- Half record dropped every third word.
- Words touched each other in the Kinetic lyric style.

### v1.5

#### Added
- The desktop page is drawn by the app itself, in place of Lively Wallpaper.
- Music scenes and the notch's bars follow the real beat.
- Eight clock templates, live video, text art, eight lyric styles, Vinyl and the other music scenes.
- Colour wheel with preview everywhere; one colour for clock, music and lyrics.
- Drag and resize the clock, music and lyrics on the desktop, and a layout editor.
- Background apps panel. Surface brightness. Dock on the left or right. Switch to keep running on battery.
- Water nudges, focus tiles, Next video.

#### Changed
- Starts in under a second: the notch is drawn first.
- Memory kept below 190 MB, and freed while windows cover the desktop.
- Windows minimize into their dock icon.

#### Fixed
- Task Manager could not be opened, blank desktop, file picker stuck on "Working on it", Control Center cut off, delay while dragging.

#### Removed
- Lively Wallpaper is no longer used.

## 2026-12-20

### v1.1

#### Added
- **Germu**, the dog in the notch, with moods and looks by day and by night.
- Windows notifications in the notch, with a click to open the app.
- Desktop widgets, meetings, download progress, headphone battery, camera and microphone dots.
- Notch surfaces, sizes, floating and thin styles.

#### Changed
- Only one pop-up at a time: Do not disturb is on while the notch shows notifications.
- Clicks pass through the closed notch.
- Larger G in the icon.

#### Fixed
- Battery stuck on charging, dock and notch not answering clicks, 10% processor use at rest.

## 2026-12-19

### v1.0

#### Added
- First version: notch, dock and Control Center in the colours of the wallpaper.
- Music with synced lyrics, tasks, notes, timer, clipboard, shelf, tools and weather.
- A new wallpaper at every sign-in, and a crystal clock on the desktop.
- Dock with pinned and recent apps, previews and right-click menus. Settings window and tray icon.

#### Changed
- Volume changes show only in the notch.
- A delay before the notch and dock open, so they stay out of the way.

#### Fixed
- White edges around app icons, uneven dock animation, File Explorer windows missing from the dock.
