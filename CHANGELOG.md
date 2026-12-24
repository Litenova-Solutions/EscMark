# Changelog

All notable changes to EscMark are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and EscMark adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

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
