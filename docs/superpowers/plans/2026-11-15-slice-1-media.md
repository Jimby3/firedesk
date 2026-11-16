# FireDesk Slice 1 (Media end to end) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The PC companion serves the Media page to the tablet browser, streams live now-playing state, and runs play/pause, next, and previous.

**Architecture:** An ASP.NET Core (Kestrel) console app on the PC reads Windows media sessions and pushes `state` messages over one WebSocket. A Vite + Preact UI, built on the home server, is copied into the companion's `wwwroot`. The tablet opens it in Silk for this slice. The Kotlin shell comes in Slice 2.

**Tech Stack:** C# .NET 8 (`net8.0-windows10.0.19041.0`), xUnit, `Microsoft.AspNetCore.Mvc.Testing`; Vite, TypeScript, Preact, Vitest.

**Spec:** `docs/superpowers/specs/2026-11-15-firedesk-design.md`. Initiative: `Jimby3/backlog#532`.

## Global Constraints

- Companion runs non-elevated. No `shell` action type exists, now or later.
- Companion binds to the PC LAN IP only (`10.0.0.77`), never `0.0.0.0`. Port: `47800` (Claude's call).
- WebSocket at `/ws`, JSON. PC sends `state` on change only. No polling from the tablet.
- Tablet sends `action` with an action ID only. PC replies `ack` or `error`.
- Album art goes over HTTP at `/art/{key}`, never inside the WebSocket.
- UI targets Amazon WebView / Silk Chromium 126 (`build.target: "chrome126"`).
- UI look follows `mockup/index.html`: same tokens, same Media layout, pointerdown press feedback.
- Pairing and tokens are Slice 2. Slice 1 actions are media only.

## Review Focus

1. No media session (Spotify closed): UI shows "Nothing playing" and disabled controls. Nothing throws. Test in Task 2 and Task 5.
2. The active session changes (Spotify to browser): state follows the new current session. Manual check in Task 6.
3. Companion restarts: the UI shows "Reconnecting", then gets fresh state. Test in Task 5.
4. Track with no art: UI shows the placeholder tile, no broken image. Test in Task 5.
5. Malformed JSON or unknown action ID: the PC replies `error` and keeps the socket open. Test in Task 2 and Task 4.

---

## File Structure

```
companion/
  FireDesk.sln
  src/FireDesk.Companion/
    FireDesk.Companion.csproj   net8.0-windows10.0.19041.0, Web SDK
    Program.cs                  host, Kestrel bind, endpoints
    Protocol.cs                 message records + JSON options
    IMedia.cs                   IMedia interface + MediaState record
    ActionRouter.cs             action ID -> IMedia call
    WindowsMedia.cs             GSMTC implementation of IMedia
    StateHub.cs                 socket list, broadcast on change
    wwwroot/                    built UI (git-ignored)
  tests/FireDesk.Companion.Tests/
    ActionRouterTests.cs
    ServerTests.cs              WebApplicationFactory + FakeMedia
    FakeMedia.cs
ui/
  package.json, vite.config.ts, tsconfig.json, index.html
  src/main.tsx, src/tokens.css
  src/connection.ts             reconnecting socket client
  src/MediaPage.tsx
  src/*.test.ts(x)
scripts/
  sync-pc.sh                    build UI, rsync repo to PC, run dotnet there
```

---

### Task 1: Toolchain and sync script

**Files:**
- Create: `scripts/sync-pc.sh`, `.gitignore`

- [ ] **Step 1:** Install the .NET 8 SDK on the PC: `winget.exe install --id Microsoft.DotNet.SDK.8 -e --accept-source-agreements --accept-package-agreements`.
- [ ] **Step 2:** Verify: `ssh jimmy-pc-wsl '"/mnt/c/Program Files/dotnet/dotnet.exe" --list-sdks'`. Expected: a line starting `8.0.`.
- [ ] **Step 3:** Write `scripts/sync-pc.sh`. It runs `npm --prefix ui run build` (skip if `ui/` has no `package.json`), then `rsync -a --delete --exclude node_modules --exclude bin --exclude obj --exclude .git` the repo to `jimmy-pc-wsl:/mnt/c/Users/jimmy/firedesk/`. Any arguments run on the PC as `cd C:\Users\jimmy\firedesk\companion && dotnet <args>` through `cmd.exe /c`. Example: `scripts/sync-pc.sh test`.
- [ ] **Step 4:** `.gitignore`: `bin/ obj/ node_modules/ companion/src/FireDesk.Companion/wwwroot/ ui/dist/`.
- [ ] **Step 5:** Commit.

### Task 2: Protocol and action router

**Files:**
- Create: `companion/FireDesk.sln`, `src/FireDesk.Companion/{FireDesk.Companion.csproj,Protocol.cs,IMedia.cs,ActionRouter.cs}`, `tests/FireDesk.Companion.Tests/{ActionRouterTests.cs,FakeMedia.cs}`

**Interfaces:**
- Produces:
  - `record MediaState(string? Title, string? Artist, string? Album, string Status, string? ArtKey, long PositionMs, long DurationMs)`. `Status` is `"playing" | "paused" | "stopped" | "none"`. `MediaState.None` has all nulls, `"none"`, zeros.
  - `interface IMedia { MediaState Current { get; } event Action? Changed; Task<bool> PlayPause(); Task<bool> Next(); Task<bool> Previous(); byte[]? Art(string key); }`
  - Messages (camelCase JSON, `type` discriminator): in `{"type":"action","id":string,"req":int}`; out `{"type":"state","media":MediaState}`, `{"type":"ack","req":int}`, `{"type":"error","req":int?,"message":string}`.
  - `class ActionRouter(IMedia media) { Task<string> Handle(string json) }` returns the reply JSON.
  - Action IDs: `media.playPause`, `media.next`, `media.previous`.

- [ ] **Step 1: Failing tests** in `ActionRouterTests.cs`:
  - `PlayPause_calls_media_and_acks`: `Handle("{\"type\":\"action\",\"id\":\"media.playPause\",\"req\":7}")` returns `{"type":"ack","req":7}`. `FakeMedia.PlayPauseCalls == 1`.
  - `Unknown_id_returns_error`: id `system.shell` returns `type == "error"`, `req == 7`, and no fake call count changes.
  - `Malformed_json_returns_error`: `Handle("not json")` returns `type == "error"`, `req == null`.
  - `Media_failure_returns_error`: `FakeMedia.Result = false`, playPause returns `error` with message `"no media session"`.
- [ ] **Step 2:** Run `scripts/sync-pc.sh test`. Expected: compile FAIL (types missing).
- [ ] **Step 3:** Implement the records, `IMedia`, and `ActionRouter`. Map IDs with a `switch`. Catch `JsonException` for malformed input.
- [ ] **Step 4:** Run `scripts/sync-pc.sh test`. Expected: 4 PASS.
- [ ] **Step 5:** Commit.

### Task 3: Windows media source

**Files:**
- Create: `src/FireDesk.Companion/WindowsMedia.cs`

**Interfaces:**
- Consumes: `IMedia`, `MediaState` (Task 2).
- Produces: `sealed class WindowsMedia : IMedia, IDisposable` with `static Task<WindowsMedia> Create()`.

- [ ] **Step 1:** Implement with `GlobalSystemMediaTransportControlsSessionManager.RequestAsync()`. Follow `CurrentSessionChanged`. On the current session, subscribe `MediaPropertiesChanged`, `PlaybackInfoChanged`, `TimelinePropertiesChanged`, and raise `Changed` after each rebuild of `Current`. No session gives `MediaState.None`. Read the thumbnail stream into memory. `ArtKey` is the first 12 hex chars of its SHA-1. Keep only the latest art. `Art(key)` returns bytes when the key matches, else null. Commands return the `Try*Async` result, or `false` with no session.
- [ ] **Step 2:** Add a `--probe` flag in `Program.cs` that prints `Current` as JSON on each `Changed` event, then exits on Enter.
- [ ] **Step 3:** Run `scripts/sync-pc.sh run --project src/FireDesk.Companion -- --probe` with Spotify playing. Expected: JSON with the real title and `"status":"playing"`. Pause in Spotify, then a new line with `"paused"`.
- [ ] **Step 4:** Commit.

### Task 4: Server, WebSocket, art endpoint

**Files:**
- Create: `src/FireDesk.Companion/StateHub.cs`, `tests/FireDesk.Companion.Tests/ServerTests.cs`
- Modify: `src/FireDesk.Companion/Program.cs`

**Interfaces:**
- Consumes: `IMedia`, `ActionRouter` (Task 2), `WindowsMedia` (Task 3).
- Produces: `public partial class Program` (for `WebApplicationFactory`). `IMedia` is registered as a singleton. Tests replace it with `FakeMedia`.

- [ ] **Step 1: Failing tests** in `ServerTests.cs` (WebSocket client from `factory.Server.CreateWebSocketClient()`):
  - `Connect_sends_state_first`: the first message has `type == "state"` and `media.title` equal to the fake title.
  - `Change_broadcasts_state`: set a new fake state and raise `Changed`. The next message has the new title.
  - `Action_gets_ack`: send playPause `req 1`. Receive `ack req 1`.
  - `Bad_message_keeps_socket_open`: send `"not json"`. Receive `error`. Then send playPause and receive `ack`.
  - `Art_returns_bytes_or_404`: GET `/art/{fake key}` gives 200 `image/jpeg`. GET `/art/nope` gives 404.
- [ ] **Step 2:** Run `scripts/sync-pc.sh test`. Expected: the 5 new tests FAIL.
- [ ] **Step 3:** Implement. `StateHub` holds open sockets. It sends `state` to a new socket, and to all sockets on `IMedia.Changed`. A per-socket `SemaphoreSlim` serializes sends. A failed send drops that socket. `Program.cs` listens on `http://10.0.0.77:47800` (override with `--urls`). It serves `wwwroot` with `UseDefaultFiles` + `UseStaticFiles`, `/ws`, and `/art/{key}`.
- [ ] **Step 4:** Run `scripts/sync-pc.sh test`. Expected: all 9 PASS.
- [ ] **Step 5:** Commit.

### Task 5: Media page UI

**Files:**
- Create: `ui/` per the file structure.

**Interfaces:**
- Consumes: the Task 2 message shapes.
- Produces:
  - `connect(url: string, onState: (m: MediaState) => void, onStatus: (s: "connecting" | "open" | "reconnecting") => void, socketFactory?: (u: string) => WebSocket): { send(id: string): void, close(): void }`.
  - Reconnect backoff: 0.5 s, 1 s, 2 s, then 5 s cap.
  - `send` returns without error while the socket is closed. It drops the message.

- [ ] **Step 1:** Scaffold `npm create vite@latest ui -- --template preact-ts`. Add `vitest`, `jsdom`, `@testing-library/preact`. Set `build.target: "chrome126"` and `build.outDir: "../companion/src/FireDesk.Companion/wwwroot"` with `emptyOutDir: true`. Set the dev proxy for `/ws` and `/art`. Copy the `:root` tokens from `mockup/index.html` into `src/tokens.css`.
- [ ] **Step 2: Failing tests:**
  - `connection.test.ts`, `state message calls onState`: a fake socket emits `{"type":"state",...}`, and `onState` gets the media object.
  - `connection.test.ts`, `close triggers reconnecting then reconnect after 500ms`: use fake timers. A close calls `onStatus("reconnecting")`. After 500 ms the factory is called a second time.
  - `MediaPage.test.tsx`, `none state`: `status:"none"` renders "Nothing playing", and the play button is `disabled`.
  - `MediaPage.test.tsx`, `no art shows placeholder`: `artKey:null` renders no `<img>` and does render `.art-placeholder`.
  - `MediaPage.test.tsx`, `play tap sends action`: `pointerdown` on play calls `send("media.playPause")`.
  - `MediaPage.test.tsx`, `reconnecting banner`: status `"reconnecting"` shows the text "Reconnecting".
- [ ] **Step 3:** Run `npm --prefix ui test -- --run`. Expected: FAIL.
- [ ] **Step 4:** Implement `connection.ts` and `MediaPage.tsx`. Port the mockup's Media page markup and CSS. Art `src` is `/art/${artKey}`. Fire actions on `pointerdown` and add the pressed class. Interpolate the progress bar locally from `positionMs` while `playing`.
- [ ] **Step 5:** Run the tests. Expected: 6 PASS. Run `npm --prefix ui run build`. Expected: files in `wwwroot`.
- [ ] **Step 6:** Commit.

### Task 6: End to end on the tablet

- [ ] **Step 1:** Run `scripts/sync-pc.sh run --project src/FireDesk.Companion` in a background tmux window on the PC, with Spotify playing.
- [ ] **Step 2:** Ask Jimmy to add the firewall rule. Claude does not add it. Command (elevated): `New-NetFirewallRule -DisplayName "FireDesk companion" -Direction Inbound -Protocol TCP -LocalPort 47800 -RemoteAddress 10.0.0.144 -Profile Private -Action Allow`.
- [ ] **Step 3:** On the tablet, `adb shell am start -a android.intent.action.VIEW -d http://10.0.0.77:47800/ com.amazon.cloud9`. Take an `adb exec-out screencap -p` screenshot. Expected: the real track title and art.
- [ ] **Step 4:** Tap play/pause on the tablet. Expected: Spotify pauses, and the tablet shows paused within 1 s.
- [ ] **Step 5:** Review Focus checks: close Spotify ("Nothing playing"), play a YouTube video (state follows), and restart the companion ("Reconnecting", then recovery).
- [ ] **Step 6:** Jimmy judges tap feel. Commit any fixes. Comment the result on `Jimby3/backlog#532`.

---

Slices 2 to 4 get their own plans after Slice 1 runs on the device.
