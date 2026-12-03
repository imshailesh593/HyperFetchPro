# Roadmap and known gaps

## Done

- Segmented engine: probing (HEAD, ranged-GET fallback), dynamic halving of the largest segment, preallocated `.part` file with positional writes, state saved every ~2 s, validator check on resume, retry with backoff and `Retry-After`, per-download shared speed throttle, filename sanitising.
- Store, queues, categories, retry-to-back scheduling, start/stop times by day, sync queues (skip unchanged files), unique file names, global speed limit split across running downloads.
- Core host, local IPC, native-messaging host, MV3 extension (verified in a real Edge browser: capture, cookie forwarding, no duplicate left behind).
- Options dialog (folder, connections, speed limit, video-tool status/install/update), verified through the real UI.
- Scheduler and category editor dialogs, verified through the real UI (queue created with 3 parallel downloads and a 02:00–06:00 schedule; category created and persisted).
- Download limit (quota) with exact per-chunk counting in the engine, automatic resume after the period, persistence across restarts, queue-aware holding; sync queue repeat interval.
- Branding: product name HyperFetch Pro in the window, installer and extension, generated app icon (exe, taskbar, installer, title bar, extension toolbar) and version info; verified in the built app and installer.
- Packaging: self-contained build with bundled Node, per-user `Setup.exe` (Inno Setup) and zip; installing, running without Node on PATH, browser registration and uninstalling were verified.
- WinUI 3 app with the supplied design, including the video flow in the Add dialog (verified by driving the real UI: link from clipboard, Find video, download to a finished mp4).
- Playlists and channels: listed flat (fast), a checklist in the Add dialog, one quality for all selected videos, added to the main queue (verified with the real yt-dlp and in the real UI on a one-video channel; multi-video behaviour covered by tests with a fake yt-dlp).
- Videos from web pages: a download button over videos, toolbar and right-click entries; the app opens the Add dialog with the page and the browser's cookies (including HttpOnly logins). Verified in a real Edge: hover, click, dialog, and a login-only video downloaded. Cookies reach yt-dlp as a private temporary cookie file, deleted afterwards (verified with the real yt-dlp against a cookie-requiring local server).
- Download File Info window for browser downloads (name, category, folder, start now / later / cancel), and a tray icon with close-to-tray, start hidden at sign-in, and a single running copy. Verified with real Firefox, the installed browser registration and real mouse clicks on the tray icon and its Exit item.
- Download complete window after each finished download (Open, Open folder, Close). Open folder and Close were verified on the installed 0.5.2; Open is untested. No switch to turn it off yet.
- yt-dlp stays current: a daily background check (not while a video downloads) installs newer official releases, checksum-verified, with an Options switch and a manual *Check for update*. Verified against GitHub: an old release (2025.10.22) was updated to 2026.10.21 from the core and from the real Options dialog.
- Video progress is one continuous figure across the video and audio streams (checked against the real yt-dlp: 18 updates, total matched the sum of both streams).
- Media backend: format list, runner with pause/resume, checksum-verified yt-dlp installer (verified against the real release and a real public video), ffmpeg installer. Both were run against the real releases, and a real public video was downloaded, merged and checked with ffmpeg (19 s, video + audio, mp4).

## Next (suggested order)

1. **Video polish:** per-video quality for playlists, automatic stream detection in the extension (network sniffing), Instagram tried with a real logged-in account.
2. **More options:** proxy settings, file types and sites to skip for browser capture inside the app.
3. **Release polish:** code signing, auto-update of the app itself, MSIX or winget package.
4. **macOS app** (SwiftUI) over the same protocol; native-messaging manifests for macOS browsers; signing/notarization.
5. **Firefox:** a Mozilla-signed build so release Firefox can keep it (the extension itself is done); stream/video sniffing in the extension; Alt-key bypass.
6. **Site Grabber** (crawler with filters), FTP downloading in the engine, proxy support, site logins stored in the OS credential store, antivirus hook, CLI.
7. **Android** (separate Kotlin app with on-device yt-dlp).

## Known limitations

- Not yet tried against real internet servers beyond the yt-dlp/GitHub requests; engine tests use local servers.
- The extension was verified in Edge and Firefox Developer Edition (see BROWSER-INTEGRATION.md); Chrome, Brave, release Firefox and a Mozilla-signed build are untried, and only a direct file link was tested (no referrer, no login-protected site).
- Only YouTube and local test sites were tried for real. Instagram is verified only up to its logged-out error message and the cookie plumbing (a local site that requires a login cookie); a real logged-in Instagram download was not tried (it needs a real account). Long playlists are untested; playlist downloads run through the main queue one at a time by default.
- Proxy, FTP, checksums, and per-site connection limits are not implemented.
- The download limit can overshoot by roughly (connections x chunk size) = about 1 to 2 MB; video (yt-dlp) downloads are counted from progress reports and can overshoot more. The period is a fixed window from the first byte, not a rolling one. Only unit tests cover the automatic resume after a period (the shortest period is 6 minutes).
- Speed limit is divided evenly between running downloads (not by need).
- The installer is unsigned (SmartScreen warning). The icon is a simple generated design; a designer's version could replace it.
- Segment state lives in a `.part.json` beside each download rather than in the database.
- Windows only; ffmpeg auto-install is Windows only.
- No license chosen yet.

## Out of scope

Kernel network drivers (as IDM uses), DRM circumvention, iOS, any server component.
