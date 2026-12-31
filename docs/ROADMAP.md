# EscMark Roadmap and Planned Features

This document tracks remaining planned features, enhancements, and additional platform targets for EscMark while keeping the core binary small and Native AOT compatible.

## Recently Shipped Capabilities (Now in Core)

- **Start Page, Native File Dialogs, and Multi-Tab Workspace:** Zero-argument launch opens an interactive Start Page with Recent Files/Folders and native Linux Open/Save dialogs (`kdialog`/`zenity`), paired with a multi-tab document bar (`Ctrl+T`, `Ctrl+W`, `Ctrl+Tab`, `Alt+1..9`), Wayland/SDL2 drag-and-drop, and bounded workspace scanning.
- **Native Mermaid Diagrams and LaTeX Math (`EscMark.Diagrams`):** Zero-dependency pure C# renderers for Mermaid `flowchart`, `sequenceDiagram`, `stateDiagram-v2`, `classDiagram`, `erDiagram`, and `pie`, plus LaTeX display math (`$$...$$`) and inline `$...$` math, rendered to theme-aware vector SVGs with interactive `Source` toggle.
- **GitHub HTML and Markdown Parity:** Inline images everywhere (headings, paragraphs, lists, Markdown/HTML tables), 50%/50% HTML screenshot grids, multi-line `<a href><picture>`, `#gh-dark-mode-only` / `#gh-light-mode-only`, `data:image/` URIs, interactive `<details>`/`<summary>` with nested Markdown, GitHub Alerts (`[!NOTE]` through `[!CAUTION]`), YAML frontmatter tables, GFM footnotes, clickable task checkboxes, and exact 1:1 DPI SVG/badge rasterization with premultiplied-alpha and area downsampling.
- **Editing, Search, Outline, and Export:** Document Outline sidebar tab (`Ctrl+Shift+M`), Find and Replace (`Ctrl+H`) with timeout-guarded Regex (`.*`), Workspace-Wide Search (`Ctrl+Shift+F`), smart Markdown editing (list/quote continuation, table `Tab`/`Shift+Tab`, `Ctrl+B`/`I`/`E`/`K`, clipboard PNG paste), standalone HTML5 (`--export-html`) and Cairo vector PDF (`--export-pdf`) export, `xkb_compose` dead-key input, and XDG Desktop Portal system dark/light theme auto-follow.

## Planned Enhancements

- **Expanded Diagram Coverage:** Add Mermaid `gantt`, `mindmap`, `timeline`, and `gitGraph` renderers alongside interactive diagram pan/zoom in the Image Viewer.
- **Configurable Keybindings and Editor Settings:** Customizable shortcut mappings, tab width (2 vs 4 spaces), font ligatures and fallback tuning, and line-height spacing.
- **Advanced Table Editing:** Insert/delete table row or column commands, column sorting, and optional auto-align on save.
- **Windows Native Host (`EscMark.Windows`):** Thin Direct2D / DirectWrite (or SDL2) Native AOT host reusing `EscMark.Html.*`, `EscMark.Diagrams.*`, `EscMark.Markdown.*`, and `EscMark.Workbench.*` unchanged, plus Windows file association and installer packaging.
- **Terminal (TUI) Frontend:** Optional pure-terminal host over `IWorkbench` for SSH and headless sessions.
- **Additional Linux Distribution Channels:** AppImage and AUR packages alongside the automated `.tar.gz`, `.deb`, and `.rpm` GitHub Release artifacts.
