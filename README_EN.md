<!-- SiaGlobe · AI Document · MANIFEST-DOC-AI · describes: SiaAI-Status v0.1.60 · date: 2026-12-18 · checked: yes -->

**Language:** [Русский](README.md) | English

# SiaAI-Status

🏠 **All SiaGlobe ecosystem programs:** [github.com/SiaGlobe-dev](https://github.com/SiaGlobe-dev)

**DeepSeek Harness status: working or not.** A lightweight desktop app with two roles: on the work PC it watches DeepSeek Harness and sends the status over the network; at home it receives the status, shows it in one word, plays a sound and slides out a toast.

![SiaAI-Status — source](showcase/screen-source.png)

## What it is

One program, two roles — **Source** and **Receiver**. The role is chosen with one large theme-aware **ComboBox** on the left below the status; it shows only the active mode and place name, for example “Source · Work”.

- **Source** takes the state only from the DeepSeek Harness activity plugin (`@local/dsh-activity-api`, `GET /activity`) — the same source that feeds the activity widget.
  - Together with the state the plugin reports the active `provider` and `model`; the source also sends a separate program identifier and name: `program=deepseek-harness`, `program_label=DeepSeek Harness`.
  - `busy=true` — a chat turn is running, status **"Working"**.
  - `busy=false` — the turn is definitely closed, status **"Not working"**.
  - The session file and its modification time are not used: while the model was thinking for a long time, the old method showed "answer ready" even though Harness was still working.
- **Receiver** takes the status from the work PC, shows **"Working"** or **"Not working"**, and plays a sound and shows a toast when the state changes. The large status is left-aligned in the card. To its right is a single-line badge with the program name and model, for example **DeepSeek Harness · deepseek-v4.1-flash**. A long model name is not split in the middle.
  - The program name comes from the activity source, not from `provider`. A gateway such as `opencode-go` is only a model provider inside DeepSeek Harness; it is never shown as the OpenCode program and never replaces the name of the working program.
  - Badge colour indicates only the channel type: emerald — local/free, orange — paid, neutral — no signal. The tooltip explains this on hover.

## Test message

The source window has a **"Message text"** field. The **"Send message"** button sends this text together with the current status. The source journal shows the exact outgoing message:

```
отправка тестового сообщения → …: message="…"; state=…; note=…; machine=…; program=DeepSeek Harness [deepseek-harness]; provider=…; model=…; test=true
```

The receiver gets the text (`message`) and shows it as a separate card **"Message from source"**, as a toast and as a journal line — even when the source is currently "Not working". The toast text wraps onto two lines.

## Appearance — SiaGlobe.UI.Standard on SiaGlobe.UI.Kit

- **Main window** — `MainWindow : SiaShellWindow` with a declarative `ui.manifest.json` embedded in the exe. The header, logo, RU/EN/ZH languages, four themes **LUMA-1, VECTRA-9, KIBER-7, QUBIT-11**, update and settings buttons, window buttons, frame, scaling and canonical footer belong to the core. The program has no local styles, themes or copies of shell windows.
- **Body** uses core controls: `SiaThemeCard`, `primary`/`ghost` buttons, `Slider.aged`, themed `CheckBox`. The source workspace keeps status, program/model badge, test-message card, role selector, receiver address table, interval, place name, message text, notification delay, send/ping/save actions, firewall and journal. The receiver role shows source address and trusted network.
- **Privacy** is the core `privacy` option in settings. The status-card toggle uses canonical **ICON-004-1** (addresses hidden) ↔ **ICON-004-2** (shown); addresses, names and ports are masked in fields and journal while hidden.
- **System settings** — `SiaSettingsWindow` from the gear: General, Display, Tray, About. Font size, 80–140 % zoom, tray, startup window and privacy are stored by the core in canonical `ui.json` (`sia.ui.state/1`); legacy values are migrated on the first launch.
- Domain connection settings remain in `config.json` next to the exe (not included in the repository: it contains machine-specific addresses and names).

## Network and API

Default port — **48850**. Local HTTP API:

- `GET /api/state`, `GET /api/status` — state and debugging details; `program` / `program_label` identify the working program, `provider` / `model` identify the provider and model, `channel_label` is the one-line «program · model» form for API clients;
- `POST /api/send` — send a test message (`{"message":"…"}`);
- `GET/POST /api/config` — settings;
- `POST /api/settings` — open the settings window;
- `POST /api/window` — show the window;
- `GET /api/agents` — raw activity plugin data.

Local operations require a token from `%LOCALAPPDATA%\SiaGlobe\SiaAI-Status\api.token`; if a service launch cannot access that profile, `api.token` is created next to the exe and the second copy looks for the same file. Web addresses and names are hidden with asterisks by default.

## DeepSeek dependency

The enabled DeepSeek Harness plugin **`@local/dsh-activity-api`** is required — installation and releases are described in a separate repository [ElenaMe-siaglobe/dsh-activity-api](https://github.com/ElenaMe-siaglobe/dsh-activity-api). It writes the hint file `%LOCALAPPDATA%\dsh-activity\endpoint.json` with the address of its `/activity`; the Harness web UI port changes on every launch, so there is no need to search for it manually. If the plugin is unavailable, the source shows "Not working" and writes the reason to the journal — without guessing from file timestamps. A receiver on another PC does not need DSH or the plugin.

## Build and license

The program is released only through **SiaPublish**. The file `build.json` is the internal SiaGlobe build contract and **is not included in the repository** (excluded by `.gitignore`); the archive `SiaAI-Status-<version>-release_*.zip` contains `SiaAI-Status.exe`, `SiaUpdater.exe`, native libraries and `lang/`. Themes and styles are embedded in `SiaGlobe.UI.Kit`; the `themes/` folder is no longer shipped.

Running requires **.NET 10 Desktop Runtime (x64)** — the build is not self-contained. The installed archive contains `lang/`; `config.json`, `ui.json` and `build.json` are not part of the repository or archive.

### Typography and scale

`SiaUiRuntime` owns font roles and Zoom; body controls registered through `Fonts` receive `SiaGlobe.UI.Kit` roles. When the base font or scale changes, the core reflows the entire form including the address table and journal. The status toast takes its theme and base font from the active core state. System preferences live in `ui.json`, domain preferences in `config.json`.

License — [MIT](LICENSE). Author — Elena Me, SiaGlobe.

Showcase: [showcase/](showcase/) — RU/EN/ZH passports, previews and screenshots.

![Settings window](showcase/screen-settings.png)
