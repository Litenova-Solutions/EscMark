# Changelog

All notable changes to EscMark are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and EscMark adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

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
