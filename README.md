# EscMark

EscMark is a fast, Native AOT desktop Markdown viewer and editor written in C# (.NET 11) with SDL2 and FreeType GPU atlas rendering, developed by LiteNova Solutions. It pairs live side-by-side editing with full-width Preview rendering, pure-C# SIMD local image viewing, semantic syntax highlighting, keyboard-first navigation, and full mouse support in a ~6 MB standalone binary.

![EscMark in Split Horizontal mode with Rider Dark Islands style, scaled headings, water-filling Preview table, and scrollable Editor table block](docs/screenshots/escmark-islands-dark.png)

## Visual Gallery

### Rider Light (Islands)

![EscMark in Rider Light Islands style](docs/screenshots/escmark-islands-light.png)

### Terminal Dark (Classic TUI)

![EscMark in Terminal Dark Classic TUI style with thick box-drawing borders](docs/screenshots/escmark-classic-dark.png)

### Code Blocks and Floating Find Bar

![EscMark showing C# and TypeScript fenced code blocks with crisp embedded borders, subtle language markers, Copy buttons, horizontal scrollbars, and dual-pane Find Bar highlights](docs/screenshots/escmark-code-and-find.png)

### Interactive Image Viewer Lightbox

![EscMark interactive Image Viewer modal showing zoom, Fit and 1:1 controls, panning, and multi-image navigation](docs/screenshots/escmark-image-viewer.png)

## Features

- **Flexible Layouts:** Switch between Preview, Split Horizontal, Split Vertical, and Editor views from the segmented bottom bar, `View` menu, or keyboard chords, with draggable pane dividers and double-click 50/50 reset.
- **Bidirectional Scroll and Selection Sync:** Scrolling in either pane keeps the opposite pane aligned (toggleable), and selecting text in Editor or Preview highlights the matching source span live in the opposite pane.
- **Local Image Preview and Interactive Lightbox:** Pure-C# SIMD decoding (`Sdcb.SimdCodecs`) for PNG, JPEG, WebP, GIF, and BMP runs asynchronously on background workers with pooled buffers and zero-reflow loading placeholders. Click any local image in Preview (or right-click linked images) to inspect it in the Image Viewer overlay with cursor-anchored wheel zoom (`10%` to `1600%`), click-and-drag panning, Fit and `1:1` toggles, and Prev/Next document navigation.
- **Universal Cursor Following:** Moving the caret with arrows, `Home`, `End`, `PageUp`, `PageDown`, `Ctrl+Home`, `Ctrl+End`, Vim motions, or search jumps automatically scrolls the active pane (and any wide table or code block) to keep the caret visible.
- **Syntax Highlighting:** Live highlighting in both Preview code blocks and the raw Markdown editor for C#, TypeScript, JavaScript, JSON, YAML, TOML, Diff, HTML/XML, Markdown, and generic grammar-driven languages.
- **First-Class Markdown Tables:** Preview uses water-filling column sizing so narrow columns stay readable beside wide prose columns. Editor displays wide tables inside non-wrapping, horizontally scrollable framed blocks (toggleable via `View`, `Scrollable Tables`), with hover `Format` buttons and `Ctrl+Alt+L` GFM pipe-table alignment.
- **Fenced Code Blocks:** Crisp embedded-border code frames with calm language markers, one-click Copy buttons with visual confirmation, and horizontal scrolling for wide lines.
- **Themes and Surface Styles:** Built-in JetBrains Rider Dark, Rider Light, Terminal Dark, and Terminal Light palettes, plus KDE Konsole `.colorscheme` and Windows Terminal `.json` support. Switch between `Flat`, `Classic TUI`, and `Islands` styles from the `View` menu or the clickable Theme/Style pill in the bottom-left bar.
- **Workspace File Explorer and Navigation:** Sidebar with workspace header, file count, open-file indicator, inline filter (`/`), fuzzy Quick File Finder (`Ctrl+P`), Link Picker (`o`), floating Find Bar (`Ctrl+F`) with Match Case (`Aa`), and canonical workspace-root path containment for file creation, rename, move, and delete.
- **Safe Editing:** Full undo/redo history, Vim Normal and Insert modes, `Alt+Drag` box selection, automatic reload on external disk changes, persisted preferences in `~/.config/escmark/settings.json`, and an Unsaved Changes guard when closing or switching files.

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
  --style <flat|classic|islands>  UI surface style (default: saved setting or flat)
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
| `Ctrl+F` | Open floating Find Bar (matches highlighted in Editor and Preview) |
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
