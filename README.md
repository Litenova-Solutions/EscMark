<div align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/assets/escmark-lockup-dark.png">
    <source media="(prefers-color-scheme: light)" srcset="docs/assets/escmark-lockup-light.png">
    <img src="docs/assets/escmark-lockup-light.png" alt="EscMark" height="72">
  </picture>

  <p><strong>Fast, native Markdown viewer and editor built with C# Native AOT.</strong></p>

  <p>
    <a href="https://github.com/Litenova-Solutions/EscMark/releases/latest"><img src="https://img.shields.io/github/v/release/Litenova-Solutions/EscMark?label=Release" alt="Latest Release"></a>
    <a href="https://github.com/Litenova-Solutions/EscMark/actions/workflows/ci.yml"><img src="https://github.com/Litenova-Solutions/EscMark/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
    <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-blue.svg" alt="License: MIT"></a>
    <a href="#install-on-linux"><img src="https://img.shields.io/badge/Platform-Linux-lightgrey.svg" alt="Platform: Linux"></a>
    <a href="#tech-stack-and-architecture"><img src="https://img.shields.io/badge/C%23-Native%20AOT-512BD4.svg" alt="C# Native AOT"></a>
  </p>

  <p>
    <a href="#screenshots">Screenshots</a> &middot;
    <a href="#features">Features</a> &middot;
    <a href="#performance">Performance</a> &middot;
    <a href="#install-on-linux">Install</a> &middot;
    <a href="#keyboard-shortcuts">Shortcuts</a>
  </p>
</div>

<br>

EscMark ships as a ~6 MB standalone binary that opens in ~200 ms, pairing a live side-by-side editor and preview with syntax highlighting, local image viewing, formatted tables, and keyboard-first navigation.

![EscMark in Split Horizontal mode with Rider Dark Islands style, scaled headings, inline formatting, and live Markdown syntax highlighting](docs/screenshots/escmark-islands-dark.png)

## Screenshots

### Rider Light (Islands)

![EscMark in Rider Light Islands style](docs/screenshots/escmark-islands-light.png)

### Terminal Dark (Classic TUI)

![EscMark in Terminal Dark Classic TUI style with box-drawing borders](docs/screenshots/escmark-classic-dark.png)

### Code Blocks and Find Bar

