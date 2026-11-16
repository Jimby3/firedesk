# FireDesk — Repurpose an Amazon Fire HD 8 as a Dedicated Windows PC Companion

## Instructions for Claude Code

You are the lead engineer for **FireDesk**, an open-source-oriented project to repurpose an aging Amazon Fire tablet into a responsive, dedicated touchscreen peripheral for a Windows gaming PC.

**Start with discovery and a feasibility assessment, not implementation.** Inspect the available development environment, ask for missing device/PC details, research and validate uncertain platform constraints, and produce an executable plan. Then implement in small, testable phases. Do not flash firmware, unlock a bootloader, disable critical packages, install drivers, or make destructive device changes without explicit approval and a documented rollback procedure.

The owner is a software engineer comfortable with development, terminals, ADB, and self-hosted tools. Favor a maintainable solution rather than a one-off demo, but avoid overengineering.

## 1. Project Vision

Turn a **2020 Amazon Fire HD 8 (10th generation)** into a desk-mounted, touchscreen PC companion. The device should boot or wake into a simple, polished fullscreen interface with multiple **horizontally swipeable pages**:

1. **Spotify / Media** — album artwork, now playing, play/pause, next/previous, seek where supported, PC volume, and optional playlist shortcuts.
2. **Stream Deck / Macros** — configurable button grids to trigger PC actions, hotkeys, Discord mute/deafen, launch apps, change audio outputs, etc.
3. **Third Monitor** — a **genuine extended Windows desktop**, not just a mirrored screen, ideally presented as one page inside the same interface.

Additional pages can be enabled later, especially:
- **Per-application audio mixer** (Spotify, Discord, game, browser).
- **PC telemetry** (CPU/GPU utilization, temperatures, RAM, VRAM, network).
- **RGB / fan / PC profile controls** via optional integrations.
- **Soundboard** with optional virtual audio device routing.
- **Context-aware layouts** based on foreground game/application.
- **Utility page** with timers, shortcuts, clipboard, notifications.

**Out of scope for MVP:** Ubuntu home server, Docker, Plex, AI agents, Claude/Codex orchestration, and smart-home integrations. The architecture can allow future plugins, but do not build these now.

## 2. Known Hardware and Unknowns

Tablet identified from the owner's photo as **Amazon Fire HD 8 (10th generation, 2020)**, approximately:
- 8-inch 1280×800 display.
- MediaTek MT8168-class SoC.
- 2 GB RAM (confirm actual model/variant).
- Fire OS / Android-based software.
- Touchscreen and Wi-Fi.

**Must verify before committing to platform decisions:**
- Exact Fire OS version/build and Android API level.
- Exact tablet model and hardware variant.
- Bootloader state and whether any **documented, reproducible, model-and-firmware-specific** unlock/recovery/custom ROM method exists.
- Whether the tablet supports the proposed Android runtime, browser/WebView codecs, kiosk behavior, USB debugging, and USB networking.
- Windows version (likely Windows 11, not yet confirmed), hardware, GPU, and network topology.
- Whether tablet will be connected by USB, Wi-Fi, or both.

Do **not** assume a recent unofficial LineageOS build is installable just because a download exists. Verify provenance, device codename, supported firmware, installation instructions, hardware support, known bugs, and recovery path. Do not present guessed success percentages as established facts.

## 3. UX Requirements

- One dedicated fullscreen app/environment, ideally no Amazon home UI during normal use.
- Large touch targets and low visual clutter; responsive on 2 GB RAM.
- Horizontal swipe navigation between pages with clear page indicators.
- **Edge-swipe or explicit navigation controls on the monitor page**, so gestures intended for Windows do not switch pages accidentally.
- Quick access to each page without repeatedly launching separate apps.
- Reconnect automatically when the PC restarts, sleeps, or network drops.
- Clear disconnected/reconnecting/error states; tablet must not freeze if PC is unavailable.
- Portrait/landscape handling, with **landscape first**.
- Configurable pages, button labels, icons, positions, and actions.
- Optional auto-launch on boot, keep-screen-awake while charging, brightness control, and screen-off behavior.
- Prefer local-first communication. No cloud dependency for basic macros or Windows display.

## 4. Proposed Architecture (To Validate)

