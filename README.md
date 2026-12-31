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
    <a href="#install"><img src="https://img.shields.io/badge/Platform-Linux-lightgrey.svg" alt="Platform: Linux"></a>
    <a href="#tech-stack-and-architecture"><img src="https://img.shields.io/badge/C%23-Native%20AOT-512BD4.svg" alt="C# Native AOT"></a>
  </p>

  <p>
    <a href="#screenshots">Screenshots</a> &middot;
    <a href="#features">Features</a> &middot;
    <a href="#performance">Performance</a> &middot;
    <a href="#install">Install</a> &middot;
    <a href="#keyboard-shortcuts">Shortcuts</a>
  </p>
</div>

<br>

EscMark ships as a 7.6 MiB standalone binary that opens in ~20-26 ms on Wayland (and under 50 ms even on 1 MB Markdown files) using ~27 MiB RAM, pairing a live side-by-side editor and preview with syntax highlighting, native Mermaid diagrams and LaTeX math, GitHub alerts and HTML rendering, local and remote SVG/image viewing, formatted tables, multi-tab navigation, and HTML/PDF export.

![EscMark in Split Horizontal mode with Rider Dark Islands style, scaled headings, inline formatting, and live Markdown syntax highlighting](docs/screenshots/escmark-islands-dark.png)

## Screenshots

### Native Mermaid Diagrams, LaTeX Math, Alerts, and Document Outline

![EscMark showing Document Outline sidebar, GitHub Alerts, native Mermaid architecture flowchart, and LaTeX display and inline math](docs/screenshots/escmark-diagrams-and-alerts.png)

### Shadcn Light and YAML Frontmatter

![EscMark in Shadcn Light style with YAML frontmatter table and GitHub alert](docs/screenshots/escmark-shadcn-light.png)

### Rider Light (Islands)

![EscMark in Rider Light Islands style](docs/screenshots/escmark-islands-light.png)

### Terminal Dark (Classic TUI)

![EscMark in Terminal Dark Classic TUI style with box-drawing borders](docs/screenshots/escmark-classic-dark.png)

### Code Blocks and Find Bar

