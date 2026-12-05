# Downly — .NET 8 WPF Media Downloader

A Windows desktop application built with C# / .NET 8 and WPF. It uses the official `yt-dlp` executable as an external media engine.

## Features implemented
- Analyze a URL and retrieve metadata / available formats through yt-dlp JSON output.
- Format selection (available formats are source-dependent), best available format, audio-only MP3.
- Queue multiple jobs and process them sequentially.
- Live progress, speed and ETA parsing.
- Cancel a running job; yt-dlp partial files are retained and `--continue` is used on retry.
- SQLite download history.
- Configurable output folder.
- Dark WPF interface and activity log.
- Engine auto-download from the official yt-dlp GitHub release on first use.

## Requirements
- Windows 10/11 x64
- Visual Studio 2022 with **.NET desktop development** workload
- .NET 8 SDK
- Internet connection for NuGet restore and first-run yt-dlp engine download
- FFmpeg recommended for merging separate audio/video streams and MP3 conversion. Install FFmpeg and add it to PATH.

## Open and run
1. Extract the ZIP.
2. Open `Downly.sln` in Visual Studio.
3. Restore NuGet packages.
4. Build and run (`F5`).
5. Paste a URL, click **Analyze**, select a format, add it to the queue, then click **Start queue**.

The first analysis downloads `yt-dlp.exe` from its official GitHub release into `%LOCALAPPDATA%\Downly\tools`.

## Important usage notice
Use this software only for content you own, content in the public domain, or content for which you have explicit permission to download. Follow the terms of the website and applicable copyright law. This application does not implement DRM circumvention or access-control bypass.

## Current limitations
- This is a Windows-only WPF application.
- Pause/resume UI controls are not included. Cancel + retry uses yt-dlp's retained partial file and `--continue`.
- Playlist support depends on the URL and source; current metadata analysis is configured for a single item (`--no-playlist`). Playlist queue expansion is a future enhancement.
- Format availability depends on the source. 4K is not guaranteed.
- MP3 conversion and merging require FFmpeg installed and available on PATH.
- The app currently downloads the selected media using yt-dlp; source restrictions and site terms still apply.
