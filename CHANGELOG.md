# Changelog

All notable changes to EscMark are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and EscMark adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.3.0] - 2026-12-26

### Added

- Direct Wayland SHM and SIMD 2D rendering backend via the standalone, zero-dependency `LiteWayland.Abstractions` and `LiteWayland` libraries (`libwayland-client`, `xdg-shell`, `wp_fractional_scale_v1`, `wp_viewporter`, `libxkbcommon`, 4-slot `wl_shm` buffer pool, `wl_surface.frame` VSync pacing, and BGRA8888 SIMD compositor). On Linux x64 Wayland desktops, cold first-frame startup drops from 83.7-108.5 ms / 91.5-92.5 MiB peak RSS on SDL2 to 20.8-26.3 ms / 26.7-27.1 MiB peak RSS while keeping automatic SDL2 fallback on X11.
- `--backend <auto|wayland|sdl2|offscreen>` CLI option to select the Wayland direct, SDL2, or headless offscreen rendering backend explicitly.
- Native ahead-of-time HTML rendering in Preview with zero browser engine or reflection, supporting `<div align="center">`, `<center>`, `<picture>` with dark and light `<source media="(prefers-color-scheme: dark|light)">` image switching, `<img>` with `width` and `height`, clickable remote badge pills (`<a href><img alt></a>`), `<details>` and `<summary>`, `<table>`, `<h1>` through `<h6>`, `<ul>`, `<ol>`, `<li>`, `<blockquote>`, `<hr>`, `<br>`, hidden `<!-- ... -->` comments, and inline `<strong>`, `<b>`, `<em>`, `<i>`, `<code>`, `<kbd>`, `<del>`, `<s>`, `<u>`, `<mark>`, `<sup>`, `<sub>`, and `<a href>`.
- Horizontally scrollable, non-wrapping framed blocks for fenced code blocks in the raw Markdown editor matching pipe tables, with O(1) incremental single-line wrap patching inside scrollable blocks (0.07 ms median keystroke on 1.0 MB documents). Renamed the View menu toggle from `Scrollable Tables` to `Scrollable Blocks`.
- Three-tier automated test suite under `tests/EscMark.Tests/` covering public-boundary functional scenarios, headless visual golden parity across `LiteWayland` and `SDL2`, live Wayland frame pacing, version consistency, and 1.0 MB engine throughput and binary footprint checks.

### Changed

- Selection highlighting and `Ctrl+C` copy in Preview now exclude decorative chrome (`TextStyleFlags.NonSelectable`) including table borders and alignment padding, code block frames, blockquote accent bars, horizontal rules, list bullets, task checkboxes, and continuation padding. Dragging across multiple table cells or rows copies tab-separated cell text with newline-separated rows and no box-drawing characters.
- The hovering `Format` button on Editor pipe tables now appears only when the table needs alignment (or during the brief `Aligned` confirmation state) and remains hidden on already-aligned tables and fenced code blocks.
- Synchronized scrolling between Editor and Preview now uses proportional viewport anchoring, and clicking, moving the caret, or selecting text in either pane scrolls the opposite pane when the matching source line lies outside its visible viewport.
- Expanded `samples/kitchen-sink.md` to exercise all 16 syntax-highlighted languages, aligned, unaligned, and wide escaped-pipe tables, nested 4-backtick and tilde fences, 4-space indented code, native HTML blocks and inline tags, dark/light `<picture>` switching, local and linked images, CommonMark/GFM inline edge cases, non-selectable chrome, and an interactive QA checklist.
- Automated version consistency verification across `Directory.Build.props`, `CHANGELOG.md`, `--version`, and the About dialog, and added GitHub App token support in the release workflow to publish signed APT and RPM updates to `Litenova-Solutions/packages`.

### Fixed

- When scrolling horizontally inside wide Preview tables or code blocks or resizing on Wayland, rapid frame commits previously caused visible flickering because the compositor could still read a buffer while the next frame wrote to it. `LiteWayland` now paces commits with `wl_surface.frame` callbacks, marks opaque window regions via `wl_surface.set_opaque_region`, and grows a 4-slot non-busy `wl_shm` buffer pool so busy compositor buffers are never overwritten.
- When clicking the hovering `Format` button (or running `Ctrl+Alt+L`) while scrolled away from the Editor caret, table formatting previously snapped the Editor viewport back to the caret line near the top of the file. Formatting now preserves the current Editor scroll position.

## [0.2.0] - 2026-12-25

### Added

- Custom zero-allocation, SIMD-accelerated (`SearchValues<char>`) CommonMark and GFM parser in `EscMark.Markdown`, removing the `Markdig` NuGet dependency so `EscMark.Markdown` ships with zero NuGet packages.
- Immutable O(1) incremental line-edit syntax highlighting (`IMarkdownDocument.WithLineEdit`) backed by SOH-sized 256-row copy-on-write chunks (`ChunkedHighlightRows`) and in-place single-line editor wrap patching, reducing 1.0 MB editor keystroke and wrap latency from 80.7 ms to 0.008 ms.
- Warm font path and Wayland DPI scale caching in `~/.cache/escmark/fonts.v1`, lazy FreeType face loading, and off-thread CPU glyph/icon atlas pre-baking overlapped concurrently with SDL2 window and GPU context creation.
- Optional runtime-loaded `libwebp.so.7` decoding fast path (`NativeLibrary.TryLoad`) delivering 12.4 ms median RGBA decode on `1840x1020` WebP images when installed, falling back to `Sdcb.SimdCodecs.Webp` when absent.