![EscMark showing C# and TypeScript fenced code blocks with borders, language labels, Copy buttons, horizontal scrollbars, and dual-pane Find Bar highlights](docs/screenshots/escmark-code-and-find.png)

### Image Viewer

![EscMark Image Viewer displaying an architecture diagram with zoom, Fit and 1:1 controls, and panning](docs/screenshots/escmark-image-viewer.png)

## Features

- **Flexible Layouts:** Switch between Preview, Split Horizontal, Split Vertical, and Editor views from the bottom status bar, `View` menu, or keyboard shortcuts, with draggable pane dividers and double-click 50/50 reset.
- **Bidirectional Scroll and Selection Sync:** Scrolling in either pane keeps the opposite pane aligned (toggleable), and selecting text in Editor or Preview highlights the matching text live in the opposite pane.
- **Local Image Preview and Image Viewer:** Renders local PNG, JPEG, WebP, GIF, and BMP images asynchronously so text appears immediately without layout shift. Click any local image in Preview (or right-click linked images) to open the Image Viewer with cursor-anchored wheel zoom (`10%` to `1600%`), click-and-drag panning, Fit and `1:1` toggles, and Prev/Next navigation.
- **Automatic Cursor Scrolling:** Moving the caret with arrows, `Home`, `End`, `PageUp`, `PageDown`, `Ctrl+Home`, `Ctrl+End`, Vim motions, or search jumps keeps the cursor visible in the active pane, including inside wide tables and code blocks.
- **Syntax Highlighting:** Live highlighting in both Preview code blocks and the raw Markdown editor for C#, TypeScript, JavaScript, JSON, YAML, TOML, Diff, HTML/XML, Markdown, and other common languages.
- **Markdown Tables:** Preview sizes columns proportionally so narrow columns stay readable beside wide text. Editor displays wide tables inside non-wrapping, horizontally scrollable blocks (toggleable via `View`, `Scrollable Tables`), with hover `Format` buttons and `Ctrl+Alt+L` pipe-table alignment.
- **Fenced Code Blocks:** Bordered code blocks with subtle language labels, one-click Copy buttons with visual confirmation, and horizontal scrolling for wide lines.
- **Themes and UI Styles:** Built-in JetBrains Rider Dark, Rider Light, Terminal Dark, and Terminal Light palettes, plus KDE Konsole `.colorscheme` and Windows Terminal `.json` support. Switch between `Flat`, `Classic TUI`, and `Islands` styles from the `View` menu or the bottom-left Theme/Style button.
- **Workspace File Explorer and Search:** Sidebar with file count, open-file indicator, inline filter (`/`), fuzzy Quick File Finder (`Ctrl+P`), Link Picker (`o`), Find Bar (`Ctrl+F`) with Match Case (`Aa`), and workspace-scoped file creation, rename, move, and delete.
- **Safe Editing:** Full undo/redo history, Vim Normal and Insert modes, `Alt+Drag` box selection, automatic reload on external disk changes, persisted preferences in `~/.config/escmark/settings.json`, and an Unsaved Changes prompt when closing or switching files.

## Performance

Measured on Linux x64 (Ubuntu 26.04, AMD Ryzen Threadripper PRO 5955WX, `.NET 11` Native AOT Release, stripped standalone binary `6.2 MiB`).

### Application Footprint and Startup

Measured end-to-end from process launch through SDL2 and FreeType initialization, document parsing, layout, and first rendered frame (`escmark <file> --style islands --theme rider-dark --dump-frame`), median of 15 headless (`SDL_VIDEODRIVER=dummy`) and 10 native desktop (Wayland) runs:

| Workload | Headless Startup | Desktop Startup | Peak RSS (Headless / Desktop) |
| --- | ---: | ---: | ---: |
| `samples/kitchen-sink.md` (12 KB, 259 lines) | 180 ms | 207 ms | 69 MiB / 172 MiB |
| `README.md` (8.6 KB + 5 `1920x1024` PNGs, waiting for image uploads) | 233 ms | 283 ms | 102 MiB / 208 MiB |
| Large Markdown file (260 KB, 6,050 lines) | 241 ms | 268 ms | 105 MiB / 209 MiB |
| Very large Markdown file (1.0 MB, 23,934 lines) | 566 ms | 573 ms | 180 MiB / 283 MiB |

Startup measurements using `--dump-frame` include reading back the rendered frame and writing an uncompressed PPM image to disk. In interactive desktop mode, local images decode asynchronously on background threads so text renders first.

### Markdown Engine and Image Decoding

Measured in-process on the Native AOT Release engine (medians after warmup):

| Operation | Input | Median | p95 |
| --- | --- | ---: | ---: |
| Parse, layout, and syntax highlight | `README.md` (8.6 KB, 121 lines) | 0.28 ms | 0.58 ms |
| Parse, layout, and syntax highlight | `samples/kitchen-sink.md` (12 KB, 9 languages) | 0.35 ms | 0.79 ms |
| Parse, layout, and syntax highlight | 260 KB (6,050 lines) | 12.5 ms | 15.9 ms |
| Parse, layout, and syntax highlight | 1.0 MB (23,934 lines) | 99.3 ms | 134.3 ms |
| Resize re-layout (cached AST) | 12 KB / 260 KB / 1.0 MB | 0.04 ms / 1.21 ms / 22.2 ms | 0.05 ms / 13.8 ms / 43.4 ms |
| Format GFM pipe tables | 2 tables (12 KB) / 46 tables (260 KB) | 0.01 ms / 0.28 ms | 0.02 ms / 0.46 ms |
| Dual-pane Find (`Ctrl+F`) | 1.0 MB (23,934 lines, 91 matches per pane) | 6.85 ms | 7.92 ms |
| Image header probe (PNG / JPEG / WebP) | `1920x1024` | 7.1 us / 12.9 us / 6.6 us | 9.0 us / 15.3 us / 7.1 us |
| Full RGBA decode (`Sdcb.SimdCodecs`) | `1920x1024` JPEG (318 KB) / PNG (575 KB) / WebP (193 KB) | 6.74 ms / 9.36 ms / 19.1 ms | 8.35 ms / 9.86 ms / 19.4 ms |

## Tech Stack and Architecture

EscMark is written in C# on `.NET 11` with Native AOT (`PublishAot=true`). Markdown parsing uses `Markdig`, local image decoding uses pure-C# SIMD codecs (`Sdcb.SimdCodecs`), and the Linux desktop host renders directly with SDL2, FreeType, and Fontconfig without a browser engine or managed UI toolkit.

The solution separates pure Markdown processing, UI-agnostic workbench state, and the Linux desktop host across five projects with strict inward dependencies:

| Project | Responsibility | Public Entry Point |
|---|---|---|
| `EscMark.Markdown.Abstractions` | Pure Markdown contracts, `IMarkdownDocument` aggregate root, `DocumentLayout`, `DocumentHighlight`, blocks, styling, and table models (zero NuGet dependencies) | `IMarkdownDocumentFactory`, `IMarkdownDocument` |
| `EscMark.Markdown` | Lazy Markdig parsing, block layout strategies, `ILanguageTokenizer` syntax highlighters, and GFM table formatting | `MarkdownDocumentFactory` |
| `EscMark.Workbench.Abstractions` | Host-facing workbench contracts, scoped `WorkbenchCommand` unions, `InputEvent`/`HostEffect`, settings/theme ports, and 9 read-only `I*View` pane contracts | `IWorkbenchFactory`, `IWorkbench` |
| `EscMark.Workbench` | Domain aggregates (`Workspace`, `OpenDocument`, `EditorPane`, `PreviewPane`, `FindBar`, `DialogOverlay`, `WorkbenchChrome`, `WorkbenchAppearance`, `WorkspaceLayout`), command handlers, and keyboard/pointer routers | `WorkbenchFactory` |
| `EscMark.Linux` | Native AOT Linux desktop host using SDL2, FreeType, Fontconfig, pure-C# SIMD image codecs, GPU vertex batching, `ISurfaceStyle` strategies, and KDE Konsole theme discovery | `Program` |

## Install on Linux

### Ubuntu, Kubuntu, and Debian (APT)

Add the signed LiteNova Solutions package repository once so `escmark` installs and updates natively with `apt upgrade` and KDE Discover:

```bash
curl -fsSL https://packages.litenova.solutions/apt/setup.sh | sudo sh
sudo apt install escmark
```

Or add the Deb822 source manually:

```bash
curl -fsSL https://packages.litenova.solutions/gpg.asc \
  | sudo gpg --dearmor -o /usr/share/keyrings/litenova-archive-keyring.gpg

cat << 'EOF' | sudo tee /etc/apt/sources.list.d/litenova.sources
Types: deb
URIs: https://packages.litenova.solutions/apt
Suites: stable
Components: main
Architectures: amd64 arm64
Signed-By: /usr/share/keyrings/litenova-archive-keyring.gpg
EOF

sudo apt update && sudo apt install escmark
```

### Fedora and RHEL (DNF)

```bash
sudo curl -fsSL https://packages.litenova.solutions/rpm/litenova.repo \
  -o /etc/yum.repos.d/litenova.repo
sudo dnf install escmark
```

### Direct Release Packages

You can also download `.deb`, `.rpm`, or `.tar.gz` packages (`x64` and `arm64`) directly from [GitHub Releases](https://github.com/Litenova-Solutions/EscMark/releases):

- **Debian / Ubuntu (`.deb`):** `sudo apt install ./escmark_<version>_amd64.deb`
- **Fedora / RHEL (`.rpm`):** `sudo dnf install ./escmark-<version>-1.x86_64.rpm`
- **Tarball (`.tar.gz`):** Extract and run `./install.sh` to install into `~/.local/bin/escmark` with desktop entry and `text/markdown` registration.

### Build and Install from Source

Prerequisites:

- .NET 11 SDK (`dotnet --version`)
- Native C development libraries for SDL2, FreeType, Fontconfig, and Native AOT linking (`clang` or `gcc`, `zlib1g-dev`, `libsdl2-dev`, `libfreetype-dev`, `libfontconfig-dev`)

```bash
dotnet build -c Release
./scripts/install-local.sh
```

## CLI Usage

```text
Usage: escmark [path] [options]

Options:
  --style <flat|classic|islands>  UI style (default: saved setting or flat)
  --view <mode>                   Startup layout: preview, split-h, split-v, or editor
  --max-file-size <bytes>         Maximum markdown file size in bytes (default: 5242880)
  --theme <name|path>             Built-in palette (rider, rider-light, terminal, terminal-light), Konsole .colorscheme, or WT .json
  --font <family>                 Monospace font family resolved via fontconfig
  --font-size <pt>                Base font size in points (8..36)
  -h, --help                      Show this help text
```

Examples:

```bash
escmark README.md
escmark docs/ --style islands --theme rider-dark --view split-h
escmark samples/kitchen-sink.md --style classic --theme terminal-dark
```

## Keyboard Shortcuts

| Shortcut | Action |
|---|---|
| `Ctrl+S` | Save active document |
| `Ctrl+F` | Open Find Bar (matches highlighted in Editor and Preview) |
| `Ctrl+P` / `f f` | Open fuzzy Quick File Finder |
| `Ctrl+B` / `Space e` | Toggle workspace File Explorer sidebar |
| `Ctrl+Alt+L` | Format and align all Markdown pipe tables in the active document |
| `Ctrl+Shift+T` | Toggle between Dark and Light themes |
| `Ctrl+Q` | Quit (prompts when unsaved edits exist) |
| `Space p` / `Space s` | Toggle Split Horizontal or switch between Split H and Split V |
| `i` / `Escape` | Enter Insert mode / return to Vim Normal mode |
| `o` | Open document Link Picker (when browsing Preview) |
| `[[` / `]]` | Jump to previous / next heading in Preview |
| `Alt+Drag` | Rectangular box selection in Editor |
| `Shift+Wheel` | Horizontal scroll over wide Preview code blocks or Editor table blocks |
| `Click image` | Open local image in Image Viewer (`Wheel` zoom, drag pan, `0` Fit, `1` 100%, `[`/`]` prev/next) |
| `?` | Open Keyboard Shortcuts help dialog |

## Development and Roadmap

See [CONTRIBUTING.md](CONTRIBUTING.md) and [AGENTS.md](AGENTS.md) for architecture rules, coding standards, and headless verification commands. Release history is tracked in [CHANGELOG.md](CHANGELOG.md), and planned features live in [docs/ROADMAP.md](docs/ROADMAP.md).

## License

[MIT](LICENSE). Third-party dependency licenses and notices are documented in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
