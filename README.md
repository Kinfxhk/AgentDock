# AgentDock

**A native macOS & Windows 11 left-side glass Dock built specifically for AI Agents, coding IDEs, CLI assistants, and local LLM workflows.**

**專為 AI Agent、AI 開發工具、命令列助理與本機模型工作流打造的原生 macOS（Swift/AppKit Liquid Glass）＋ Windows 11（.NET 10 WPF）左側常駐 Dock。**

---

## Screenshots / 實機畫面預覽

### macOS 26 / 27 — Native Liquid Glass (`Sources/`)

| Obsidian Gold · 工作匣與待處理 | Native Liquid Glass · 更多工具與主題切換 | Warm Paper · 暖紙白護眼主題 |
| :---: | :---: | :---: |
| ![Obsidian Gold Inbox](docs/screenshots/01-obsidian-inbox.png) | ![Native Liquid Glass More](docs/screenshots/02-native-glass-more.png) | ![Warm Paper Theme](docs/screenshots/03-warm-paper-inbox.png) |

| 外觀、圓角與玻璃細節微調 | 加減工具顯示、分組與別名管理 |
| :---: | :---: |
| ![Settings Appearance](docs/screenshots/04-settings-appearance.png) | ![Settings Tools Management](docs/screenshots/05-settings-tools.png) |

### Windows 11 — Native WPF & Win32 Floating Glass (`windows/AgentDock.Windows/`)

| Windows 11 · Obsidian Gold 工作匣與左側欄 | Windows 11 · 原生偏好設定 |
| :---: | :---: |
| ![Windows Obsidian Inbox](docs/screenshots/win-01-obsidian-inbox.png) | ![Windows Settings](docs/screenshots/win-02-settings.png) |

---

## Why AgentDock? / 點解需要 AgentDock？

When you work with multiple AI tools every day, the native macOS Dock or Windows Taskbar quickly overflows with tiny icons. **AgentDock** moves your AI workspace onto a calm, permanent **left-edge glass rail** on your primary display — built natively per OS (zero Electron overhead), anchored to physical screen bounds so **auto-hiding the macOS Dock or Windows Taskbar never causes the rail to jump**, and packed with agent-aware workflows.

---

## Key Features / 核心功能

- **Native Glass & Concentric Geometry**：
  - **macOS**：Built directly on AppKit `NSGlassEffectView` (including macOS 27 `effectIsInteractive`) with continuous concentric squircle corners.
  - **Windows 11**：Built with `.NET 10 WPF` + Win32 (`WS_EX_NOACTIVATE`, `WS_EX_TOOLWINDOW`, `DwmSetWindowAttribute` rounded corners & Acrylic/Mica dark chrome) + System Tray `NotifyIcon`.
  - **5 Curated Themes on Both Platforms**：`Native Liquid Glass (原生液態玻璃)`、`Obsidian Gold (曜石金)`、`Graphite Ice (冷鉛藍)`、`Midnight Volt (深夜青檸)`、`Warm Paper (暖紙白)`.
- **Zero-Jitter Anchor (`防自動隱藏抖動`)**：Anchors to the physical screen bounds (`screen.frame` on macOS / `Screen.Bounds` on Windows) rather than dynamic Dock/Taskbar work areas, so auto-hiding your OS Dock or Taskbar never shifts AgentDock by a single pixel.
- **Full Settings Control (`加減工具顯示 & 細節微調`)**：
  - Add any installed App / `.exe` / `.lnk`, custom CLI Agent command, or Web AI workspace in one click.
  - Toggle rail visibility per tool, switch groups, assign custom short aliases, reorder within groups, or delete items.
  - Fine-tune left-edge seam margin (`4–24`), concentric corner curvature (`-6 to +6`), glass scrim contrast (`0–160%`), expansion animation speed, wave magnification, launch bounce, target monitor, and Start at Login.
