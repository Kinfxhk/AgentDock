# AgentDock

**A native macOS Liquid Glass left-side Dock built specifically for AI Agents, coding IDEs, CLI assistants, and local LLM workflows.**

**專為 AI Agent、AI 開發工具、命令列助理與本機模型工作流打造的原生 macOS 液態玻璃左側 Dock。**

---

## Screenshots / 實機畫面預覽

| Obsidian Gold · 工作匣與待處理 | Native Liquid Glass · 更多工具與主題切換 | Warm Paper · 暖紙白護眼主題 |
| :---: | :---: | :---: |
| ![Obsidian Gold Inbox](docs/screenshots/01-obsidian-inbox.png) | ![Native Liquid Glass More](docs/screenshots/02-native-glass-more.png) | ![Warm Paper Theme](docs/screenshots/03-warm-paper-inbox.png) |

### Native macOS Settings / 原生偏好設定（外觀微調 & 加減工具顯示）

| 外觀、圓角與玻璃細節微調 | 加減工具顯示、分組與別名管理 |
| :---: | :---: |
| ![Settings Appearance](docs/screenshots/04-settings-appearance.png) | ![Settings Tools Management](docs/screenshots/05-settings-tools.png) |

---

## Why AgentDock? / 點解需要 AgentDock？

When you work with multiple AI tools every day, the native macOS bottom Dock quickly overflows with 25–30 tiny icons. **AgentDock** moves your AI workspace onto a calm, permanent **left-edge Liquid Glass rail** on your primary display — built with pure native **Swift 6 + SwiftUI + AppKit (`NSGlassEffectView`)**, zero Electron overhead, and agent-aware workflows.

---

## Key Features / 核心功能

- **Native macOS Liquid Glass & Concentric Geometry**：Built directly on AppKit `NSGlassEffectView` (including macOS 27 `effectIsInteractive`) with continuous concentric squircle corners and 5 curated themes:
  - **Native Liquid Glass** (`原生液態玻璃` — adapts automatically to macOS Light/Dark)
  - **Obsidian Gold** (`曜石金`)
  - **Graphite Ice** (`冷鉛藍`)
  - **Midnight Volt** (`深夜青檸`)
  - **Warm Paper** (`暖紙白`)
- **Full Settings Control (`加減工具顯示 & 細節微調`)**：
  - Add any installed macOS App, custom CLI Agent command, or Web AI workspace in one click.
  - Toggle rail visibility per tool, switch groups, assign custom short aliases, reorder within groups, or delete items.
  - Fine-tune left-edge seam margin (`4–24pt`), concentric corner curvature (`-6 to +6pt`), glass scrim contrast (`0–160%`), expansion animation speed, wave magnification, launch bounce, target display, and Launch at Login (`SMAppService`).
- **Dual-Display Seam Safe**：Leaves a configurable `8pt` buffer along the left screen edge so multi-monitor cursor crossings never trigger accidental hover expansion.
- **Spring Drawer Expansion (`展開特效`)**：Click the top Inbox capsule, a foreground app, or the bottom Library capsule to glide open a matching Liquid Glass panel anchored beside that tile.
- **Attention Inbox (`待處理工作匣`)**：Highlights only confirmed human-input requests (`waitingForInput` / paired hook events) with an amber diamond — no noisy permanent spinning rings, with `1–9` keyboard quick-jump.
- **Resume Work (`接續工作`)**：Pin project folders and view live sessions per AI app.
- **Safe 3-Tier Drag-and-Drop**：Drop files or text onto any rail icon to open directly or review a local draft staging card before switching — never silently uploads files.
- **Give-Way (`⌃⇧⌘L`) & Fit Beside Rail (`⌃⇧⌘F`)**：Fade the rail into 5-second click-through mode whenever you need to reach a control underneath, or fit the frontmost window cleanly beside the rail with 1-click Undo.
- **Guided Native Dock Declutter Helper**：Read-only inspection of your bottom macOS Dock so you can safely declutter without destructive plist rewrites.
- **Local Unix Socket Hook Bus**：Non-blocking, same-UID verified (`getpeereid`, `0600`) Unix socket at `~/Library/Caches/AgentDock/events.sock` for real-time agent hooks.

---

## Default Global Shortcuts / 預設全域快捷鍵

All shortcuts can be individually enabled or disabled in Settings (`整合與快捷鍵`), avoiding collisions with Spotlight and Raycast:

| Shortcut | Action |
|---|---|
| `⌃⇧⌘J` | Open Attention Inbox / Jump directly when 1 safe HTTPS destination is waiting |
| `⌃⇧⌘K` | Open Quick Search Palette |
| `⌃⇧⌘L` | Temporary Give-Way (5s click-through fade) |
| `⌃⇧⌘F` | Fit frontmost window beside rail (optional Accessibility, with Undo) |

---

## Build & Run (Xcode / Swift)

Requirements: **macOS 26.0+** (optimized for **macOS 27 Liquid Glass**), **Xcode 26/27+**, [`xcodegen`](https://github.com/yonaskolb/XcodeGen).

```bash
# 1. Generate AppIcon & Xcode project
python3 scripts/generate_app_icon.py
xcodegen generate

# 2. Build Release .app
xcodebuild -project AgentDock.xcodeproj -scheme AgentDock -configuration Release -derivedDataPath build build

# 3. Launch (or copy to /Applications)
open build/Build/Products/Release/AgentDock.app
```

Optional CLI scripting flags for automation / Stream Deck / Raycast:
- `--open-inbox`, `--open-more`, `--open-palette`, `--open-settings`, `--open-settings-tools`

---

## Local Hook Integration Example

Push a real-time notification from any local agent hook (e.g. Hermes `on_human_input_request` / `on_human_input_resolved`, Claude/Codex hooks, or shell scripts). The server parses immediately on newline (`\n`) with a short non-blocking timeout:

```bash
python3 - <<'EOF'
import json, os, socket
sock_path = os.path.expanduser("~/Library/Caches/AgentDock/events.sock")
payload = {
    "id": "session-42",
    "source": "hook",
    "appName": "Hermes",
    "appBundleID": "com.nousresearch.hermes",
    "title": "Build verification needs approval",
    "subtitle": "Waiting for confirmation",
    "event": "waiting_input"
}
with socket.socket(socket.AF_UNIX, socket.SOCK_STREAM) as s:
    s.connect(sock_path)
    s.sendall((json.dumps(payload) + "\n").encode("utf-8"))
EOF
```

Resolve it when answered by sending `"event": "resolved"` with the same `"id"`.

---

## Security & Privacy / 安全與私隱設計

- **Local-first config (`0600`)**：All user preferences and slots stay strictly local in `~/Library/Application Support/AgentDock/config.json`.
- **Loopback-only health probes**：Local engine diagnostics restrict checks strictly to `127.0.0.1` / `localhost` / `::1` with HTTP redirects disabled and zero credentials sent.
- **No inbound TCP ports & no telemetry**：Only a private `0600` Unix domain socket verified via `getpeereid` (same-UID only).
- **Pre-publish audit**：Run `./scripts/privacy_audit.sh` to check for accidental absolute home paths, private IPs, or tokens.

## License

[MIT](LICENSE)
