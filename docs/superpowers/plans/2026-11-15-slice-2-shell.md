# FireDesk Slice 2 (Tablet shell and pairing) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The tablet boots straight into a fullscreen FireDesk with no taps. Home returns to FireDesk. Only a paired tablet can control the PC.

**Architecture:** The companion adds a 6-digit pairing flow that sets a long-lived `HttpOnly` cookie. `/ws` and `/art` require that cookie. The web UI owns pairing and reconnect. A small Kotlin app hosts the UI in a fullscreen WebView. It shows a native offline screen until the first load succeeds. An accessibility service brings FireDesk back when the Fire launcher appears.

**Tech Stack:** Slice 1 stack, plus Kotlin, Android Gradle Plugin 8.5, JDK 17, Android SDK platform 34. `minSdk 28`, `targetSdk 28`.

**Spec:** `docs/superpowers/specs/2026-11-15-firedesk-design.md`. Initiative: `Jimby3/backlog#532`. Builds on `docs/superpowers/plans/2026-11-15-slice-1-media.md`.

## Changes to the spec (Claude's calls)

- **Token in a cookie, not held by the shell.** The UI pairs and the WebView keeps the cookie. One flow works in the shell and in Silk, and `<img>` art loads with auth for free.
- **mDNS dropped.** The companion binds to `10.0.0.77`, so it cannot start at all if the PC IP changes. Instead, Jimmy sets a DHCP reservation for the PC and the tablet in the router.
- **Screen on while charging** uses the system setting `stay_on_while_plugged_in`, set over ADB, not app code.
- **`targetSdk 28`.** This is a sideloaded app, so there are no store rules to meet, and it avoids newer background limits.

## Global Constraints

- Package `com.jimby.firedesk`. PC URL `http://10.0.0.77:47800/` as a `BuildConfig` field.
- Cookie `fd_token`: 32 random bytes, base64url, `HttpOnly`, `SameSite=Strict`, `Max-Age` 10 years.
- Config `%APPDATA%\FireDesk\config.json` stores only SHA-256 hashes of tokens. Path override: config key `FireDesk:ConfigPath`.
- Pair code: 6 digits, valid 10 minutes. The code rotates after 5 wrong attempts. It is logged to the console (a tray window comes in Slice 4).
- `/ws` and `/pair` reject a request with an `Origin` header that does not match `Host`.
- An unpaired WebSocket gets close code `4401`.
- Server sends `{"type":"ping"}` every 10 s. The client reconnects after 25 s of silence.
- The JS bridge exposes exactly one method, `FireDesk.exit()`. No other native calls from web content.
- All device changes go into `device/apply-setup.sh` with an undo in `device/restore-debloat.sh`.

## Review Focus

1. Tablet reboot with the PC on: FireDesk is on screen with no taps. Manual check in Task 6.
2. PC off when the tablet boots: the native offline screen shows, then FireDesk loads once the PC is up. Manual check in Task 4.
3. Revoked or unknown cookie: the UI shows the pairing screen, not an endless "Reconnecting". Test in Task 3.
4. Wrong pair code: an error message, and the code rotates after 5 misses. Test in Task 1.
5. Silent Wi-Fi drop: the UI reconnects within 25 s. Test in Task 3.

---

### Task 1: Companion pairing and auth

**Files:**
- Create: `companion/src/FireDesk.Companion/Pairing.cs`, `companion/tests/FireDesk.Companion.Tests/PairingTests.cs`
- Modify: `Program.cs`, `StateHub.cs`, `ServerTests.cs`

**Interfaces:**
- Produces:
  - `class Pairing(string configPath, TimeProvider clock)`.
    - `string Code { get; }` rotates on expiry.
    - `string? TryPair(string code)` returns a new token or null.
    - `bool IsValid(string? token)`.
  - `POST /pair` with body `{"code":"123456"}`. Returns 204 plus `Set-Cookie`, or 403 `{"message":"wrong code"}`.
  - `/ws` without a valid cookie accepts, then closes with `4401`. `/art` without a valid cookie returns 401.

