# Music and lyrics

> Scenes on the desktop that move with the real sound, and words as they are sung.

![Music and lyrics settings](images/settings-music.webp)

## Desktop scenes

| Scene | What you see |
|---|---|
| **Orbit** | The cover in a ring of beat bars, with moons circling it |
| **Edge glow** | The edges of the screen flash and wave with the beat |
| **Microdots** | The cover as dots that ripple |
| **Vinyl** | A record at 33 rpm with a tone arm |
| **Cassette** | A tape deck: the reels turn as on a real tape, the meter follows the sound, and the tape is changed for every song |
| **Half record** | A large record rising from below, with the sung words cut open above it |
| **Cascade** | The cover fills the screen out of focus and each word pushes the last one back |
| **Stage** | Your song's cover or video over the whole desktop, with a clock, the words, recent songs and a player you can click |

Half record, Cascade and Stage show the words themselves, so the lyric style below steps aside.

## Change Stage from the desktop

**Right-click a piece** on the desktop for its styles, **Hide** and **Reset**. Drag it to move it, Ctrl + scroll to resize it.

| Piece | Styles |
|---|---|
| Date and time | Metal, Outline, Neon, Stacked, Thin, Big day |
| Lyrics | Whole line, Barrel, Echo, Boxed word |
| Recent songs | Tilted glass, Flat glass, No card |
| Covers | Row, Fanned out, Round |
| Player | Glass, Song's colour, No bar |

**Right-click an empty spot** to bring back a hidden piece, add a widget (your own web page or HTML file too), or open Windows' menu. Desktop icons keep their own menu.

## Stage and videos

With **Stage** on, go to your desktop while something plays:

| Playing in Chrome | On the desktop |
|---|---|
| A YouTube video | The video |
| A song on Spotify or Apple Music with a moving picture | That clip, when the site shows one |
| Anything else, or in another app | The cover, softly out of focus |

The sound stays in Chrome; only the picture comes to the desktop, straight from the tab, on your own PC. It needs the Chrome helper below. When a window covers the desktop, the picture stops too. The search box opens your words on the site you listen to.

## Lyric styles

Kinetic, Fisheye, Code, Messages, Constellation, Clock line, Highlighter, Poster and Barrel, on the desktop. **Synced lyrics** shows them in the notch.

## Players and your month

- **Player** in the settings chooses the app the notch follows. Right-click the player in the open notch to switch or to hide one, and to stop the music after a time.
- **Your own music server:** type the address of your Navidrome or Jellyfin, and the open notch gets a button for it while nothing plays.
- **Your month in music:** type `my music` in the command bar for hours, top songs and artists. Counted on your PC only.

<img src="images/music-month.png" alt="Your month in music, and the menu to shift or choose lyrics" width="600">

## Song card

Right-click the player in the open notch and choose **Song card**, or type `song card` in the command bar. A picture of the song comes out of the notch, in the colours of its cover.

- **Looks:** a record half out of its sleeve, a cassette with its case, or glass over the cover's own colours.
- **Sizes:** Story (1080 x 1920) or Square (1080 x 1080). Tap **G-Notch mark** to leave the small name off.
- **Copy** puts it on the clipboard, **Save** keeps it in **Pictures > G-Notch**, and **To phone** shows it on your phone's G-Notch page. That button is there while [phone sharing](phone-sharing.md) is on.

G-Notch remembers your last look and size. The picture is drawn on your PC and goes nowhere by itself.

<img src="images/song-card.png" alt="Three song cards: a record, a cassette and glass" width="600">

## Early, late or wrong lyrics

- **Shift them:** hold **Ctrl** and scroll over the lyric line in the notch, or **Ctrl + Shift** and scroll over the words on the desktop (Ctrl alone changes their size). Up is later, down is earlier, a quarter of a second each time. The minus and plus in the player's right-click menu do the same.
- **Other lyrics** in that menu lists what lrclib.net has for the song, with artist, album and length. Click one to use it. **No lyrics for this song** hides them.

G-Notch remembers both for each song and app. A song with no timed lyrics of the same length (within 4 seconds) stays quiet.

## Liked songs

A round mark by the song shows whether it is in your liked songs; click it to like or unlike. It works with Spotify, YouTube, YouTube Music, Apple Music and SoundCloud **in Chrome**, through a small helper in the `extension` folder.

1. In **Music and lyrics**, click **Add to Chrome**. Chrome's extensions page opens and the folder's path is copied.
2. Turn on **Developer mode**, choose **Load unpacked** and paste the path.

The settings then show a tick: **Added and live** while Chrome runs. Version 1.0 of the helper needs one click on its round arrow on Chrome's extensions page; from 1.1 on, updates load by themselves.

Chrome allows no program to add an extension by itself, so this step is yours, once. The helper talks only to G-Notch on your own PC.

## Good to know

- G-Notch listens to what the speakers play to find the beat. Nothing is recorded or stored.
- Lyrics come from [lrclib.net](https://lrclib.net), which receives the title, artist and length. They are off until you turn them on. The last 300 songs are kept in `data\lyrics`, so their lyrics show at once and offline.
- Stage with a video costs more than the other scenes: about 60% of one processor core and 170 MB on our test laptop, plus what Chrome uses.
- Copy-protected videos, such as films, can't be brought to the desktop; the cover shows.
- Stage keeps your last five songs with small covers in `lively\recent.js`, on this PC only.
- Synced lyrics have a time per line, so the time of each word is an estimate.
- The helper finds the like button on each site's page. If a site changes its page, the mark disappears until the helper is updated.

## Video quality on Stage

On YouTube the helper asks once per video for the best quality it has, up to 8K, and the picture arrives in your screen's full size. 4K and 8K take more of Chrome's memory. Your own choice in the player stands after that. A video that only exists in 480p stays 480p. Over a video, Stage keeps to a soft edge in the video's colours that moves with the beat.

---

[← Wallpaper and clock](desktop.md) &nbsp;|&nbsp; [All pages](README.md) &nbsp;|&nbsp; [Phone sharing →](phone-sharing.md)
