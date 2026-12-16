# Third-party software

Yoink's zip and this repo contain only Yoink's own code (MIT). It does **not** include yt-dlp or FFmpeg. When you press
**Get yt-dlp + FFmpeg** or **Update yt-dlp**, Yoink downloads them straight from their official GitHub releases onto
your PC and checks each file's SHA-256 against the checksum list published in that same release.

| Program | Where Yoink gets it | Licence |
|---|---|---|
| yt-dlp (`bin\yt-dlp.exe`) | https://github.com/yt-dlp/yt-dlp/releases (latest) | The Unlicense (public domain); the Windows exe bundles Python and other libraries under their own licences, see the yt-dlp repo |
| FFmpeg (`bin\ffmpeg\`) | https://github.com/yt-dlp/FFmpeg-Builds/releases (latest, `win64-gpl-shared`) | GPL v3 or later. The licence text comes along as `bin\ffmpeg\LICENSE.txt`. Source: https://ffmpeg.org/download.html and https://github.com/yt-dlp/FFmpeg-Builds |

Yoink also uses Node.js if it's installed in `C:\Program Files\nodejs`, but never downloads or ships it.

A note on the checksums: they catch a broken or swapped download, but they come from the same GitHub release, so they
can't protect you if that project's release itself were compromised.