- [ ] **Step 1: Failing tests** in `PairingTests.cs` (use `FakeTimeProvider` from `Microsoft.Extensions.TimeProvider.Testing`):
  - `Right_code_returns_token_and_persists_hash`: the token is not null and `IsValid(token)` is true. A new `Pairing` on the same path also accepts it. The file does not contain the raw token.
  - `Wrong_code_returns_null`.
  - `Five_misses_rotate_code`: `Code` changes after the 5th miss.
  - `Code_expires_after_10_minutes`: advance 10 min + 1 s, and the old code fails.
  - `Unknown_token_invalid`: `IsValid("x")` and `IsValid(null)` are false.
- [ ] **Step 2: Failing tests** in `ServerTests.cs`:
  - Test setup sets `FireDesk:ConfigPath` to a temp file and pairs through `/pair` with `Pairing.Code` from DI. The existing tests run with the cookie.
  - `Unpaired_ws_closes_4401`.
  - `Unpaired_art_401`.
  - `Pair_wrong_code_403`.
  - `Foreign_origin_rejected`: `/pair` with `Origin: http://evil` returns 403.
- [ ] **Step 3:** Run `scripts/sync-pc.sh test`. Expected: the new tests FAIL.
- [ ] **Step 4:** Implement. Use `RandomNumberGenerator` for the code and the token. Use `CryptographicOperations.FixedTimeEquals` for the code check. Write config atomically (temp file plus `File.Move` with overwrite).
- [ ] **Step 5:** Run the tests. Expected: all PASS. Commit.

### Task 2: Server heartbeat

**Files:** Modify `StateHub.cs`, `ServerTests.cs`.

- [ ] **Step 1: Failing test** `Ping_every_interval`: `StateHub` takes `TimeSpan pingEvery` (DI default 10 s, test 100 ms). After the state message, the next message has `type == "ping"`.
- [ ] **Step 2:** Implement with a `PeriodicTimer` that calls `Broadcast` with the ping JSON.
- [ ] **Step 3:** Run the tests. Expected: PASS. Commit.

### Task 3: UI pairing, heartbeat watchdog, exit gesture

**Files:**
- Create: `ui/src/PairScreen.tsx`
- Modify: `ui/src/connection.ts`, `ui/src/App.tsx`, `ui/src/main.tsx`, tests

**Interfaces:**
- `Status` gains `'unpaired'`. A close code `4401` sets `'unpaired'` and stops reconnecting. `connection.retry()` starts again after pairing.
- Watchdog: any message resets a 25 s timer. On expiry it calls `ws.close()`, and the normal reconnect follows.
- `PairScreen({ onPaired })` posts `/pair`, shows "Wrong code" on 403, and calls `onPaired` on 204.
- Clock long-press for 3 s calls `confirm("Exit FireDesk?")`, then `window.FireDesk?.exit()`.

- [ ] **Step 1: Failing tests:**
  - `4401 close sets unpaired and does not reconnect`: advance 10 s and see one socket only.
  - `silence for 25s closes the socket`: no message for 25 s means `close` was called and the status is `reconnecting`.
  - `pair screen shows on unpaired`.
  - `wrong code shows error`: mock `fetch` with 403.
  - `long-press clock 3s calls FireDesk.exit after confirm`.
- [ ] **Step 2:** Run `npm --prefix ui test -- --run`. Expected: FAIL.
- [ ] **Step 3:** Implement. Ignore `ping` messages after the watchdog reset. `PairScreen` is a numeric input (`inputmode="numeric"`, `maxlength=6`) plus one button, in mockup tokens.
- [ ] **Step 4:** Run the tests. Expected: PASS. Commit.

### Task 4: Android toolchain and shell app

**Files:**
- Create: `android/` (Gradle wrapper, `settings.gradle.kts`, `app/build.gradle.kts`), `app/src/main/AndroidManifest.xml`, `app/src/main/java/com/jimby/firedesk/MainActivity.kt`, `app/src/main/res/layout/offline.xml`, `scripts/install-apk.sh`