- **Spring Drawer Expansion (`展開特效`)**：Click the top Inbox capsule, a foreground app, or the bottom Library capsule to glide open a matching floating panel anchored beside that tile.
- **Attention Inbox (`待處理工作匣`)**：Highlights only confirmed human-input requests (`waitingForInput` / paired hook events) with an amber diamond — no noisy permanent spinning rings, with `1–9` keyboard quick-jump.
- **Resume Work (`接續工作`) & Safe 3-Tier Drag-and-Drop**：Pin project folders per AI app; drop files or text onto any rail icon to open directly or review a local draft staging card before switching — never silently uploads files.
- **Give-Way (`暫時讓位 5s`) & Fit Beside Rail (`貼齊側欄`)**：Fade the rail into 5-second click-through mode whenever you need to reach a control underneath, or fit the frontmost window cleanly beside the rail with 1-click Undo.
- **Local Hook Event Bus**：
  - **macOS**：Private `0600` Unix domain socket (`~/Library/Caches/AgentDock/events.sock`) verified via `getpeereid`.
  - **Windows**：Current-user-SID ACL Named Pipe (`\\.\pipe\AgentDockEvents`).

---

## Default Global Shortcuts / 預設全域快捷鍵

All shortcuts can be individually enabled or disabled in Settings (`整合與快捷鍵`):

| macOS | Windows 11 | Action |
|---|---|---|
| `⌃⇧⌘J` | `Ctrl+Shift+Alt+J` | Open Attention Inbox / Jump directly when 1 safe HTTPS destination is waiting |
| `⌃⇧⌘K` | `Ctrl+Shift+Alt+K` | Open Quick Search Palette |
| `⌃⇧⌘L` | `Ctrl+Shift+Alt+L` | Temporary Give-Way (5s click-through fade) |
| `⌃⇧⌘F` | `Ctrl+Shift+Alt+F` | Fit frontmost window beside rail (with 1-click Undo) |

---

## Build & Run / 編譯與執行

### macOS (`Sources/` · Xcode / Swift 6)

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

### Windows 11 (`windows/AgentDock.Windows/` · .NET 10 WPF)

Requirements: **Windows 11** (64-bit), **.NET 10 SDK** (`net10.0-windows`).

```powershell
# Build single-file Release executable (windows\AgentDock.Windows\publish\AgentDock.exe)
.\windows\build.ps1

# Launch
.\windows\AgentDock.Windows\publish\AgentDock.exe
```

Optional CLI scripting flags supported on **both macOS and Windows**:
- `--open-inbox`, `--open-more`, `--open-palette`, `--open-settings`, `--open-settings-tools`

---

## Local Hook Integration Examples / 本機 Agent Hook 推送範例

### macOS (Unix Domain Socket — `~/Library/Caches/AgentDock/events.sock`)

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

### Windows 11 (Named Pipe — `\\.\pipe\AgentDockEvents`)

```powershell
$payload = @{
    id = "session-42"
    source = "hook"
    appName = "Hermes"
    title = "Build verification needs approval"
    subtitle = "Waiting for confirmation"
    event = "waiting_input"
} | ConvertTo-Json -Compress

$pipe = New-Object System.IO.Pipes.NamedPipeClientStream(".", "AgentDockEvents", [System.IO.Pipes.PipeDirection]::Out)
$pipe.Connect(1000)
$writer = New-Object System.IO.StreamWriter($pipe)
$writer.WriteLine($payload)
$writer.Flush()
$pipe.Dispose()
```

Resolve an item on either OS by sending `"event": "resolved"` with the same `"id"`.

---

## Security & Privacy / 安全與私隱設計

- **Local-first config**：All user preferences and slots stay strictly local (`~/Library/Application Support/AgentDock/config.json` on macOS, `%APPDATA%\AgentDock\config.json` on Windows).
- **Loopback-only health probes**：Local engine diagnostics restrict checks strictly to `127.0.0.1` / `localhost` / `::1` with HTTP redirects disabled and zero credentials sent.
- **No inbound TCP ports & no telemetry**：Only same-user local IPC (`0600` Unix socket on macOS / current-user SID Named Pipe on Windows).
- **Pre-publish audit**：Run `./scripts/privacy_audit.sh` to verify zero home paths, private IPs, or tokens exist in the repository.

## License

[MIT](LICENSE)
