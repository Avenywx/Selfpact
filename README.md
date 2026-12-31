# Selfpact

**English** | [简体中文](README.zh-CN.md)

A voluntary Windows desktop screen-time limiter that enforces your own rules with hard process limits, sliding-window quotas, and optional password or AI review friction.

## Why Selfpact

Most focus and screen-time tools rely on a password alone, which rarely provides enough friction to stop someone from bypassing their own rules. Selfpact addresses two common failure modes of self-control software:

1. **Password-only locks are easy to override.** Selfpact adds optional **AI review** (using any OpenAI-compatible base URL, model, and API key). Having to explain your reason to an independent reviewer raises the friction when impulses strike and makes breaking your own rules meaningfully harder.
2. **Daily caps are easy to front-load.** With a simple daily limit, it is tempting to spend the entire allowance early in the day and then grant yourself extra time when you actually want to unwind. Selfpact provides two stronger pacing rules:
   - **Sliding-window quota**: limits cumulative foreground usage within *any* continuous span of $W$ minutes.
   - **Fixed-slot quota**: splits each day into equal intervals and caps usage inside each slot.

Selfpact is designed to add friction to impulses, not to serve as a security boundary or parental control product.

## Quick Start

1. Download the installer **`Selfpact-Setup-1.0.0-x64.exe`** (recommended), or the portable self-contained single-file **`Selfpact.exe`** (x64) from [GitHub Releases](https://github.com/Avenywx/Selfpact/releases).
2. Run the installer or launch the portable executable. Selfpact requests administrator privileges (UAC prompt) so it can end elevated apps and games. Unsigned builds may trigger a Windows SmartScreen warning.
3. On first launch (when no password record exists for the current Windows user), Selfpact generates a 96-character password (`sp-...`) and displays it once. Save it and confirm.
4. Open **Rules** to add your first rule — pick from running processes (searchable by executable name or window title, including processes without visible windows) or browse for an `.exe`.
5. Open **Settings → Protection** to choose the protection level for each action.

Selfpact stays resident in the system tray. Closing the main window minimizes it to the tray; choose **Exit** from the tray menu to quit completely.

## Rule Types

| Type | Description | Parameters |
|---|---|---|
| Sliding-window quota | Cumulative usage across any continuous $W$-minute window cannot exceed $Q$ minutes | Window length ($W$), quota ($Q$) |
| Fixed-slot quota | Divides the day into equal slots; usage in each slot cannot exceed $Q$ minutes | Slot length, alignment start, quota ($Q$) |
| Block period | Blocks usage daily during $[\text{start}, \text{end})$, supporting overnight ranges | Start time, end time |
| Daily cap | Cumulative usage per calendar day cannot exceed $Q$ minutes (resets at 00:00) | Quota ($Q$) |

### Sliding-window quota definition

Cumulative foreground usage within any continuous $W$ minutes may not exceed $Q$ minutes:

$$\forall x \in \mathbb{R},\ f(x) \in \{0, 1\}, \quad \text{and} \quad \forall t \in \mathbb{R},\ \int_{t-W}^{t} f(x)\,dx \le Q$$

where $f(x) = 1$ when a covered application is in the foreground at time $x$ (and $f(x) = 0$ otherwise), $t$ is any point in time, and both $W$ and $Q$ are measured in minutes.

In the **Rules** view, sliding-window rules display a real-time window timeline bar (left edge = $W$ minutes ago, right edge = now; filled segments = foreground activity, unfilled track = background/inactive).

### General rule behavior

- Multiple rules can apply to the same app; all of them must allow usage.
- A single rule can cover multiple apps sharing one quota.
- Apps are matched by executable filename (`*.exe`), case-insensitively and regardless of path.
- Each rule can be paused and resumed individually. Usage while paused is neither tracked nor blocked for that rule.

## Tracking & Enforcement

- **Foreground tracking**: Only counts time when a covered app's window has foreground focus, polled once per second. Locked sessions are excluded; an unlocked screen-off state still counts. All rules evaluate against the same foreground usage history.
- **Reminders & OSD**: Configure multiple reminder lead times (minutes before quota exhaustion or a block period begins; defaults to 5 and 1 minute). Tray balloon notifications are always enabled; you can also enable a click-through, non-activating **OSD overlay** in **Settings → Reminders** with customizable font size, screen-relative or window-relative position, and live preview (best suited for windowed or borderless fullscreen apps).
- **Hard termination**: When time runs out or a block period starts, matching processes are terminated immediately without sending a close prompt.
- **Blocked state**: While blocked, matching processes are ended as soon as they are detected (foreground or background), including on relaunch.
- **Delay requests**: Request extra time from a rule row. Once approved, the covered app is exempt from **all** of its rules for the granted duration, and usage during the exemption is not counted.
- **Per-rule usage reset**: Click **Reset usage** on a quota rule row to restart counting for that rule from the current moment without affecting history, other rules, pauses, or delays.

## Protection Levels

Protected actions can be configured individually: requesting a delay, pausing rules (resuming never requires verification), adding/editing/deleting rules, resetting a rule's usage, exiting Selfpact, and changing protection settings. (If reset-usage protection is not set separately, it follows the edit-rule level.)

| Level | Behavior |
|---|---|
| Password | Requires the global `sp-` + 96-character password |
| AI review | Requires a written reason judged by your configured LLM |
| None | No verification required |

- **Password**: Randomly generated as `sp-` followed by 96 alphanumeric characters. Only a salted PBKDF2-SHA256 hash is stored locally. Existing passwords are never shown again; regenerating requires the current password, and forgetting it requires resetting all local data.
- **AI review**: Configure an OpenAI-compatible chat endpoint, model, and API key in **Settings → AI**. Selfpact sends the requested action, your reason, and the system prompt (built-in template plus your goal). Responses must be JSON: `{"approved": true|false, "minutes": integer, "message": "brief sentence"}`. Parse failures, network errors, invalid keys, and rate limits are all treated as denials with the reason displayed. Default approval cap is 30 minutes; default denial cooldown is 10 minutes.
- **Test connection**: Sends a brief fixed test request using the draft address, model, and key without saving settings or sending your goal/reason (providers may bill for the request). HTTPS is required (HTTP allowed for `localhost`). After saving, the API key field shows only a mask and the last 4 characters. Changing the base URL requires re-entering the key.
- Note that **Settings → AI** itself is intentionally unprotected; anyone with access to the machine can change the provider, key, model, or goal.

## Appearance & Startup

- **Themes & accents**: Switch between Light, Dark, and System themes with 8 Windows-style accent colors in **Settings → Other**.
- **Start with Windows**: Enabled by default via Task Scheduler (starts elevated in `--background` mode straight to the tray without a UAC prompt). Moving the executable updates the task path automatically on next launch.

## Local Data & Privacy

All data is stored locally under `%LOCALAPPDATA%\Selfpact\`:

| File | Contents |
|---|---|
| `config.json` | Settings, protection levels, AI configuration (API key encrypted with Windows DPAPI), salted password hash |
| `rules.json` | Rules |
| `usage.db` | Foreground usage history, pauses, and delay exemptions (SQLite) |
| `logs\app.log` | Diagnostic log |

- **Reset all data** (**Settings → Other**) deletes all rules, usage history, and settings without requiring a password.
- **Uninstall** (**Settings → Other**) removes the startup task, deletes all local data, exits Selfpact, and removes the application (running Inno Setup's silent uninstaller when installed via `setup.exe`, or deleting the portable `.exe` itself without touching sibling files). Uninstalling does not require a password.

See [PRIVACY.md](PRIVACY.md) for details.

## Known Limitations

- As a local desktop app, Selfpact cannot prevent Task Manager termination, uninstallation, or Safe Mode. Its purpose is adding friction to impulses, not security enforcement.
- **Settings → AI** is unprotected, so a user can edit the system prompt or point it at a mock endpoint.
- Changing the system clock can bypass time-based rules.
- Background playback or idle games do not consume foreground quota.
- UWP/Store app attribution uses child-window inspection and may not detect every app accurately.
- Notifications are delivered as tray balloon tips rather than Windows Action Center toasts.

## Build from Source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download) (and optionally [Inno Setup 6](https://jrsoftware.org/isinfo.php) to build `setup.exe`).

```powershell
dotnet build FiveHourLimit.sln
dotnet test tests/FiveHourLimit.Tests/FiveHourLimit.Tests.csproj
.\publish.ps1
```

`publish.ps1` produces the self-contained single-file `dist\Selfpact.exe`, copies license/readme/notice files into `dist\`, and builds `dist\Selfpact-Setup-1.0.0-x64.exe` when Inno Setup 6 is installed (pass `-SkipInstaller` to skip the installer).

Debug builds omit the administrator manifest so they can be launched from a standard terminal; Release builds require administrator privileges.

*Note on unsigned binaries:* Because releases are currently unsigned, Windows SmartScreen may show a warning and some antivirus engines may report heuristic false positives. Verify downloads against the SHA-256 checksums published with each release.

## License

Licensed under **GPL-3.0-only**. See [LICENSE](LICENSE), [COPYRIGHT](COPYRIGHT), and [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## Project Layout

```text
src/FiveHourLimit.Core/     Tracking, rule engine, SQLite/JSON storage, protection, enforcement
src/FiveHourLimit.App/      WPF UI, OSD overlay, tray icon, notifications
tests/FiveHourLimit.Tests/  Unit tests (xUnit)
installer/                  Inno Setup script (Selfpact.iss)
tools/make_icon.py          Procedural application icon generator
licenses/                   Third-party license texts
```

*(Internal C# namespaces and project folder names retain `FiveHourLimit.*` for continuity.)*