**Interfaces:**
- Produces: `MainActivity` (launcher and `singleTask`) and `object Kiosk { fun paused(ctx): Boolean; fun setPaused(ctx, Boolean) }` in SharedPreferences. Task 5 uses it.

- [ ] **Step 1:** Install JDK 17 (Temurin tarball into `~/.local/jdk-17`, no sudo) and Android command-line tools into `~/.local/android-sdk`. Then `sdkmanager "platforms;android-34" "build-tools;34.0.0"`. Verify with `sdkmanager --list_installed`.
- [ ] **Step 2:** Write the Gradle project: AGP 8.5.2, Kotlin 1.9.24, `compileSdk 34`, `minSdk 28`, `targetSdk 28`, `buildConfigField PC_URL`, and no AndroidX beyond `core-ktx`. Debug build only (sideload).
- [ ] **Step 3:** Write `MainActivity`:
  - Setup: `sensorLandscape`, immersive sticky in `onWindowFocusChanged`, and JavaScript, DOM storage, and cookies enabled.
  - Offline handling: `onReceivedError` for the main frame swaps in `offline.xml` ("PC offline, retrying"). It retries at 2, 4, 8, then every 15 s.
  - `addJavascriptInterface` holds one object with `@JavascriptInterface fun exit()`. It calls `Kiosk.setPaused(true)`, flushes cookies, and opens the Fire launcher.
  - `onResume` calls `Kiosk.setPaused(false)`, and `onPause` flushes cookies.
  - Back press does nothing.
- [ ] **Step 4:** `scripts/install-apk.sh` runs `./gradlew assembleDebug`, copies the APK to the PC, runs `adb install -r`, and starts the activity.
- [ ] **Step 5:** Verify on the device:
  - FireDesk fills the screen with no Silk bars.
  - Stop the companion: the UI shows "Reconnecting".
  - Force-stop the app with the companion down, then start it: the offline screen shows, and FireDesk loads after the companion starts.
- [ ] **Step 6:** Commit.

### Task 5: Home hijack, boot start, device settings

**Files:**
- Create: `android/app/src/main/java/com/jimby/firedesk/HomeService.kt`, `BootReceiver.kt`, `res/xml/home_service.xml`, `device/apply-setup.sh`
- Modify: `AndroidManifest.xml`, `device/restore-debloat.sh`, `device/NOTES.md`

- [ ] **Step 1: Spike.** `HomeService` listens for `TYPE_WINDOW_STATE_CHANGED`. When `packageName == "com.amazon.firelauncher"` and `!Kiosk.paused`, it starts `MainActivity` with `NEW_TASK | REORDER_TO_FRONT`. Enable it with `settings put secure enabled_accessibility_services com.jimby.firedesk/.HomeService` and `settings put secure accessibility_enabled 1`. Press Home with `adb shell input keyevent KEYCODE_HOME`. Expected: FireDesk returns within 1 s. Record the flash length in `device/NOTES.md`.
- [ ] **Step 2:** `BootReceiver` handles `BOOT_COMPLETED` and starts `MainActivity`.
- [ ] **Step 3:** `device/apply-setup.sh` applies the two accessibility settings and `settings put global stay_on_while_plugged_in 7`. Read the old values first and log them to `device/NOTES.md`. Add the undo lines to `restore-debloat.sh`.
- [ ] **Step 4:** Verify:
  - Home press returns to FireDesk.
  - Reboot, waiting 30 s first: FireDesk is on screen with no taps.
  - Long-press the clock, then confirm: the Fire launcher stays.
  - Open FireDesk again: the hijack works again.
- [ ] **Step 5:** Commit.

### Task 6: Pair and soak

- [ ] **Step 1:** Restart the companion. Read the code from `/tmp/firedesk.log` and enter it on the tablet. Expected: media page.
- [ ] **Step 2:** Revoke: delete the token from `config.json` and restart the companion. Expected: the pairing screen, not "Reconnecting".
- [ ] **Step 3:** Pair again. Reboot the tablet. Expected: FireDesk with media and no taps.
- [ ] **Step 4:** Jimmy judges feel. Comment the results on `Jimby3/backlog#532`. Commit fixes.
