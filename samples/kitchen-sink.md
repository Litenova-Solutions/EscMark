# EscMark Kitchen Sink & Edge-Case Verification

Welcome to the comprehensive Markdown stress test for **EscMark**. This file exercises headings, repeated short words like it and native, nested emphasis, inline code, links, fenced code blocks across multiple languages, wide and aligned tables, deeply nested lists, task checklists, multi-level blockquotes, horizontal rules, HTML blocks, and long unbreakable URLs.

## Selection Sync & Repeated Short Words

Testing exact character-level selection sync requires repeated occurrences of short words on the same line and across consecutive paragraphs. If you select the word native here, only this single native token should highlight in Preview, not the second native token later in this sentence, and never trailing blank lines.

Now test a very short word: it appears here, it appears again right after a comma, and it even appears inside words like item, literal, and split. Selecting the standalone word it in either Editor or Preview must highlight only that exact occurrence in the opposite pane, never every other it on the line.

Here is a paragraph with mixed inline styles to verify offset mapping across formatting boundaries: **bold native text**, *italic native text*, ***bold italic text***, ~~strikethrough text~~, `inline_code_token`, and a [hyperlink to the README](../README.md) followed by plain trailing words.

## Headings Hierarchy (H1 through H6)

### Level 3 Heading with `InlineCode` and [Link](https://example.org/h3)

#### Level 4 Heading: Synchronization & Layout Stress

##### Level 5 Heading with **Bold** and *Italic*

###### Level 6 Heading for Deep Outline Verification

---

## Tables: Wide Content, Alignment & Formatting

### 1. Uneven Column Widths & Long Sentences (Preview Intrinsic Sizing Test)

| ID  | Status | Component          | Notes and Detailed Behavior Description                                                                                                                                                                | Latency |
| :-: | :----- | :----------------- | :----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------: |
| 01  | Ready  | `LayoutComposer`   | Intrinsic water-filling column sizing protects narrow columns like ID and Latency from collapsing while distributing remaining horizontal budget across wide prose columns with square-root weighting. |  0.4 ms |
| 02  | Ready  | `MarkdownParser`   | Tracks exact UTF-16 source character offsets from Markdig inline spans through every wrapped visual line so single-word selection sync never leaks onto adjacent lines or blank separators.            |  1.2 ms |
| 03  | Ready  | `SdlWindowSurface` | Borderless Wayland edge resizing and corner resize cursors respond smoothly on KDE Plasma 6 KWin without clipping scrollbars or stealing titlebar double-click maximize gestures.                      |  2.8 ms |
| 04  | Ready  | `VertexBatch`      | Batches solid rectangles, box-drawing primitives, and FreeType glyph quads into compact GPU draw calls per frame with minimal managed heap allocations.                                                |  0.6 ms |
| 05  | Ready  | `TextBuffer`       | Supports full undo/redo history, double-click word selection, triple-click line selection, Alt+Drag rectangular box edits, word jumps, and preserved CRLF or LF line endings.                          |  0.1 ms |
| 06  | Ready  | `WorkspaceTree`    | Recursively indexes markdown files while skipping build directories like `bin`, `obj`, `node_modules`, and `.git`, and exposes fuzzy filtering and inline file CRUD operations.                        |  3.1 ms |
| 07  | Ready  | `BuiltInPalettes`  | Provides built-in dark and light Rider and Terminal palettes alongside KDE Konsole `.colorscheme` and Windows Terminal `.json` import so dark/light toggles preserve visual consistency.               | 0.05 ms |
| 08  | Ready  | `FileSettingsStore`| Persists window geometry, sidebar width ratio, split ratio, active style, theme pair, line numbers, word wrap, and scroll sync state via source-generated AOT JSON.                                    |  0.3 ms |

### 2. Unformatted Raw Table (Test `Edit -> Format Tables` / `Ctrl+Alt+L`)

| Key          |  Mode  |        Action | Notes                                 |
| :----------- | :----: | ------------: | :------------------------------------ |
| `Ctrl+S`     |  All   |          Save | Writes buffer atomically              |
| `Ctrl+Alt+L` | Editor | Format Tables | Aligns pipes and pads columns cleanly |
| `Alt+Drag`   | Editor |    Box Select | Edits rectangular column blocks       |
| `Space+p`    | Normal |       Split H | Toggles side-by-side live preview     |

---

## Multi-Language Code Blocks & Copy Button Verification

### C# (.NET 11 / Native AOT)

```csharp
using System.Collections.Frozen;
using System.Runtime.CompilerServices;

namespace EscMark.Samples;

/// <summary>
/// Demonstrates <see cref="ScrollAnchorMapper"/> with C# 14/15 Rider syntax highlighting.
/// </summary>
public sealed class ScrollAnchorMapper(IReadOnlyList<int> sourceLines)
{
    private static readonly FrozenSet<string> Keywords = FrozenSet.ToFrozenSet(["native", "split", "preview", "editor"]);
    private readonly int _totalCount = sourceLines.Count;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double MapToTargetRow(double sourceLine)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sourceLine);
        return _totalCount == 0 ? 0.0 : Math.Clamp(sourceLine / _totalCount, 0.0, 1.0);
    }

    public string FormatProgress(int current) => $"Line {current + 1}/{_totalCount} ({MapToTargetRow(current):P0})\n";

    // Intentionally very long line to verify horizontal scrolling and Copy button clearance:
    public const string DiagnosticBanner = "EscMark Native AOT GPU Renderer - verifying that very long single-line string literals scroll cleanly inside the code block border without colliding with the Copy button.";
}
```

### TypeScript

