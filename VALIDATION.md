# Validation

[GitHub Actions runs](https://github.com/Loukious/soundboard-lab/actions/workflows/build-release.yml) contain build/test results. Releases include `build-info.json` with the source commit and test scope, and `sha256.json` with file hashes. `SHA256SUMS.txt` verifies the ZIP.

## CI scope

`build.ps1 -CI` runs on Windows x64 without physical audio devices:

| Suite | Coverage |
|---|---|
| Native | Actual APO COM callbacks, aggregation/lifetime, gains, voice blocking, pause/stop, formats, queue backpressure, multiple consumers, vendor-effect wrapping, concurrency, cross-process shared memory. |
| Audio engine, offline | PCM conversion, loudness/normalization, independent speaker/voice targets in all play modes, twenty-decibel source differences, normalization off/fixed mode, editing, encoding/MP3 bitrates, gain isolation, cursor arithmetic, bounded forwarding queues, independent clip/live gain, clipping, pause and clip completion. Simulated application sessions verify process isolation, Mixer readback, and gain applied once. |
| Services | Library recovery/export, persistence, playback statistics preserve dirty state and undo/redo while remaining recoverable, simulated hotkey dispatch/capture/conflicts, Auto Keys, pipes, toggle/hold forwarding, key/modifier release, repeat rejection, cancellation during startup. |
| Save/restart recovery | Clean saves and statistics remain clean after restart; unsaved edits and save targets survive recovery. Changed/missing save files remain dirty. Legacy default saves are recognized without discarding statistics. |
| Menu responsiveness | Held status reads leave main-menu handlers and the dispatcher responsive, coalesce repeated polls, and reject results for old devices. Tray popup requests defer/reuse/cancel without OS input. Native status observation preserves producer ownership, queued audio, gains and diagnostics. |
| Desktop input responsiveness | Hooks are installed on a dedicated thread, start/stop repeatedly without leaks, and keep push/release order while bindings are replaced concurrently. Recording a shortcut completes while the UI thread is blocked. Microphone open/close runs on workers in request order, using fakes. No keys are injected. |
| WPF, layout-only | Actual hidden controls, app-only title with an unsaved marker for edits/reordering/category removal, save clears the marker and playback preserves dirty state, search navigation, category initials/editor labels/count alignment, status highlights, percentage feedback, missing sounds/color swatches, hotkey editors, menus, Preferences layouts/dependencies, forwarding controls/default-off state, unshown device setup. No playback/capture. |
| Sound identity and row numbers | Per-sound shortcut targets survive category changes, sorting, moves and library recovery. Actual recycled # cells are checked while scrolling both ways through 275- and 600-sound lists, including sorting, category filtering, moves and removals. Numbers restart at 1 in each category; numeric search follows the displayed rows. |
| Column resize and sound dragging | Actual header-gripper drag events keep the resized width and column order; header, scrollbar and hotkey-cell gestures cannot start a sound drag. Sound-row dragging still targets the pressed sound. No OS input or mouse capture. |
| Installer plan | Pure fixtures preserving/chaining/restoring vendor effects across mode changes, repair, invalid-backup rejection. Scripts are parsed without running setup. |
| Compiled device setup | In-memory installation, repair, mode changes, selection changes and restoration, including rollback after partial writes, backup failures and removal failures. Published helper/IPC runs a read-only configuration check without elevation. |
| GUI helper | Repeated PowerShell helper loading and refusal to run interactive tests without explicit opt-in. |
| Release workflow | Offline publishing fixtures check shared ZIPs, automatic version tags, annotated tags, existing-release preservation, prereleases, and rejection of corrupt or mismatched build artifacts. |

CI does not install an APO, restart Windows Audio, change volume, send OS input, or show windows. It skips physical audio endpoints and installed speech voices; successful CI does not claim live microphone/voice-app compatibility.

## Local checks

Default `build.ps1` additionally runs muted WASAPI playback, seeking/retriggering, desktop loopback recording, SAPI synthesis, and hidden playback controls. These tests do not change Windows endpoint/session volume or start physical microphone capture.

Both actual process-loopback capture modes were initialized locally, then stopped without microphone injection:

```powershell
dotnet run --project tests/engine -- --offline --forwarding-capture
```

This opt-in capture test targets the test process and writes no recording. The forwarding mixer/state machine/hotkey handling have deterministic tests. Forwarding uses the existing native v1 transport; no native ABI change is required.

## Explicit opt-ins

- `dotnet run --project tests/controls -- --layout-only --preference-devices`: additionally reads the actual Windows device snapshot on a worker thread. No streams, volume changes, capture or desktop input. Default hidden-control tests use device fixtures, including a blocked scan, retries and closing during discovery.
- `dotnet run --project tests/engine -- --offline --session-volume`: starts a silent stream in the test process, changes only that process's Mixer session, verifies notifications for intermediate volume levels, and verifies the endpoint volume and mute state remain unchanged. No window, input, audible samples, or capture.
- `-RunInteractiveTests`: opens/activates windows and sends desktop input.
- `-RunCommunicationsTests`: can trigger Windows ducking through a communications stream.
- `tests/live/`: physical capture verification with deliberate endpoint selection/setup.

These are excluded from public CI. Device repair, live mode switching, voice calibration, actual global input delivery, and forwarding into third-party voice apps remain environmental checks.

## Screenshots

`tools/screenshots` renders actual controls with generated audio and a private temporary library. A separate hidden native window uses the app window's title, icon and resize style to paint its caption buttons and frame through Windows nonclient painting, then combines that with the WPF content. This keeps frame capture from changing the controls' layout. It does not show windows, take focus, send input, or play audio. Screenshots are retained in `docs/screenshots/` and embedded in the README.