### Tablet frontend

Preferred starting point: **lightweight React + TypeScript + Vite** UI served locally by the Windows companion, potentially wrapped in a small **native Android shell** (Kotlin/WebView) for kiosk mode, startup behavior, device integrations, and potentially embedded streaming.

Do not choose React Native, Electron-on-Android, or another heavy framework without demonstrating its benefits for this hardware. Consider a simple PWA first to validate performance and UX.

Responsibilities:
- Render page carousel and widgets.
- Manage touch input and gestures.
- Send authenticated commands to PC.
- Receive state changes via WebSocket or efficient polling.
- Host/launch or integrate the monitor-view client where technically feasible.
- Persist basic display preferences and cached UI configuration.

### Windows companion service

A lightweight Windows process/service or tray app responsible for:
- Local discovery/pairing and authentication.
- Exposing HTTP/WebSocket endpoints to tablet.
- Dispatching configurable macros and hotkeys.
- Media controls and track metadata, using OS media APIs where possible.
- Windows audio session enumeration and per-app volume controls.
- Telemetry via a suitable hardware-monitoring integration.
- Optional virtual display and low-latency desktop streaming integration.
- Configuration storage, logs, and auto-start.

Choose the implementation language after investigating Windows API access and existing libraries (e.g., C#/.NET for Windows-native APIs vs. a different justified stack). Separate actions from UI and use an allowlisted action registry instead of arbitrary unauthenticated command execution.

### Monitor integration — major technical risk

The user wants the tablet to act as **Windows display 3**, with an extended desktop that accepts dragged windows. Preferred UX: this is just another swipeable page.

Investigate and prototype, in order:

**Path A — Existing display app:** Use spacedesk or another established extended-display solution to prove this tablet and PC can support a genuine third monitor. Switching into the monitor may initially launch a separate Android app; this is an acceptable fallback, **not the ideal final UX**.

**Path B — Integrated monitor page:** Evaluate a virtual Windows display driver (prefer maintained, documented solutions), display capture, low-latency H.264/WebRTC or other hardware-compatible streaming, and pointer/touch input mapping. Determine whether a maintained browser-based viewer can be embedded in the dashboard without violating its licensing or relying on unsupported assumptions. Test codec support and latency on the actual tablet.

**Path C — Native Android viewer:** If WebView/browser streaming is too slow or touch input is poor, evaluate a native video decoder/viewer within the Android shell, while retaining the same UI navigation.

Requirements:
- True Windows extended desktop, independently configurable in Windows Display Settings.
- Target native 1280×800 initially, with adjustable resolution and FPS (start 15–30 FPS).
- Acceptable latency for Spotify/Discord/browser/utility windows; not intended for competitive gaming.
- Pointer/touch input forwarding if practical, with accurate coordinate mapping and sensible gesture arbitration.
- Graceful fallback when streaming/virtual display is unavailable.
- Document whether virtual display persists when tablet disconnects and how to cleanly remove it.

**Do not assume spacedesk can be embedded inside a React page** or that Moonlight-style desktop streaming automatically creates an extended monitor. Those are separate capabilities requiring verification.

## 5. Fire OS Removal / Kiosk Strategy

Goal: remove the feeling of using a bloated Amazon tablet, preferably by replacing Fire OS if safely possible.

**Track 1 — Safe baseline (default):**
- Use ADB to inventory packages and services.
- Test a lightweight fullscreen browser/PWA or Android shell.
- Disable only identified nonessential Amazon packages, with backup commands and restore instructions.
- Configure launcher/kiosk/startup behavior as far as the installed firmware permits.
- Measure responsiveness, memory use, and battery/charging behavior.
- Do not remove core system packages or factory reset without explicit approval.

**Track 2 — Custom ROM investigation (optional, not MVP blocker):**
- Research bootloader unlock availability for the **exact 10th-gen model and current Fire OS build**.
- Verify whether a LineageOS/AOSP build is genuinely usable and has working Wi-Fi, touchscreen, audio, charging, sleep/wake, video decoding, and recovery.
- Require trusted sources, install steps, backups, and an unbrick plan before any flash.
- If bootloader is locked or the process is unsafe/unproven, stop and continue with Track 1.

A stripped-down Fire OS with a reliable kiosk app is an acceptable shipping result. A full custom ROM is a bonus, not a dependency.

## 6. MVP Scope and Acceptance Criteria

### MVP 0 — Hardware validation
- Collect tablet OS/build details and PC/network details.
- Demonstrate reliable tablet-to-PC communication.
- Benchmark a minimal fullscreen UI and gesture handling.
- Validate whether existing third-display software can extend the desktop to the tablet.
- Produce a go/no-go decision on integrated display streaming and OS replacement.

### MVP 1 — Useful daily companion
- Three navigable pages: Spotify, Macros, Monitor.
- Spotify or Windows media session playback controls and track information.
- At least six configurable macros, including one keyboard shortcut and one app launch.
- Pairing/authentication; no unauthenticated remote execution.
- Persistent config and reconnect behavior.
- Monitor page works at least via documented external-app fallback.
- Fullscreen/kiosk-style startup and responsive interactions on the actual tablet.

### MVP 2 — Integrated monitor page
- Third monitor displayed *inside* the page carousel, if feasible.
- Correct Windows extended-display semantics and optional touch forwarding.
- Gesture handling that doesn't interfere with normal desktop interactions.
- Measured latency, FPS, CPU load, memory, and Wi-Fi/USB reliability.

### MVP 3 — Quality and expansion
- Audio mixer page.
- PC telemetry page.
- Drag-and-drop or otherwise easy layout editor.
- Profiles, context-aware page switching, and optional integrations.
- Packaging and installer for Windows companion; repeatable Android deployment.

## 7. Security, Reliability, and Performance

- Restrict companion service to LAN or an authenticated channel; no public internet exposure by default.
- Pair tablet and PC explicitly; store a revocable device token or comparable credential.
- Validate all actions server-side; require confirmation for shutdown/restart/destructive commands.
- Use least privilege; don't run the companion as administrator by default.
- Avoid arbitrary shell execution in user-created macros unless deliberately enabled with clear safeguards.
- Include a safe way to exit kiosk mode, recover from network loss, and restore Fire OS package changes.
- Keep UI memory footprint low; avoid large animation libraries and continuous unnecessary polling.
- Document charging, battery health, heat, and screen burn-in considerations for permanent desk use.

## 8. Deliverables

Create a repository with:

- `README.md` — overview, hardware support, screenshots when available, quick start.
- `docs/feasibility.md` — verified findings, sources, risks, tested vs. untested claims.
- `docs/architecture.md` — components, protocols, diagrams, tradeoffs.
- `docs/device-setup.md` — ADB, kiosk, reversible debloat, optional ROM notes.
- `docs/monitor-options.md` — external app vs. integrated monitor comparison and prototype results.
- `docs/roadmap.md` — prioritized milestones, tasks, and acceptance criteria.
- Tablet frontend and Windows companion source code.
- Automated tests for action routing, auth, config, and UI navigation.
- Repeatable development/build/run instructions.

## 9. Initial Claude Code Task

**First response:**
1. Restate the goal and identify the highest-risk assumptions.
2. Inspect the current repository/environment, if any.
3. Ask only the critical missing questions needed for the first prototype (Fire OS build, Windows version, USB vs. Wi-Fi preference, and whether touch interaction on monitor is required).
4. Research/verify model-specific OS options and credible virtual display/streaming integrations; clearly distinguish verified facts from hypotheses.
5. Propose a concise technical stack and a step-by-step prototype plan.
6. Start with the **smallest demonstrable vertical slice**: tablet fullscreen UI + working PC connection + a media-control action, then test a true extended display separately.

**Do not begin by writing a custom OS, virtual display driver, or entire feature suite.** Prove the existing hardware can do the job first, then iterate toward the seamless swipeable experience.

## 10. Non-Goals and Product Principles

- No server/AI-agent integrations yet.
- No subscription or cloud requirement for basic functions.
- No attempt to turn the tablet into a general-purpose Linux workstation.
- No dangerous flashing just to remove Amazon branding.
- Prioritize **daily usability, fast startup, reliable reconnection, and reversible changes** over technical novelty.
- Keep the project adaptable to other aging Android tablets in the future.