```typescript
/** Formats viewport metrics for the status readout. @param metrics Active surface dimensions */
export interface ViewportMetrics {
  readonly widthPx: number;
  readonly heightPx: number;
  readonly dpiScale: number;
}

@sealed
export function computeScrollbarThumb(
  trackHeight: number,
  contentHeight: number,
  scrollOffset: number,
): { y: number; height: number; label: string } {
  if (contentHeight <= trackHeight) {
    return { y: 0, height: trackHeight, label: `100% (${trackHeight}px)` };
  }
  const height = Math.max(28, Math.round((trackHeight * trackHeight) / contentHeight));
  const maxScroll = Math.max(1, contentHeight - trackHeight);
  const y = Math.round((scrollOffset / maxScroll) * (trackHeight - height));
  return { y, height, label: `${Math.round((scrollOffset / maxScroll) * 100)}%` };
}
```

### Rust

```rust
pub fn clamp_ratio(value: f32, min: f32, max: f32) -> f32 {
    if value < min {
        min
    } else if value > max {
        max
    } else {
        value
    }
}
```

### SQL

```sql
SELECT d.file_path, COUNT(l.url) AS link_count, MAX(d.updated_at) AS last_modified
FROM documents AS d
LEFT JOIN document_links AS l ON l.document_id = d.id
WHERE d.size_bytes <= 5242880
GROUP BY d.file_path
ORDER BY last_modified DESC
LIMIT 25;
```

### JSON

```json
{
  "style": "Islands",
  "theme": "Rider Dark",
  "viewMode": "SplitHorizontal",
  "syncScrolling": true,
  "showLineNumbers": true,
  "wordWrapEditor": true,
  "treeWidthRatio": 0.16,
  "splitRatio": 0.5
}
```

### YAML

```yaml
workbench:
  default_view: split-horizontal
  sync_scrolling: true
  sidebar:
    min_width_px: 110
    min_ratio: 0.07
  themes:
    - Rider Dark
    - Rider Light
    - Terminal Dark
    - Terminal Light
```

### Bash

```bash
#!/usr/bin/env bash
set -euo pipefail

dotnet publish src/EscMark.Linux/EscMark.Linux.csproj \
  -r linux-x64 -c Release -o publish/linux-x64

install -m 0755 publish/linux-x64/escmark "$HOME/.local/bin/escmark"
```

### Diff

```diff
- public const int DividerHitTolerancePx = 6;
+ public const int DividerHitTolerancePx = 3;
- TreeWidthRatio = Math.Clamp(s.TreeWidthRatio, 0.12f, 0.48f);
+ TreeWidthRatio = Math.Clamp(s.TreeWidthRatio, 0.07f, 0.48f);
```

### XML

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <PublishAot>true</PublishAot>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
</Project>
```

---

## Deeply Nested Lists & Task Checklists

- [x] **Exact character-level source maps**
  - [x] Track `SourceStart` and `SourceLength` on every `StyledSpan`
  - [x] Preserve sliced offsets across word-wrap boundaries
    - [x] Verify Editor -> Preview single-word selection on `native` and `it`
    - [x] Verify Preview -> Editor reverse selection highlighting
- [x] **Bidirectional synchronized scrolling**
  - Scroll Editor down to the bottom and confirm Preview follows smoothly
  - Scroll Preview back up and confirm Editor tracks the same anchor paragraph
    1. First ordered child inside unordered parent
    2. Second ordered child with `inline code` and *emphasis*
       - Third-level bullet testing deep indentation alignment
       - Continuation text that wraps cleanly across multiple visual rows when the viewport narrows in Split Horizontal mode
- [ ] **Planned platform and quality milestones**
  - [ ] Windows Direct2D / DirectWrite native host
  - [ ] Automated unit test project

---

## Nested Blockquotes (3 Levels with Lists & Code)

> Level 1 blockquote introducing a design note about synchronized scroll anchors and selection fidelity.
>
> > Level 2 blockquote with **bold emphasis**, `inline_code()`, and an embedded bullet list:
> >
> > - First quoted item mentioning native performance
> > - Second quoted item mentioning it once
> >
> > > Level 3 deeply nested blockquote verifying triple `▎ ▎ ▎` left bar alignment and wrapping behavior across narrow split panes.
> > >
> > > ```csharp
> > > // Code block nested inside a level-3 blockquote
> > > int clamped = Math.Clamp(value, 110, 640);
> > > ```

---

## Links, Autolinks, Long Unbreakable URLs & Inline HTML

- Relative repository link: [Project README](../README.md)
- External named link: [Markdig CommonMark Parser](https://github.com/xoofx/markdig)
- Bare autolink: https://dotnet.microsoft.com/en-us/download/dotnet
- Long unbreakable URL for word-wrap stress testing: https://example.invalid/escmark/verification/2026/12/long-unbreakable-path-segment-abcdefghijklmnopqrstuvwxyz0123456789/split-pane-overflow-guard?mode=split-horizontal&sync=true&theme=rider-dark

<div class="escmark-html-block">
  <p>Raw HTML block fallback rendered in muted monospace text.</p>
</div>

---

## Bottom Anchor Section (Scroll Sync End-of-File Check)

When you scroll either the Editor or Preview all the way down to this final section, both panes should arrive cleanly at the bottom of the document without overshoot, blank-space drift, or scrollbar thumb clipping.

1. Scroll Editor to this line -> Preview shows this exact numbered list.
2. Scroll Preview back to the top -> Editor returns to `# EscMark Kitchen Sink & Edge-Case Verification`.
3. Drag the Editor scrollbar thumb directly -> Preview tracks in real time without triggering the split divider resize cursor.
4. Drag the outer window border or corner -> the whole application window resizes smoothly.