![EscMark showing C# and TypeScript fenced code blocks with borders, language labels, Copy buttons, horizontal scrollbars, and dual-pane Find Bar highlights](docs/screenshots/escmark-code-and-find.png)

### Image Viewer

![EscMark Image Viewer displaying an architecture diagram with zoom, Fit and 1:1 controls, and panning](docs/screenshots/escmark-image-viewer.png)

### Start Page

![EscMark zero-argument Start Page with Open File, Open Folder, New Document, and drag-and-drop hints](docs/screenshots/escmark-start-page.png)

## Features

- **Flexible Layouts:** Switch between Preview, Split Horizontal, Split Vertical, and Editor views from the bottom status bar, `View` menu, or keyboard shortcuts, with draggable pane dividers and double-click 50/50 reset.
- **Direct Wayland SHM + SIMD Compositor (with X11 SDL2 Fallback):** Renders directly through `EscMark.Wayland` (`libwayland-client`, `xdg-shell`, `wl_shm`, `wl_surface.frame` VSync pacing, and a hardware SIMD 2D compositor) for ~20 ms cold startup and ~27 MiB RAM on Wayland without flicker, falling back automatically to SDL2 on X11.
- **Native Ahead-of-Time HTML, Mermaid, and Math Preview:** Renders GitHub-style Markdown and HTML natively with zero browser engine and zero reflection via `EscMark.Html` and `EscMark.Diagrams`, including Mermaid diagrams (`flowchart`, `sequenceDiagram`, `stateDiagram-v2`, `classDiagram`, `erDiagram`, `pie`), LaTeX display (`$$...$$`) and inline (`$...$`) math, GitHub Alerts (`[!NOTE]` through `[!CAUTION]`), YAML frontmatter tables, GFM footnotes, clickable task checkboxes, interactive `<details>`/`<summary>` sections with nested Markdown, `<picture>` dark/light switching, `#gh-dark-mode-only`/`#gh-light-mode-only`, inline images inside headings/paragraphs/tables, 50%/50% HTML screenshot grids, `data:image/` URIs, and `<pre><code>`, `<dl>`, `<figure>`, and `<table>` blocks.
- **Bidirectional Scroll and Selection Sync:** Scrolling in either pane keeps the opposite pane aligned with proportional viewport anchoring (toggleable), and clicking, moving the caret, or selecting text in Editor or Preview highlights and reveals the matching text live in the opposite pane.
- **Clean Content-Only Selection and Copy:** Dragging inside wrapped table cells stays scoped to the active cell; dragging across multiple cells or rows highlights only cell text and copies clean tab-separated values without box-drawing borders. Preview decorative chrome (code block frames, blockquote bars, horizontal rules, list bullets, task checkboxes, and alignment padding) is never highlighted or copied.
- **Local, Remote, and SVG Image Preview with Image Viewer:** Renders local PNG, JPEG, WebP, GIF, BMP, and SVG images plus asynchronous remote HTTP/HTTPS images (via runtime-bound `libcurl.so.4` with a 128 MiB disk LRU cache under `$XDG_CACHE_HOME/escmark/images`, toggleable via `View` -> `Remote Images` or `--remote-images` / `--no-remote-images`) and optional native SVG rasterization (via runtime-bound `librsvg-2.so.2` and `libcairo.so.2` with 2x supersampling for small badges and icons). Left-clicking any block image card opens the Image Viewer with parallel SIMD/fixed-point cursor-anchored wheel zoom (`10%` to `1600%`), smooth click-and-drag panning, Fit and `1:1` toggles, Prev/Next navigation, and an `Open Link` header button on linked images (alongside a top-right `Open Link` pill on linked cards).
- **Document Navigation History and Multi-Window Links:** Navigate back and forward across local Markdown links and anchor jumps with `Alt+Left` / `Alt+Right`, mouse Back/Forward side buttons, or `Go` -> `Back` / `Forward` while restoring scroll and caret positions (and guarding unsaved edits). `Ctrl+Click` or middle-click any local Markdown link or linked image to open it in a new EscMark window without replacing the current document.
- **Automatic Cursor Scrolling:** Moving the caret with arrows, `Home`, `End`, `PageUp`, `PageDown`, `Ctrl+Home`, `Ctrl+End`, Vim motions, or search jumps keeps the cursor visible in the active pane, including inside wide tables and code blocks.
- **Syntax Highlighting:** Live zero-allocation highlighting in both Preview code blocks and the raw Markdown editor for 16 built-in languages: C#, TypeScript, JavaScript, Rust, Go, Python, SQL, Bash, CSS, Diff, JSON, YAML, TOML, HTML, XML, and Markdown.
- **Scrollable Editor Blocks and Smart Table Formatting:** Preview sizes table columns proportionally so narrow columns stay readable beside wide prose. Editor renders both Markdown pipe tables and fenced code blocks as non-wrapping, horizontally scrollable framed boxes (toggleable via `View`, `Scrollable Blocks`) with O(1) incremental editing. The hover `Format` pill appears only on unaligned pipe tables and formats in place without losing scroll position (`Ctrl+Alt+L` aligns all tables).
- **Fenced Code Blocks:** Bordered code blocks in Preview with subtle language labels, one-click Copy buttons with visual confirmation, and horizontal scrolling for wide lines.
- **Themes and UI Styles:** Built-in JetBrains Rider Dark, Rider Light, Terminal Dark, Terminal Light, Shadcn Dark, and Shadcn Light palettes, KDE Konsole `.colorscheme` and Windows Terminal `.json` import, optional XDG Desktop Portal system dark/light auto-follow, and `Flat`, `Classic TUI`, `Islands`, and `Shadcn` UI styles.
- **Start Page, Multi-Tab Workspace, Outline, Search, and Export:** Zero-argument interactive Start Page with Recent Files/Folders and native Linux Open/Save dialogs (`kdialog`/`zenity`), multi-tab bar (`Ctrl+T`, `Ctrl+W`, `Alt+1..9`), Document Outline sidebar tab (`Ctrl+Shift+M`), Find and Replace (`Ctrl+H`) with Regex (`.*`), Workspace-Wide Search (`Ctrl+Shift+F`), drag-and-drop, clipboard PNG paste, smart list/table editing, standalone HTML5 export (`--export-html`), and Cairo vector PDF export (`--export-pdf`).
- **Safe Editing:** Full undo/redo history, Vim Normal and Insert modes, `Alt+Drag` box selection, automatic reload on external disk changes, persisted preferences in `~/.config/escmark/settings.json`, and an Unsaved Changes prompt when closing or switching files.

To try every feature and edge case interactively in one file (all 16 syntax highlighters, aligned vs. unaligned vs. wide tables, scrollable code fences, native HTML and dark/light `<picture>` switching, local, remote, and SVG images, badge strips, navigation history, non-selectable chrome, selection sync, and scroll anchoring), open `samples/kitchen-sink.md` in EscMark.

## Performance

Measured on Linux x64 (Ubuntu 26.04, AMD Ryzen Threadripper PRO 5955WX, `.NET 11` Native AOT Release, stripped standalone binary `5.9 MiB`).

### Application Footprint and Startup

Measured end-to-end from process launch through window creation, compositor configure, FreeType font loading, document parsing, layout, and first presented frame (`escmark <file> --no-settings --size 1440x900 --style islands --theme rider-dark --benchmark-first-frame`), median of 5 runs on a live Wayland desktop comparing the default direct Wayland SHM + SIMD backend (`EscMark.Wayland`) against the SDL2 fallback (`--backend sdl2`):

| Workload | Wayland Direct (`--backend wayland`) | SDL2 Fallback (`--backend sdl2`) | Peak RSS (Wayland Direct / SDL2) |
| --- | ---: | ---: | ---: |
| `samples/kitchen-sink.md` (12 KB, 259 lines) | 20.8 ms (min 19.1 ms) | 108.5 ms (min 85.2 ms) | 27.1 MiB / 91.5 MiB |
| `README.md` (13 KB + 5 `1840x1020` PNGs) | 26.3 ms (min 22.2 ms) | 83.7 ms (min 76.9 ms) | 26.7 MiB / 92.5 MiB |
| Large Markdown file (260 KB, 6,048 lines) | 28.6 ms (min 25.9 ms) | 91.4 ms (min 86.6 ms) | 36.7 MiB / 101.4 MiB |
| Very large Markdown file (1.0 MB, 24,195 lines) | 48.2 ms (min 43.8 ms) | 98.6 ms (min 96.5 ms) | 62.0 MiB / 127.4 MiB |

On Wayland desktops, EscMark bypasses SDL2 and Mesa OpenGL by talking directly to `libwayland-client`, `xdg-shell`, `wp_fractional_scale_v1`, `wp_viewporter`, `libxkbcommon`, and multi-buffered `wl_shm` with `wl_surface.frame` VSync pacing via `EscMark.Wayland`, cutting interactive startup latency by 2x-5x and peak RSS by 51%-71%. On X11 sessions (or with `--backend sdl2`), EscMark falls back automatically to SDL2. On warm starts, font paths are cached in `~/.cache/escmark/fonts.v1`, and document parsing, syntax highlighting, leading hero-image decoding, and glyph atlas rasterization overlap concurrently with compositor startup.

### Markdown Engine and Image Decoding

Measured in-process on the Native AOT Release engine (medians after warmup):

| Operation | Input | Median | p95 |
| --- | --- | ---: | ---: |
| Parse, layout, and syntax highlight | `README.md` (13 KB, 219 lines) | 0.28 ms | 0.33 ms |
| Parse, layout, and syntax highlight | `samples/kitchen-sink.md` (12 KB, 9 languages) | 0.23 ms | 0.57 ms |
| Parse, layout, and syntax highlight | 260 KB (6,048 lines) | 2.29 ms | 8.86 ms |
| Parse, layout, and syntax highlight | 1.0 MB (24,195 lines) | 14.1 ms | 22.6 ms |
| Resize re-layout (cached AST) | 12 KB / 260 KB / 1.0 MB | 0.03 ms / 0.35 ms / 1.69 ms | 0.04 ms / 3.29 ms / 4.13 ms |
| Format GFM pipe tables | 2 tables (12 KB) / 46 tables (260 KB) | 0.01 ms / 0.28 ms | 0.02 ms / 0.33 ms |
| Dual-pane Find (`Ctrl+F`) | 1.0 MB (24,195 lines) | 0.34 ms | 0.41 ms |
| Editor keystroke + wrap (incremental) | 1.0 MB (24,195 lines) | 0.008 ms | 0.010 ms |
| Image header probe (PNG / JPEG / WebP) | `1840x1020` | 11.7 us / 24.4 us / 11.2 us | 17.2 us / 42.2 us / 14.8 us |
| Full RGBA decode (`Sdcb.SimdCodecs` / optional `libwebp.so.7`) | `1840x1020` JPEG (381 KB) / PNG (267 KB) / WebP (174 KB) | 7.15 ms / 7.22 ms / 12.4 ms | 11.3 ms / 9.00 ms / 17.0 ms |

## Install

### Ubuntu, Kubuntu, and Debian (APT)

Add the signed repository once and install natively. Future releases update automatically through `sudo apt upgrade` and desktop updaters like KDE Discover:

```bash
curl -fsSL https://packages.litenova.solutions/apt/setup.sh | sudo sh
sudo apt install escmark
```

<details>
<summary>Manual APT setup (Deb822)</summary>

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

</details>

### Fedora and RHEL (DNF)

```bash
sudo curl -fsSL https://packages.litenova.solutions/rpm/litenova.repo \
  -o /etc/yum.repos.d/litenova.repo
sudo dnf install escmark
```

### Direct Packages and Tarball

Download `.deb`, `.rpm`, or `.tar.gz` archives (`x64` and `arm64`) directly from [GitHub Releases](https://github.com/Litenova-Solutions/EscMark/releases):

- **Debian / Ubuntu (`.deb`):** `sudo apt install ./escmark_<version>_amd64.deb`
- **Fedora / RHEL (`.rpm`):** `sudo dnf install ./escmark-<version>-1.x86_64.rpm`
- **Tarball (`.tar.gz`):** Extract and run `./install.sh` to install into `~/.local/bin/escmark` with desktop entry, icons, and `text/markdown` registration.

### Build from Source

Prerequisites: `.NET 11` SDK (`dotnet --version`) and native development libraries (`clang` or `gcc`, `zlib1g-dev`, `libsdl2-dev`, `libfreetype-dev`, `libfontconfig-dev`).

```bash
dotnet build -c Release
./scripts/install-local.sh
```

## Tech Stack and Architecture

EscMark is written in C# on `.NET 11` with Native AOT (`PublishAot=true`). Markdown and embedded HTML parsing use custom zero-allocation, SIMD-accelerated parsers with zero NuGet dependencies, image decoding uses pure-C# SIMD codecs (`Sdcb.SimdCodecs`) alongside optional runtime-bound `libwebp.so.7`, `libcurl.so.4`, and `librsvg-2.so.2` / `libcairo.so.2` paths (zero extra ELF library dependencies), and the Linux desktop host renders directly via `EscMark.Wayland` (`libwayland-client`, `xdg-shell`, `wl_shm`, `libxkbcommon`, and a hardware SIMD 2D compositor) with automatic SDL2 fallback on X11, plus FreeType and Fontconfig without a browser engine or managed UI toolkit.

The solution separates HTML subset parsing, native diagram/math SVG generation, pure Markdown processing, UI-agnostic workbench state, Wayland windowing/rendering, and the Linux desktop host across eleven projects with strict inward dependencies:

| Project | Responsibility | Public Entry Point |
|---|---|---|
| `EscMark.Html.Abstractions` | Zero-dependency HTML5 subset fragment node models (`HtmlFragment`, `HtmlNode`, `HtmlTagKind`), block/inline scanning contracts, and entity decoding contracts | `IHtmlParser`, `IHtmlEntityDecoder` |
| `EscMark.Html` | Ahead-of-time span-based HTML tag lexer, attribute reader, entity decoder, CommonMark HTML block/inline scanners, and fragment tree builder (zero NuGet dependencies) | `HtmlParserFactory` |
| `EscMark.Diagrams.Abstractions` | Zero-dependency diagram and LaTeX display math SVG rendering contracts (`IDiagramRenderer`, `DiagramKind`, `DiagramThemeColors`, `DiagramRenderResult`) | `IDiagramRenderer` |
| `EscMark.Diagrams` | Pure C# Native AOT Mermaid (`flowchart`, `sequence`, `state`, `class`, `er`, `pie`) and LaTeX display math (`$$...$$`) layout and SVG renderers (zero NuGet dependencies) | `DiagramRendererFactory` |
| `EscMark.Markdown.Abstractions` | Pure Markdown contracts, `IMarkdownDocument` aggregate root, `DocumentLayout`, `DocumentHighlight`, blocks, styling, HTML export options, and table models (zero NuGet dependencies) | `IMarkdownDocumentFactory`, `IMarkdownDocument` |
| `EscMark.Markdown` | Custom SIMD CommonMark/GFM parser, HTML-to-Markdown projectors, slab-allocated parallel layout strategies, `ILanguageTokenizer` syntax highlighters, O(1) incremental line highlighting, and GFM table formatting (zero NuGet dependencies) | `MarkdownDocumentFactory` |
| `EscMark.Workbench.Abstractions` | Host-facing workbench contracts, scoped `WorkbenchCommand` unions, `InputEvent`/`HostEffect`, settings/theme ports, and 9 read-only `I*View` pane contracts | `IWorkbenchFactory`, `IWorkbench` |
| `EscMark.Workbench` | Domain aggregates (`Workspace`, `OpenDocument`, `EditorPane`, `PreviewPane`, `FindBar`, `DialogOverlay`, `WorkbenchChrome`, `WorkbenchAppearance`, `WorkspaceLayout`), command handlers, and keyboard/pointer routers | `WorkbenchFactory` |
| `EscMark.Wayland.Abstractions` | EscMark-independent Wayland/2D surface contracts (`IWindowSurfaceFactory`, `IWindowSurface`, `ISurfaceCanvas`, `IWindowHitTestClassifier`, `WindowEvent`, `WindowOptions`) with zero NuGet dependencies | `IWindowSurfaceFactory`, `IWindowSurface`, `ISurfaceCanvas` |
| `EscMark.Wayland` | Native AOT direct `libwayland-client` + `xdg-shell` + `wl_shm` + `libxkbcommon` host and SIMD BGRA8888 2D software compositor (zero NuGet dependencies, zero EscMark references) | `WaylandSurfaceFactory` |
| `EscMark.Linux` | Native AOT Linux desktop host composing `EscMark.Html`, `EscMark.Markdown`, `EscMark.Workbench`, `EscMark.Wayland` (Wayland SHM and headless offscreen), and SDL2 (X11 fallback) behind `IRenderTarget`, with FreeType, Fontconfig, pure-C# SIMD image codecs, `ISurfaceStyle` strategies, and KDE Konsole theme discovery | `Program` |

## CLI Usage

```text
Usage: escmark [path] [options]

Options:
  --style <flat|classic|islands|shadcn>  UI style (default: saved setting or flat)
  --view <mode>                          Startup layout: preview, split-h, split-v, or editor
  --max-file-size <bytes>                Maximum markdown file size in bytes (default: 5242880)
  --theme <name|path>                    Built-in palette (rider, rider-light, terminal, terminal-light, shadcn, shadcn-light), Konsole .colorscheme, or WT .json
  --font <family>                        Monospace font family resolved via fontconfig
  --font-size <pt>                       Base font size in points (8..36)
  --backend <mode>                       Display backend: auto, wayland, sdl2, or offscreen
  --remote-images                        Enable remote HTTP/HTTPS image loading
  --no-remote-images                     Disable remote HTTP/HTTPS image loading
  --export-html <path>                   Export the target document to standalone HTML5 and exit
  --export-pdf <path>                    Export the target document to vector PDF and exit
  -v, --version                          Show application version
  -h, --help                             Show this help text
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
| `Ctrl+O` / `Ctrl+Shift+O` | Open Markdown file or workspace folder via native file dialog |
| `Ctrl+N` / `Ctrl+T` | Create a new untitled document tab |
| `Ctrl+W` / `Ctrl+Tab` / `Alt+1..9` | Close active tab, cycle open tabs, or jump directly to tab 1-9 |
| `Ctrl+S` | Save active document |
| `Ctrl+F` / `Ctrl+H` | Open Find Bar or Find and Replace (with Match Case `Aa` and Regex `.*`) |
| `Ctrl+Shift+F` | Open Workspace-Wide Search across all Markdown files |
| `Ctrl+P` / `f f` | Open fuzzy Quick File Finder |
| `Ctrl+B` / `Space e` | Toggle workspace File Explorer sidebar |
| `Ctrl+Shift+M` | Toggle Document Outline / Table of Contents sidebar tab |
| `Ctrl+Alt+L` | Format and align all Markdown pipe tables in the active document |
| `Ctrl+Shift+T` | Toggle between Dark and Light themes |
| `Ctrl+Q` | Quit (prompts when unsaved edits exist) |
| `Space p` / `Space s` | Toggle Split Horizontal or switch between Split H and Split V |
| `i` / `Escape` | Enter Insert mode / return to Vim Normal mode |
| `Ctrl+B` / `Ctrl+I` / `Ctrl+E` / `Ctrl+K` | Toggle bold, italic, inline code, or Markdown link while in Insert mode |
| `o` | Open document Link Picker (when browsing Preview) |
| `Alt+Left` / `Alt+Right` | Navigate back / forward in document history (also mouse Back/Forward buttons) |
| `Ctrl+Click` / `Middle-click` | Open local Markdown link or linked image in a new EscMark window |
| `[[` / `]]` | Jump to previous / next heading in Preview |
| `Alt+Drag` | Rectangular box selection in Editor |
| `Shift+Wheel` | Horizontal scroll over wide Preview code blocks or Editor table and code blocks |
| `Click image` | Open image in Image Viewer (`Wheel` zoom, drag pan, `0` Fit, `1` 100%, `[`/`]` prev/next, `Open Link` on linked images) |
| `?` | Open Keyboard Shortcuts help dialog |

## Development and Roadmap

See [CONTRIBUTING.md](CONTRIBUTING.md) and [AGENTS.md](AGENTS.md) for architecture rules, coding standards, and headless verification commands. Release history is tracked in [CHANGELOG.md](CHANGELOG.md), and planned features live in [docs/ROADMAP.md](docs/ROADMAP.md).

## License

[MIT](LICENSE). Third-party dependency licenses and notices are documented in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
