<!-- SiaGlobe · AI Document · MANIFEST-DOC-AI · describes: SiaAI-Status v0.1.95 · date: 2026-12-28 · checked: yes -->

**Language:** [Русский](README.md) | English

# SiaAI-Status

🏠 **All SiaGlobe ecosystem programs:** [github.com/SiaGlobe-dev](https://github.com/SiaGlobe-dev)

**OpenCode and DeepSeek Harness status: working or not.** A lightweight desktop app with two roles: on the work PC it watches OpenCode and DeepSeek Harness and sends the status over the network; at home it receives the status, shows it in one word, plays a sound and slides out a toast.

![SiaAI-Status — source](showcase/screen-source.png)

## What it is

One program, two roles — **Source** and **Receiver**. The role is chosen with one large theme-aware **ComboBox** on the left below the status; it shows only the active mode and place name, for example “Source · Work”.

- **Source** watches both assistants at once:
  - **OpenCode** — through the official CLI/API of the running process (`/api/session/active` and active session metadata only for the model name). Chat text, messages and session titles are never read or stored. An active session means OpenCode is working; no active sessions means it has finished (not working). The same mechanics as in SiaActivityWidget.
  - **DeepSeek Harness** — only through its activity plugin (`@local/dsh-activity-api`, `GET /activity`), as before: Harness settings and mechanics were not changed. `busy=true` means a chat turn is running, `busy=false` means it is closed.
  - The shared status is **Working** while at least one assistant is working; when both have finished it is **Not working**. Both states and both channel models are sent over the network.
- **Status card:** the large state is centered; on the **left is OpenCode with the model name** (for example `OpenCode · deepseek-v4.1-flash`), green while OpenCode is working and red otherwise; on the **right is DeepSeek Harness with its model**, keeping the previous right-badge look. The window and tray icon is green for Working and red for Not working.
- **Receiver** takes the status from the work PC, shows **Working** or **Not working**, and plays a sound and shows a toast when the state changes. The card also shows the left and right channels with models from the source message.

## Test message

The source window has a **“Message text”** field. The **“Send message”** button sends this text together with the current status. The source journal shows the exact outgoing message. The receiver gets the text (`message`) and shows it as a separate card **“Message from source”**, as a toast and as a journal line — even when the source is currently “Not working”.

## Appearance — SiaGlobe.UI.Standard on SiaGlobe.UI.Kit

- **Main window** — `MainWindow : SiaShellWindow` with a declarative `ui.manifest.json` embedded in the exe. The header, logo, four themes **LUMA-1, VECTRA-9, KIBER-7, QUBIT-11**, update and settings buttons, window buttons, frame, scaling and canonical footer belong to the core. Language (**RU/EN/ZH**) and theme are chosen from **dropdown lists** in the header.
- **MVVM architecture** — `Models/` (OpenCode snapshot), `Services/` (network, API, OpenCode monitor, localization), `ViewModels/MainViewModel` + `RelayCommand` + address row, `View` (`MainWindow`) only displays properties and forwards commands.
- **Privacy eye** — the native `SiaPrivacyToggle` on the right of the header, left of the system buttons: canonical **ICON-004-1** (hidden) ↔ **ICON-004-2** (shown) pair with a changing tooltip. General settings contain the positive `showSensitive` option “Show sensitive data”; `false` by default hides addresses, names and ports.
- **System settings** — `SiaSettingsWindow` from the gear: General, Display, Tray, SiaUpdater recovery, About. Font size, 80–140 % zoom, tray, startup window and privacy are stored by the core in canonical `ui.json` (`sia.ui.state/1`).
- Domain connection settings remain in `config.json` next to the exe (not included in the repository: it contains machine-specific addresses and names).

## Network and API

Default port — **48850**. Local HTTP API:

- `GET /api/state`, `GET /api/status` — state and details; `program` / `program_label` — active program, `provider` / `model` — its model, `opencode_working` / `opencode_model` / `opencode_provider` and `deepseek_working` / `deepseek_model` / `deepseek_provider` — per-channel fields;
- `GET /api/agents` — raw DeepSeek Harness and OpenCode data (state, process, model);
- `POST /api/send` — send a test message (`{"message":"…"}`);
- `GET/POST /api/config` — settings;
- `POST /api/settings` — open the settings window;
- `POST /api/window` — show the window.

Local operations require a token from `%LOCALAPPDATA%\SiaGlobe\SiaAI-Status\api.token`; if a service launch cannot access that profile, `api.token` is created next to the exe. Web addresses and names are hidden with asterisks by default.

## Dependencies

- **OpenCode** — running `opencode-cli` (OpenCode Desktop/CLI) with its official active-session API; without it the left badge shows “OpenCode” and a red status while the program keeps working.
- **DeepSeek Harness** — enabled plugin **`@local/dsh-activity-api`** ([ElenaMe-siaglobe/dsh-activity-api](https://github.com/ElenaMe-siaglobe/dsh-activity-api)). It writes `%LOCALAPPDATA%\dsh-activity\endpoint.json` with the `/activity` address. A receiver on another PC does not need DSH, the plugin or OpenCode.

## Build and license

The program is released only through **SiaPublish**. The file `build.json` is the internal SiaGlobe build contract and **is not included in the repository** (excluded by `.gitignore`); the archive `SiaAI-Status-<version>-release_*.zip` contains `SiaAI-Status.exe`, `SiaUpdater.exe`, native libraries and `lang/`. Themes and styles are embedded in `SiaGlobe.UI.Kit`.

Running requires **.NET 10 Desktop Runtime (x64)** — the build is not self-contained. `config.json`, `ui.json` and `build.json` are not part of the repository or archive.

License — [MIT](LICENSE). Author — Elena Me, SiaGlobe.

Showcase: [showcase/](showcase/) — RU/EN/ZH passports, previews and screenshots.

![Settings window](showcase/screen-settings.png)