### Changed

- Compacted `StyledSpan` (40-byte `ReadOnlyMemory<char>` slice), `TextStyle` (4 bytes), `StyledLine`, `StyledTextRow`, `TableCell`, and `WrappedEditorRow` into value types allocated in SOH-sized `SpanSlabArena` slabs, and parallelized Markdown parsing, code-block highlighting, Preview layout, and editor syntax highlighting for large files. On Linux x64 Native AOT, 1.0 MB parse, layout, and highlight median time dropped from 99.3 ms to 14.1 ms, cached-AST resize re-layout dropped from 22.2 ms to 1.69 ms, and headless / Wayland startup on 1.0 MB files dropped from 445 ms / 530 ms to 126 ms / 209 ms with 80-93 MiB lower peak RSS.
- Replaced per-line `ExtractPlainText()` allocations in `SearchIndex` with single-span fast paths, reusable scratch buffers, SIMD first-character prefiltering, and parallel chunk scanning, cutting 1.0 MB dual-pane Find (`Ctrl+F`) median time from 6.85 ms to 0.34 ms.
- Shrunk the default glyph atlas texture from `2048x2048` (16 MiB) to `1024x512` (2 MiB), skipped hidden editor wrapping in Preview mode, switched Preview code-block, image-block, heading, and search-match lookups to O(log N) binary search, and switched headless `--dump-frame` PPM export to a single pooled contiguous write.
- Reduced the stripped Linux x64 Native AOT binary size from 6.2 MiB to 5.5 MiB.

### Fixed

- When dragging across wrapped lines inside a table cell in Preview, selection previously swept horizontally across column dividers into adjacent cells on the same row. Selection, `Ctrl+C` copy, triple-click, and Editor selection sync now stay scoped to the active cell when both endpoints remain in that cell, while dragging across columns or row dividers still selects multiple cells or rows.
- When typing on a line in the raw Markdown editor, syntax highlighting previously trailed by one keystroke because `EditorPane` rebuilt wrap rows before `OpenDocument` refreshed the document snapshot. `Workbench` now updates `OpenDocument` before wrapping so every keystroke highlights on the same frame.
- When parsing GFM task list items (`- [x] item` and `- [ ] item`), Preview previously rendered a double space after the checkbox indicator. Preview now emits a single space after task checkbox markers.

## [0.1.1] - 2026-12-24

### Fixed

- Added explicit SVG dimensions (`240x240`), multi-size rounded PNG app icons (`48x48`, `128x128`, `256x256`, `512x512`, and `/usr/share/pixmaps/escmark.png`), and post-install icon/desktop cache refresh scripts in `.deb` and `.rpm` packages so KDE Plasma, KRunner, Discover, and GNOME launchers display the EscMark icon reliably.
- Set SDL2 `SDL_APP_ID`, `SDL_APP_NAME`, `SDL_VIDEO_WAYLAND_WMCLASS`, and `SDL_VIDEO_X11_WMCLASS` hints so Wayland and X11 window managers match running EscMark windows to `escmark.desktop` for taskbar and Alt+Tab icons.

## [0.1.0] - 2026-12-24

### Added

- Five-project Native AOT .NET 11 architecture separating Markdown contracts and engine (`EscMark.Markdown.*`), UI-agnostic workbench state (`EscMark.Workbench.*`), and the Linux SDL2/FreeType GPU desktop host (`EscMark.Linux`).
- Live Markdown preview and side-by-side editor supporting Preview, Split Horizontal, Split Vertical, and Editor views with draggable dividers and double-click 50/50 reset.
- Bidirectional scroll sync and live cross-pane text selection sync between Editor and Preview, including multi-line Preview selection and `Alt+Drag` box selection in the Editor.
- Pure-C# SIMD local image decoding (`Sdcb.SimdCodecs`) for PNG, JPEG, WebP, GIF, and BMP with asynchronous background decoding, pooled RGBA upload buffers, pre-sized loading placeholders, and an Image Viewer dialog supporting cursor-anchored zoom, click-and-drag panning, Fit/1:1 toggles, and Prev/Next document image navigation.
- Bordered fenced code blocks with subtle language labels, one-click Copy buttons, horizontal scrolling, and syntax highlighting for C#, TypeScript, JavaScript, JSON, YAML, TOML, Diff, HTML/XML, Markdown, and generic grammar-driven languages.
- Proportional-width Markdown tables in Preview and non-wrapping horizontally scrollable table blocks in the Editor with hover `Format` buttons and `Ctrl+Alt+L` GFM pipe-table alignment.
- Built-in JetBrains Rider Dark, Rider Light, Terminal Dark, and Terminal Light palettes, KDE Konsole `.colorscheme` and Windows Terminal `.json` theme import, and `Flat`, `Classic TUI`, and `Islands` UI styles.
- Workspace File Explorer sidebar with inline filter (`/`), fuzzy Quick File Finder (`Ctrl+P` / `f f`), Link Picker (`o`), Find Bar (`Ctrl+F`) with Match Case (`Aa`), canonical path containment for file operations, and an Unsaved Changes guard.
- Automated GitHub Actions CI and tag-driven Linux release workflows packaging `.tar.gz`, `.deb`, and `.rpm` artifacts with `SHA256SUMS.txt` and build provenance attestations.
