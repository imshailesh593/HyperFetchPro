# Core protocol

The core (`apps/core-host`, bundled to `dist/host.mjs`) is a Node process that owns the engine, the scheduler and the database. A UI starts it as a child process and speaks **newline-delimited JSON** over its stdin/stdout. stdout carries only protocol lines; diagnostics go to stderr. When the UI closes the core's stdin, the core pauses every download, closes the database and exits.

```
→ {"id":1,"method":"download.add","params":{"url":"https://example.com/a.zip"}}
← {"id":1,"result":{ ...download row... }}
← {"id":1,"error":"Only http, https and ftp links are supported"}
← {"event":"download.progress","data":{ ... }}      (unsolicited)
```

`id` is a number chosen by the caller. Replies can arrive in any order. On start the core emits `{"event":"host.ready","data":{"pid":…,"dataDir":"…"}}`.

## Types

**Download row**

| Field | Type | Notes |
|---|---|---|
| `id` | number | |
| `url`, `finalUrl` | string, string\|null | `finalUrl` after redirects |
| `dir`, `filename` | string | destination is `dir` + `filename` |
| `size` | number\|null | bytes, null if unknown |
| `downloaded` | number | bytes (persisted about once a second) |
| `status` | `queued` `running` `paused` `completed` `failed` | |
| `categoryId`, `queueId` | number\|null | |
| `headers` | object | extra request headers (cookies, referer, …) |
| `error` | string\|null | last failure |
| `attempts`, `retryAt`, `queueOrder` | number | scheduler bookkeeping |
| `etag`, `lastModified` | string\|null | resume validators |
| `kind` | `http` \| `media` | media = yt-dlp |
| `format` | string\|null | yt-dlp format selector (media only) |
| `createdAt`, `completedAt` | epoch ms, epoch ms\|null | |

**Queue**: `id, name, kind ('download'|'sync'), maxParallel, startTime ('HH:MM'|null), stopTime, days (bitmask, bit0 = Sunday, 127 = every day), afterAction ('none'|'exit'|'shutdown'), repeatMinutes (sync only), running`.
**Category**: `id, name, extensions[], saveDir|null`.
**Segment**: `start, end (null if unknown), written` in bytes.

## Methods

