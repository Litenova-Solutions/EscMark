# EscMark Roadmap and Planned Features

This document tracks planned features, enhancements, and additional platform targets for EscMark without bloating the core binary.

## Rendering and Markdown Extensions

- **Opt-in Remote HTTPS Image Loading:** Async background fetching with a bounded local disk and memory cache, timeout/size limits, and a `View`, `Load Remote Images` setting (disabled or opt-in by default so local viewing stays offline-safe and instantaneous).
- **SVG Image Support:** Render local `.svg` diagrams and badges cleanly in Preview (rasterized at exact HiDPI target dimensions without pulling in a browser engine).
- **Inline Images and Badge Rows:** Render inline images (`![badge](...)` and `[![badge](...)](url)`) side by side inside paragraphs and table cells instead of falling back to `[image: alt]`.
- **Mermaid and Diagram Blocks:** Render fenced `mermaid` blocks (or pluggable diagram renderers) cleanly inside Preview with source-synced fallback.
- **Math (LaTeX / KaTeX-Style) Rendering:** Support inline `$...$` and display `$$...$$` mathematical formulas.
- **GitHub Alerts and Footnotes:** Styled callout blocks (`> [!NOTE]`, `> [!TIP]`, `> [!WARNING]`, `> [!CAUTION]`) and interactive footnote jumps.

## Editing and Workspace Workflow

- **Multi-Tab or Recent-Files Switcher:** Open and switch between multiple Markdown documents in one window without losing scroll position, undo history, or unsaved edits.
- **Document Outline / Table of Contents Panel:** Collapsible heading tree synchronized with the current scroll and cursor position for navigating long specs and guides.
- **Find and Replace (`Ctrl+H`):** Extend the floating Find Bar with replacement input, Replace / Replace All actions, and regex mode.
- **Workspace-Wide Search (`Ctrl+Shift+F`):** Fast multi-file search across all Markdown files in the active workspace with match previews and direct jump.
- **Editor Table Editing Helpers:** Tab / Shift+Tab cell navigation inside Markdown pipe tables, insert/delete row or column actions, and optional auto-align on save.
- **Configurable Keybindings and Editor Settings:** Customizable shortcut mappings, tab width (2 vs 4 spaces), font ligatures/fallback tuning, and line-height spacing.
- **Export:** Export rendered Markdown documents to standalone HTML or printable PDF.

## Platforms and Quality

- **Windows Native Host (`EscMark.Windows`):** Thin Direct2D / DirectWrite (or SDL2) Native AOT host reusing `EscMark.Markdown.*` and `EscMark.Workbench.*` unchanged, plus Windows file association and installer packaging.
- **Terminal (TUI) Frontend:** Optional pure-terminal host over `IWorkbench` for SSH and headless sessions.
- **Automated Test Suite:** Committed xUnit / TUnit test project covering `EscMark.Markdown` (parsing, layout, water-filling tables, GFM alignment, syntax tokenizers) and `EscMark.Workbench` (cursor-following invariants, `PathContainment`, undo/redo, selection sync, search, and unsaved-changes guards).
- **Additional Linux Distribution Channels:** AppImage and AUR packages alongside the automated `.tar.gz`, `.deb`, and `.rpm` GitHub Release artifacts.
