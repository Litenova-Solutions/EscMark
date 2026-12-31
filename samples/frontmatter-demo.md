---
title: EscMark YAML Frontmatter and Multi-Tab Demo
engine: .NET 11 Native AOT
diagrams: Mermaid + LaTeX SVG
status: Ready
---

# YAML Frontmatter and Multi-Tab Companion Sample

This companion document lives beside [kitchen-sink.md](kitchen-sink.md) in `samples/` so you can test multi-file workflows immediately:

- **YAML Frontmatter:** Rendered above as a compact metadata table instead of raw `---` text.
- **Multi-Tab Switching:** Keep both `kitchen-sink.md` and `frontmatter-demo.md` open at the same time (`Ctrl+Tab`, `Alt+1`, `Alt+2`, `Ctrl+W`).
- **Workspace-Wide Search (`Ctrl+Shift+F`):** Search `Mermaid` or `Frontmatter` to jump across files in `samples/`.
- **Quick File Finder (`Ctrl+P`) & Back/Forward (`Alt+Left` / `Alt+Right`):** Click [Return to Kitchen Sink](kitchen-sink.md) and step back with `Alt+Left`.

> [!TIP]
> Try exporting this file directly from the CLI with `--export-html /tmp/frontmatter.html --export-pdf /tmp/frontmatter.pdf`.

```mermaid
flowchart LR
  Start[Start Page] --> Tabs[Multi-Tab Workspace]
  Tabs --> Outline[Document Outline]
  Tabs --> Search[Workspace Search]
```
