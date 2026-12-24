# EscMark

EscMark is a fast, Native AOT desktop Markdown viewer and editor written in C# (.NET 11) with SDL2 and FreeType GPU atlas rendering, developed by LiteNova Solutions. It pairs live side-by-side editing with full-width Preview rendering, pure-C# SIMD local image viewing, semantic syntax highlighting, keyboard-first navigation, and full mouse support in a ~6 MB standalone binary.

![EscMark in Split Horizontal mode with Rider Dark Islands style, scaled headings, proportional-width Preview table, and scrollable Editor table block](docs/screenshots/escmark-islands-dark.png)

## Screenshots

### Rider Light (Islands)

![EscMark in Rider Light Islands style](docs/screenshots/escmark-islands-light.png)

### Terminal Dark (Classic TUI)

![EscMark in Terminal Dark Classic TUI style with box-drawing borders](docs/screenshots/escmark-classic-dark.png)

### Code Blocks and Find Bar

![EscMark showing C# and TypeScript fenced code blocks with borders, language labels, Copy buttons, horizontal scrollbars, and dual-pane Find Bar highlights](docs/screenshots/escmark-code-and-find.png)

### Image Viewer

![EscMark Image Viewer dialog showing zoom, Fit and 1:1 controls, panning, and multi-image navigation](docs/screenshots/escmark-image-viewer.png)

## Features

- **Flexible Layouts:** Switch between Preview, Split Horizontal, Split Vertical, and Editor views from the bottom status bar, `View` menu, or keyboard shortcuts, with draggable pane dividers and double-click 50/50 reset.
- **Bidirectional Scroll and Selection Sync:** Scrolling in either pane keeps the opposite pane aligned (toggleable), and selecting text in Editor or Preview highlights the matching source span live in the opposite pane.
- **Local Image Preview and Image Viewer:** Pure-C# SIMD decoding (`Sdcb.SimdCodecs`) for PNG, JPEG, WebP, GIF, and BMP runs asynchronously on background workers with pooled buffers and pre-sized loading placeholders that prevent layout shift. Click any local image in Preview (or right-click linked images) to open it in the Image Viewer dialog with cursor-anchored wheel zoom (`10%` to `1600%`), click-and-drag panning, Fit and `1:1` toggles, and Prev/Next document navigation.
- **Automatic Cursor Scrolling:** Moving the caret with arrows, `Home`, `End`, `PageUp`, `PageDown`, `Ctrl+Home`, `Ctrl+End`, Vim motions, or search jumps automatically scrolls the active pane (and any wide table or code block) to keep the caret visible.
- **Syntax Highlighting:** Live highlighting in both Preview code blocks and the raw Markdown editor for C#, TypeScript, JavaScript, JSON, YAML, TOML, Diff, HTML/XML, Markdown, and generic grammar-driven languages.
- **Markdown Tables:** Preview uses proportional column sizing so narrow columns stay readable beside wide prose columns. Editor displays wide tables inside non-wrapping, horizontally scrollable bordered blocks (toggleable via `View`, `Scrollable Tables`), with hover `Format` buttons and `Ctrl+Alt+L` GFM pipe-table alignment.
- **Fenced Code Blocks:** Bordered code blocks with subtle language labels, one-click Copy buttons with visual confirmation, and horizontal scrolling for wide lines.
- **Themes and UI Styles:** Built-in JetBrains Rider Dark, Rider Light, Terminal Dark, and Terminal Light palettes, plus KDE Konsole `.colorscheme` and Windows Terminal `.json` support. Switch between `Flat`, `Classic TUI`, and `Islands` styles from the `View` menu or the clickable Theme/Style button in the bottom-left bar.
- **Workspace File Explorer and Navigation:** Sidebar with workspace header, file count, open-file indicator, inline filter (`/`), fuzzy Quick File Finder (`Ctrl+P`), Link Picker (`o`), Find Bar (`Ctrl+F`) with Match Case (`Aa`), and canonical workspace-root path containment for file creation, rename, move, and delete.
- **Safe Editing:** Full undo/redo history, Vim Normal and Insert modes, `Alt+Drag` box selection, automatic reload on external disk changes, persisted preferences in `~/.config/escmark/settings.json`, and an Unsaved Changes guard when closing or switching files.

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

## Architecture

EscMark separates pure Markdown processing, UI-agnostic workbench state, and the thin Linux host across five projects with strict inward dependencies:

| Project | Responsibility | Public Entry Point |
|---|---|---|
| `EscMark.Markdown.Abstractions` | Pure Markdown contracts, `IMarkdownDocument` aggregate root, `DocumentLayout`, `DocumentHighlight`, blocks, styling, and table models (zero NuGet dependencies) | `IMarkdownDocumentFactory`, `IMarkdownDocument` |
| `EscMark.Markdown` | Lazy Markdig parsing, block layout strategies, `ILanguageTokenizer` syntax highlighters, and GFM table formatting | `MarkdownDocumentFactory` |
| `EscMark.Workbench.Abstractions` | Host-facing workbench contracts, scoped `WorkbenchCommand` unions, `InputEvent`/`HostEffect`, settings/theme ports, and 9 read-only `I*View` pane contracts | `IWorkbenchFactory`, `IWorkbench` |
| `EscMark.Workbench` | Domain aggregates (`Workspace`, `OpenDocument`, `EditorPane`, `PreviewPane`, `FindBar`, `DialogOverlay`, `WorkbenchChrome`, `WorkbenchAppearance`, `WorkspaceLayout`), command handlers, and keyboard/pointer routers | `WorkbenchFactory` |
| `EscMark.Linux` | Native AOT Linux desktop host using SDL2, FreeType, Fontconfig, pure-C# SIMD image codecs, GPU vertex batching, `ISurfaceStyle` strategies, and KDE Konsole theme discovery | `Program` |

## Install on Linux

### Prebuilt Release Packages

Download the latest Linux release (`.deb`, `.rpm`, or `.tar.gz` for `x64` and `arm64`) from [GitHub Releases](https://github.com/Litenova-Solutions/EscMark/releases):

- **Debian / Ubuntu (`.deb`):** `sudo apt install ./escmark_<version>_amd64.deb`
- **Fedora / RHEL (`.rpm`):** `sudo dnf install ./escmark-<version>-1.amd64.rpm`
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

[MIT](LICENSE). Third-party dependency licenses and notices are documented in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). Developed by LiteNova Solutions.
