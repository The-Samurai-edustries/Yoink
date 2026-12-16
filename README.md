# Yoink

**Paste a link, get the file.** Yoink is a small Windows app for saving a video, or just its audio, from a link. It's a
friendly front end for [yt-dlp](https://github.com/yt-dlp/yt-dlp) (works with about 1,800 sites) plus
[FFmpeg](https://ffmpeg.org/). It replaces those sketchy "YouTube to MP3" websites and shady browser extensions.

![Yoink after a download: link box, Video/Audio and quality buttons, and the finished file with Play and Show](docs/done.png)

> **Only download what you have the right to:** your own uploads, stuff with a free licence (like Creative Commons), or
> things the site or the creator lets you save. Respect the site's rules and the creator's rights. DRM-protected
> services (Netflix, Disney+, paid anime sites...) won't work, on purpose.

## Download
Grab **`Yoink-x.y.z.zip`** from the [latest release](../../releases/latest) (not "Source code"), unzip it anywhere and
open `app\Yoink.exe`.

- Windows 10 or 11, 64-bit.
- Needs the **.NET 10 Desktop Runtime**. If it's missing, Windows offers to get it when you open Yoink (or grab
  ".NET Desktop Runtime 10" for x64 from [Microsoft](https://dotnet.microsoft.com/download/dotnet/10.0)).
- It isn't code-signed (that costs money), so Windows may say it doesn't know the program: **More info**, then **Run anyway**.
- **First run:** press **Get yt-dlp + FFmpeg** (top right). Yoink downloads both from their official GitHub releases
  (about 95 MB in all), checks each against the SHA-256 that release publishes, and puts them in `bin\`. The zip itself
  only holds Yoink.
- **YouTube** wants a JavaScript runtime these days. If you have [Node.js](https://nodejs.org/) installed in the usual
  place, Yoink hands it to yt-dlp. Without it some YouTube videos may fail or only offer low quality.

![First run: the Get yt-dlp + FFmpeg button and the hint under the link box](docs/first-run.png)

## How to use it
1. Copy a link (Yoink can auto-fill it from your clipboard) or paste it.
2. Pick **Video** and a quality (Best, 1080p, 720p, 480p), or **Audio only** (MP3 with cover art).
3. Hit **Yoink!** or Enter. Downloads queue up and run one at a time. Finished ones get **Play**, **Show** and **✕**.

- Files go to `Videos\Yoink` unless you pick another folder with **Change...**.
- Video is MP4, preferring H.264 + AAC so it plays everywhere. A playlist link only grabs the one video.
- Same title twice? You get `Title.mp4`, `Title (2).mp4`... Nothing gets overwritten.
- A site stopped working? Press **Update yt-dlp**. Sites change all the time and yt-dlp keeps up.
- A download failed? `last-error.log` next to the `app` folder has yt-dlp's full output.

## Chrome right-click (optional)
Right-click a page, link or video in Chrome and pick **Yoink video** or **Yoink audio only**.

1. In Yoink press **Chrome right-click setup...**. It registers Yoink as a Chrome "native messaging host" for your user
   only (a key under `HKCU\Software\Google\Chrome\NativeMessagingHosts`, pointing at a `chrome-host.json` it writes).
2. In Chrome open `chrome://extensions`, turn on **Developer mode**, press **Load unpacked** and pick the
   `chrome-extension` folder.

The extension can only do one thing: hand the link to Yoink on your PC. It has no network or storage permissions, and
Yoink only accepts that one extension (its ID is pinned by the public `key` in `manifest.json`).

## Privacy
No accounts, no telemetry, no tracking. Yoink talks to the site you give it (through yt-dlp) and, when you press
Get/Update, to github.com. Your settings live in `settings.json` next to the `app` folder. To remove Yoink, delete
its folder (and, if you used the Chrome setup, remove the extension and the
`HKCU\Software\Google\Chrome\NativeMessagingHosts\com.edustries.yoink` key).

## Build it yourself
Needs the .NET 10 SDK. From the repo folder: `dotnet publish src -c Release -o app`. `src\make-icon.ps1` redraws the icon.

- `src/Job.cs` runs one yt-dlp download and turns its output into progress text.
- `src/Updater.cs` gets and updates yt-dlp and FFmpeg, and refuses anything whose SHA-256 doesn't match.
- Opening Yoink again (or a Chrome hand-off) passes the link to the open window over a named pipe.

## Made by E-Dustries
A one-person studio that fixes old games, mods games and builds little tools like this one. Yoink was made to stop
using ad-stuffed download sites.

Found a bug or want something? [Open an issue](../../issues). Fixed it yourself? Awesome, fix it your way: pull requests
welcome, forks too.

Yoink's own code is MIT licensed (see `LICENSE`). yt-dlp and FFmpeg are separate projects with their own licences:
see `THIRD-PARTY-NOTICES.md`.
