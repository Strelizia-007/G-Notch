# Music and lyrics

> Scenes on the desktop that move with the real sound, and words as they are sung.

![Music and lyrics settings](images/settings-music.png)

## Desktop scenes

| Scene | What you see |
|---|---|
| **Orbit** | The cover in a ring of beat bars, with moons circling it |
| **Edge glow** | The edges of the screen flash and wave with the beat |
| **Microdots** | The cover as dots that ripple |
| **Vinyl** | A record at 33 rpm with a tone arm |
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

Kinetic, Fisheye, Code, Messages, Constellation, Clock line, Highlighter and Poster.

## Liked songs

A round mark by the song shows whether it is in your liked songs; click it to like or unlike. It works with Spotify, YouTube, YouTube Music, Apple Music and SoundCloud **in Chrome**, through a small helper in the `extension` folder.

1. In **Music and lyrics**, click **Add to Chrome**. Chrome's extensions page opens and the folder's path is copied.
2. Turn on **Developer mode**, choose **Load unpacked** and paste the path.

The settings then show a tick: **Added and live** while Chrome runs. Version 1.0 of the helper needs one click on its round arrow on Chrome's extensions page; from 1.1 on, updates load by themselves.

Chrome allows no program to add an extension by itself, so this step is yours, once. The helper talks only to G-Notch on your own PC.

## Good to know

- G-Notch listens to what the speakers play to find the beat. Nothing is recorded or stored.
- Lyrics come from [lrclib.net](https://lrclib.net), which receives the title and artist. They are off until you turn them on.
- Stage with a video costs more than the other scenes: about 60% of one processor core and 170 MB on our test laptop, plus what Chrome uses.
- Copy-protected videos, such as films, can't be brought to the desktop; the cover shows.
- Stage keeps your last five songs with small covers in `lively\recent.js`, on this PC only.
- Synced lyrics have a time per line, so the time of each word is an estimate.
- The helper finds the like button on each site's page. If a site changes its page, the mark disappears until the helper is updated.

---

[← Wallpaper and clock](desktop.md) &nbsp;|&nbsp; [All pages](README.md) &nbsp;|&nbsp; [Phone sharing →](phone-sharing.md)

## Video quality on Stage

Videos come in at their own size, up to 1080p. On YouTube the helper asks once per video for 1080p: more would only fill memory on a Full HD screen, less looks soft. On a sharper screen 4K stays. With YouTube Premium it asks for the best quality the video has, which takes more memory. Your own choice in the player stands after that. A video that only exists in 480p stays 480p. Over a video, Stage keeps to a soft edge in the video's colours that moves with the beat.