| Method | Params | Result |
|---|---|---|
| `ping` | – | `{pong:true}` |
| `state.snapshot` | – | `{downloads[], queues[], categories[], settings:{defaultDir, speedLimit, maxConnections, quotaMb, quotaHours}, quota}` |
| `download.suggest` | `url` (http/https/ftp), optional `headers`, `filename` | `{filename, size, resumable, categoryId, dir}`: what `download.add` would do for the link, without adding it (a probe request, giving up after 8 seconds and falling back to the link's own name) |
| `capture` | `url`, optional `filename`, `referrer`, `userAgent`, `cookie` | `{asked:true}` after emitting `capture.request`, or the download row when `askOnCapture` is off (the browser extension reaches this through the local pipe) |
| `download.add` | `url` (http/https/ftp), optional `dir`, `filename`, `headers`, `categoryId`, `queueId`, `startNow` | download row. `startNow:true` starts at once; otherwise it is queued in the main queue |
| `download.start` | `id` | `{}` |
| `download.pause` | `id` | `{}` |
| `download.remove` | `id`, optional `deleteFiles` | `{}` (stops it first; `deleteFiles` removes the file and partial data) |
| `downloads.pauseAll` / `downloads.resumeAll` | – | `{}` (resume starts paused, failed and queued rows) |
| `queue.start` / `queue.stop` | `id` | `{}` |
| `queue.list` | – | queues with `running` |
| `queue.add` | `name`, optional `kind` (`download`\|`sync`), `maxParallel` (1–10), `startTime`/`stopTime` (`HH:MM` or null), `days` (0–127), `afterAction`, `repeatMinutes` (1–1440 or null; sync queues) | the queue |
| `queue.update` | `id` plus any of the same fields | updated queue (a time set to null clears it) |
| `queue.delete` | `id` (not 1 or 2) | `{deleted}`; its downloads become unqueued |
| `category.list` | – | categories |
| `category.add` | `name`, `extensions` (array or space/comma string), optional `saveDir` (absolute) | the category |
| `category.update` | `id` plus any of `name`, `extensions`, `saveDir` (`""`/null clears) | the category |
| `category.delete` | `id` | `{deleted}` |
| `settings.set` | any of `speedLimit` (bytes/s, 0 = unlimited), `maxConnections` (1–32), `defaultDir` (absolute), `quotaMb` (0 = off), `quotaHours` (0.1–720), `autoUpdateYtDlp` (boolean), `askOnCapture` (boolean, default true), `closeToTray` (boolean, default true; read by the UI) | `{}` |
| `media.status` | – | `{ytDlp:{path,version}\|null, ffmpeg:path\|null}` |
| `media.install` | – | installs yt-dlp; `{path, sha256}` |
| `media.update` | – | installs the newest yt-dlp only if the installed one is older; `{updated, from, to}` |
| `media.installFfmpeg` | – | installs ffmpeg (Windows); `{path, sha256}` |
| `media.info` | `url` (http/https), optional `headers` (a `Cookie` header is turned into a temporary cookie file for yt-dlp) | `{title, uploader, duration, thumbnail, webpageUrl, canMerge, formats[], playlist?}`; for a playlist, `playlist` is `{entries:[{id,title,url,duration}], truncated}` and `formats` are fixed choices where a format is `{id, label, ext, height, size, kind}` |
| `media.addMany` | `items` (array of `{url, title}`, 1-500), `format`, optional `ext`, `dir`, `headers`, `startNow` | `{added, ids}`; rows go to the main queue and `startNow` starts it |
| `media.add` | `url`, `title`, `format` (a format `id`), optional `ext`, `dir`, `headers`, `startNow` | download row with `kind:'media'` |

Errors are plain strings: `Missing string parameter: url`, `Unknown method: x`, `Video downloads are not available`, and so on.

## Events

| Event | Data |
|---|---|
| `download.changed` | `{download: row}` on any state change |
| `download.progress` | `{id, downloaded, size, speed, segments[]}` about four times a second per running download |
| `download.removed` | `{id}` |
| `queue.changed` | `{queueId, running}` |
| `queue.finished` | `{queueId, afterAction}`: the UI decides whether to exit or shut down |
| `capture.media` | `{url, referrer?, userAgent?, cookie?}`: the browser sent a video page; open the Add dialog for it |
| `capture.request` | `{url, filename?, headers?}`: a browser download was handed over and the app should ask where to save it (setting `askOnCapture`, on by default). The UI shows its Download File Info window, then calls `download.add` itself |
| `capture.added` | `{id}`: a browser download was handed over and started at once (`askOnCapture` off) |
| `media.updated` | `{from, to}` when the automatic check installed a newer yt-dlp |
| `quota.changed` | `{limitBytes, windowMs, used, blocked, resumeAt}` when the limit is reached, lifted or edited |
| `queues.changed`, `categories.changed` | `{}`: reload the list |
| `host.ready` | `{pid, dataDir}` |

## Local IPC (for the browser host)

Besides stdio, the core listens on a per-user endpoint: named pipe `\\.\pipe\DownloadManager.<username>` on Windows, `<dataDir>/dm.sock` (mode 0600) on macOS/Linux. Requests are one JSON line: `{"token":"…","method":"ping"|"capture","params":{…}}`; replies `{"ok":true,"result":…}` or `{"ok":false,"error":"…"}`. The token is generated on each start and written to `<dataDir>/ipc.token` (user-only), removed on exit. `capture` params: `url`, optional `filename`, `referrer`, `userAgent`, `cookie`. `media` (a video page from the browser) takes `url` (http/https), optional `referrer`, `userAgent`, `cookie`, replies `{ok:true}` and makes the core emit the `capture.media` event for the UI to open its Add dialog.
