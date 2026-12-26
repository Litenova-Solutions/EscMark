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

### 1. Uneven Column Widths & Long Sentences (Already Aligned: Hover Format Pill Stays Hidden)

| ID  | Status | Component           | Notes and Detailed Behavior Description                                                                                                                                                     | Latency |
| :-: | :----- | :------------------ | :------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | ------: |
| 01  | Ready  | `LayoutComposer`    | Proportional column sizing protects narrow columns like ID and Latency from collapsing while distributing remaining horizontal budget across wide prose columns with square-root weighting. |  0.4 ms |
| 02  | Ready  | `MarkdownParser`    | Tracks exact UTF-16 source character offsets from inline spans through every wrapped visual line so single-word selection sync never leaks onto adjacent lines or blank separators.         |  1.2 ms |
| 03  | Ready  | `WaylandSurface`    | Direct `libwayland-client` + `wl_shm` + `wl_surface.frame` VSync pacing eliminates flickering and cuts cold startup latency to ~20 ms with ~27 MiB RSS on Wayland desktops.                 |  2.8 ms |
| 04  | Ready  | `SimdCanvas`        | Blends solid rectangles, rounded corners, box-drawing primitives, bilinear images, and FreeType glyph quads directly into BGRA8888 shared memory with zero OpenGL dependency.               |  0.6 ms |
| 05  | Ready  | `TextBuffer`        | Supports full undo/redo history, double-click word selection, triple-click line selection, Alt+Drag rectangular box edits, word jumps, and preserved CRLF or LF line endings.               |  0.1 ms |
| 06  | Ready  | `WorkspaceTree`     | Recursively indexes markdown files while skipping build directories like `bin`, `obj`, `node_modules`, and `.git`, and exposes fuzzy filtering and inline file CRUD operations.             |  3.1 ms |
| 07  | Ready  | `BuiltInPalettes`   | Provides built-in dark and light Rider and Terminal palettes alongside KDE Konsole `.colorscheme` and Windows Terminal `.json` import so dark/light toggles preserve visual consistency.    | 0.05 ms |
| 08  | Ready  | `FileSettingsStore` | Persists window geometry, sidebar width ratio, split ratio, active style, theme pair, line numbers, word wrap, and scroll sync state via source-generated AOT JSON.                         |  0.3 ms |

### 2. Unformatted Raw Table (Hover Shows `Format` Pill; Click Preserves Scroll Position)

Scroll the Editor down here while leaving your caret near the top of the file, hover this table so the `Format` pill appears, and click it (or press `Ctrl+Alt+L`). The table aligns cleanly without jumping the Editor back to line 1, and once aligned the hovering `Format` pill disappears after the brief `Aligned` confirmation.

| Key | Mode | Action | Notes |
|:---|:---:|---:|:---|
|`Ctrl+S`|All|Save|Writes buffer atomically|
|`Ctrl+Alt+L`|Editor|Format Tables|Aligns pipes and pads columns cleanly|
| `Alt+Drag` | Editor | Box Select | Edits rectangular column blocks |
|`Space+p`|Normal|Split H|Toggles side-by-side live preview|

### 3. Wide Multi-Column Table with Escaped Pipes, Empty Cells & Multi-Cell Selection

Drag across multiple cells and rows in Preview to verify that table borders (`|`, `+`, `-`) never highlight and copying emits clean tab-separated cells (`\t`) and newline-separated rows (`\n`). In Editor, use `Shift+Wheel` or drag the block scrollbar to scroll horizontally.

| Code | Protocol | Direction | Escaped Pipe Example | Inline Code Pipe | Link Reference | Optional Note | Throughput |
| :--- | :---: | :---: | :--- | :--- | :--- | :--- | ---: |
| `W01` | `wl_shm` | Client -> Compositor | `read \| write` | `a | b | c` | [README](../README.md) | Non-overwriting 4-slot pool | 240 FPS |
| `W02` | `xdg_wm_base` | Bidirectional | `min \| max \| tile` | `flags & (A | B)` | [Testing Doc](../docs/TESTING.md) | | 0.2 ms |
| `W03` | `wp_viewporter` | Client -> Compositor | `1x \| 1.25x \| 2x` | `scale > 1.0 ? hi | lo` | [Roadmap](../docs/ROADMAP.md) | Fractional HiDPI crisp glyphs | 0.05 ms |
| `W04` | `zwp_text` | Input -> Editor | `utf8 \| utf16` | `ch == '\|'` | [Changelog](../CHANGELOG.md) | Preserves source offsets | 0.07 ms |

---

## Multi-Language Code Blocks & Copy Button Verification

In Editor mode (with `View` -> `Scrollable Blocks` enabled), fenced code blocks render as non-wrapping, horizontally scrollable framed boxes without a `Format` pill. In Preview mode, dragging inside code selects only code text (never borders or the language bar), and clicking the top-right Copy button copies the raw snippet.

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
    public const string DiagnosticBanner = "EscMark Native AOT SIMD Renderer - verifying that very long single-line string literals scroll cleanly inside both Editor and Preview code block borders without colliding with the Copy button.";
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

### JavaScript

```javascript
// Arrow functions, regex, template literals, and async/await highlighting
export const parseBadgeLabel = async (url, fallback = "Status") => {
  const match = /^https:\/\/img\.shields\.io\/badge\/([^/?#]+)/i.exec(url);
  if (!match) return fallback;
  return decodeURIComponent(match[1].replaceAll("-", " "));
};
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

### Go

```go
package wayland

import "fmt"

type FrameBudget struct {
	TargetHz int    `json:"target_hz"`
	Backend  string `json:"backend"`
}

func (b FrameBudget) Summary() string {
	return fmt.Sprintf("%s @ %dHz (raw `backtick` literal)", b.Backend, b.TargetHz)
}
```

### Python

```python
from dataclasses import dataclass

@dataclass(frozen=True)
class ScrollAnchor:
    source_line: int
    viewport_ratio: float = 0.35

    def describe(self) -> str:
        return f"Anchor(line={self.source_line}, ratio={self.viewport_ratio:.2f}) -- long horizontal verification line for Python syntax highlighting and scrollable editor fences"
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

### Bash

```bash
#!/usr/bin/env bash
set -euo pipefail

dotnet publish src/EscMark.Linux/EscMark.Linux.csproj \
  -r linux-x64 -c Release -o publish/linux-x64

install -m 0755 publish/linux-x64/escmark "$HOME/.local/bin/escmark"
```

### CSS

```css
@media (prefers-color-scheme: dark) {
  .preview-pane {
    --surface-bg: #1e1f22;
    --accent-blue: #548af7;
    display: grid;
    padding: 12px 16px;
  }
}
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
  "scrollEditorTables": true,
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

### TOML

```toml
[renderer]
backend = "wayland"
vsync_frame_callback = true
shm_slots = 4

[typography]
font_family = "JetBrains Mono"
font_size_pt = 12
scaled_headings = true
```

### Diff

```diff
- public const int DividerHitTolerancePx = 6;
+ public const int DividerHitTolerancePx = 3;
- TreeWidthRatio = Math.Clamp(s.TreeWidthRatio, 0.12f, 0.48f);
+ TreeWidthRatio = Math.Clamp(s.TreeWidthRatio, 0.07f, 0.48f);
```

### HTML

```html
<div align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="../docs/assets/escmark-lockup-dark.png">
    <img src="../docs/assets/escmark-lockup-light.png" alt="EscMark" height="64">
  </picture>
</div>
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

### Nested Markdown Fence (4 Backticks) & Tilde Fence (`~~~`)

````markdown
## Nested Markdown Snippet

- Renders `inline code` and **bold** inside a 4-backtick Markdown fence.
- Even triple backticks stay intact inside this block:

```csharp
var ok = true;
```
````

~~~text
Tilde-delimited code fence containing ```triple backticks``` on the same line, plus a very wide diagnostic trace: [00:00.019] wl_display_roundtrip -> xdg_toplevel.configure(1440x900) -> FreeType.RasterizeGlyphs(118) -> wl_surface.commit -> first-frame-ms=20.04
~~~

### 4-Space Indented Code Block (CommonMark Non-Fenced)

    indented_block_line_1 = "No fence delimiters required"
    indented_block_line_2 = "CommonMark 4-space indented code block"

---

## Native Ahead-of-Time HTML Rendering

EscMark parses and renders common Markdown/GitHub HTML natively with zero browser engine and zero reflection. Toggle Dark/Light theme (`Ctrl+Shift+T`) to watch the `<picture>` logo below switch between `escmark-lockup-dark.png` and `escmark-lockup-light.png` in real time.

<!-- This block-level HTML comment must remain completely invisible in Preview. -->

<div align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="../docs/assets/escmark-lockup-dark.png">
    <source media="(prefers-color-scheme: light)" srcset="../docs/assets/escmark-lockup-light.png">
    <img src="../docs/assets/escmark-lockup-light.png" alt="EscMark" height="64">
  </picture>

  <p><strong>Native Ahead-of-Time HTML Preview inside EscMark.</strong></p>

  <p>
    <a href="../README.md"><img src="https://img.shields.io/badge/Docs-README-blue.svg" alt="Docs: README"></a>
    <a href="#tables-wide-content-alignment-formatting"><img src="https://img.shields.io/badge/Jump-Tables-green.svg" alt="Jump: Tables"></a>
    <a href="#multi-language-code-blocks-copy-button-verification"><img src="https://img.shields.io/badge/Jump-Code%20Blocks-purple.svg" alt="Jump: Code Blocks"></a>
    <a href="#bottom-anchor-section-scroll-sync-end-of-file-check"><img src="https://img.shields.io/badge/Jump-Bottom-orange.svg" alt="Jump: Bottom"></a>
  </p>

  <p>
    <a href="#selection-sync-repeated-short-words">Selection Sync</a> &middot;
    <a href="#native-ahead-of-time-html-rendering">HTML Preview</a> &middot;
    <a href="#local-images-image-viewer-verification">Images</a> &middot;
    <a href="#commonmark-gfm-inline-edge-cases">Inline Edge Cases</a>
  </p>
</div>

<details>
  <summary>Expandable HTML Details &amp; Summary Block</summary>
  <p>Rendered natively without leaking raw <code>&lt;details&gt;</code> or <code>&lt;summary&gt;</code> tags.<br/>Hard line breaks via <code>&lt;br/&gt;</code> start a new line cleanly.</p>
</details>

<h4 align="center">Centered HTML H4 Heading &amp; Native HTML Table</h4>

<table>
  <thead>
    <tr>
      <th align="left">HTML Element</th>
      <th align="center">Category</th>
      <th align="right">Native Rendering</th>
    </tr>
  </thead>
  <tbody>
    <tr>
      <td align="left"><code>&lt;picture&gt;</code> + <code>&lt;source&gt;</code></td>
      <td align="center">Theme-Aware Media</td>
      <td align="right">Dark/Light swap</td>
    </tr>
    <tr>
      <td align="left"><code>&lt;a&gt;&lt;img&gt;&lt;/a&gt;</code></td>
      <td align="center">Remote Badge</td>
      <td align="right">Clickable pill</td>
    </tr>
    <tr>
      <td align="left"><code>&lt;table&gt;</code> / <code>&lt;details&gt;</code></td>
      <td align="center">Structured Block</td>
      <td align="right">Native layout</td>
    </tr>
  </tbody>
</table>

<ul>
  <li>HTML unordered item one with <strong>strong bold</strong> and <em>em italic</em>.</li>
  <li>HTML unordered item two with <kbd>Ctrl+Shift+T</kbd>, <del>deleted</del>, <u>underlined</u>, and <mark>marked</mark> spans.</li>
</ul>

<blockquote>
  <p>Native HTML <code>&lt;blockquote&gt;</code> rendered with the same non-selectable left accent bar as Markdown quotes.</p>
</blockquote>

<hr/>

Inline HTML inside a normal Markdown paragraph: <!-- hidden inline comment --> <strong>strong</strong>, <b>bold</b>, <em>em</em>, <i>italic</i>, <code>inline_code()</code>, <kbd>Ctrl+Alt+L</kbd>, <del>del</del>, <s>strike</s>, <u>underline</u>, <mark>highlight</mark>, x<sup>2</sup> + y<sub>n</sub>, and an <a href="../README.md">HTML anchor link</a>.<br/>This sentence follows an inline <code>&lt;br/&gt;</code> hard break.

---

## Local, Remote & SVG Images Verification

Click any local or loaded remote image below to open the Image Viewer (`Wheel` zoom, click-drag pan, `0` Fit, `1` 1:1, `[` / `]` Prev/Next, `Esc` Close). On linked images, left-click still opens the Image Viewer while the top-right `Open Link` pill (or the Image Viewer `Open Link` button) follows the link; `Ctrl+Click` or middle-click opens local Markdown links in a new EscMark window, and `Alt+Left` / `Alt+Right` steps back and forward through navigation history. Toggle `View` -> `Remote Images` (or pass `--no-remote-images`) to compare live remote fetching against offline placeholder cards.

### 1. Standalone Local Image (Auto-Fitted Card)

![EscMark Rider Dark Islands Mode](../docs/screenshots/escmark-islands-dark.png)

### 2. HTML Image with Explicit Width (`width="420"`)

<img src="../docs/screenshots/escmark-islands-light.png" alt="EscMark Rider Light Preview" width="420">

### 3. Linked Local Image (Click: Image Viewer; `Open Link` Pill / `Ctrl+Click`: Follow Link)

[![EscMark Classic TUI Screenshot](../docs/screenshots/escmark-classic-dark.png)](../README.md)

### 4. Local SVG (Native `librsvg-2` Rasterization)

<div align="center">
  <img src="../packaging/linux/escmark.svg" alt="EscMark Local SVG Icon" width="96" height="96">
</div>

### 5. Remote Markdown PNG (Async `libcurl` + Disk Cache + Image Viewer)

![EscMark Code and Find Screenshot (Remote)](https://raw.githubusercontent.com/Litenova-Solutions/EscMark/main/docs/screenshots/escmark-code-and-find.png)

### 6. Remote Centered HTML `<img>` with Explicit Height

<div align="center">
  <img src="https://raw.githubusercontent.com/Litenova-Solutions/EscMark/main/docs/assets/escmark-lockup-dark.png" alt="EscMark Remote Lockup" height="64">
</div>

### 7. Remote Theme-Aware `<picture>` (Press `Ctrl+Shift+T` to Swap)

<div align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/Litenova-Solutions/EscMark/main/docs/assets/escmark-lockup-dark.png">
    <source media="(prefers-color-scheme: light)" srcset="https://raw.githubusercontent.com/Litenova-Solutions/EscMark/main/docs/assets/escmark-lockup-light.png">
    <img src="https://raw.githubusercontent.com/Litenova-Solutions/EscMark/main/docs/assets/escmark-lockup-light.png" alt="EscMark Remote Theme Lockup" height="56">
  </picture>
</div>

### 8. Remote SVG Image

<div align="center">
  <img src="https://raw.githubusercontent.com/Litenova-Solutions/EscMark/main/packaging/linux/escmark.svg" alt="EscMark Remote SVG Icon" width="84" height="84">
</div>

### 9. Unavailable Remote URL (Graceful Fallback & Failure Backoff)

![Missing Remote Asset](https://invalid.example.test/missing-image.png)

---

## CommonMark & GFM Inline Edge Cases

Setext Level 1 Heading
======================

Setext Level 2 Heading
----------------------

### ATX Heading with Trailing Hashes ###

- **Backslash escapes:** \*not italic\*, \_not italic\_, \`not code\`, \[not link\], \~not strike\~, \\literal backslash\\.
- **Intraword underscores (must remain plain, never italic):** `snake_case_identifier` and plain_text_with_underscores_inside_words and foo_bar_baz.
- **Double-backtick inline code containing backticks:** ``code with a `single backtick` inside`` and `` `leading/trailing space trimmed` ``.
- **Nested inline formatting:** ***bold italic***, **bold containing *italic* and `code`**, ~~strikethrough with **bold** inside~~.
- **HTML entities & numeric character references:** &amp; &lt; &gt; &quot; &copy; &middot; &mdash; &#123; &#x7D;.
- **Reference links, collapsed refs, angle autolinks & bare URLs:** [EscMark Repo][escmark-repo], [escmark-repo][], <https://github.com/Litenova-Solutions/EscMark>, https://dotnet.microsoft.com/en-us/download/dotnet, and same-document jump [Back to Top](#escmark-kitchen-sink-edge-case-verification).
- **Long unbreakable URL for word-wrap stress testing:** https://example.invalid/escmark/verification/2026/12/long-unbreakable-path-segment-abcdefghijklmnopqrstuvwxyz0123456789/split-pane-overflow-guard?mode=split-horizontal&sync=true&theme=rider-dark

[escmark-repo]: https://github.com/Litenova-Solutions/EscMark "EscMark Repository"

* * *

___

---

## Deeply Nested Lists, Task Checklists & Non-Selectable Chrome

Drag across this entire section and copy (`Ctrl+C`) to verify that bullets, task checkboxes, horizontal rules, and blockquote bars never highlight visually and never pollute clipboard text.

- [x] **Exact character-level source maps**
  - [x] Track `SourceStart` and `SourceLength` on every `StyledSpan`
  - [x] Preserve sliced offsets across word-wrap boundaries
    - [x] Verify Editor -> Preview single-word selection on `native` and `it`
    - [x] Verify Preview -> Editor reverse selection highlighting
- [x] **Non-selectable Preview decorative chrome**
  - [x] Table borders and alignment padding never highlight or copy
  - [x] Code block borders and headers never highlight or copy
  - [x] Blockquote bars, list bullets, task checkboxes, and horizontal rules never highlight or copy
- [x] **Bidirectional synchronized scrolling & cursor following**
  - Scroll Editor down to the bottom and confirm Preview follows smoothly
  - Scroll Preview back up and confirm Editor tracks the same anchor paragraph
    1. First ordered child inside unordered parent
    2. Second ordered child with `inline code` and *emphasis*
       - Third-level bullet testing deep indentation alignment
       - Continuation text that wraps cleanly across multiple visual rows when the viewport narrows in Split Horizontal mode
- [ ] **Future platform milestones**
  - [ ] Windows Direct2D / DirectWrite native host
  - [ ] macOS Metal / CoreText native host

---

## Nested Blockquotes (3 Levels with Lists & Code)

> Level 1 blockquote introducing a design note about synchronized scroll anchors and selection fidelity.
>
> > Level 2 blockquote with **bold emphasis**, `inline_code()`, and an embedded bullet list:
> >
> > - First quoted item mentioning native performance
> > - Second quoted item mentioning it once
> >
> > > Level 3 deeply nested blockquote verifying triple left bar alignment, non-selectable bars on drag, and wrapping behavior across narrow split panes.
> > >
> > > ```csharp
> > > // Code block nested inside a level-3 blockquote
> > > int clamped = Math.Clamp(value, 110, 640);
> > > ```

---

## Interactive QA Checklist (Test Every Feature Here)

1. **Table Format Pill Visibility:** Hover Table 1 (aligned: no `Format` button) vs. Table 2 (unaligned: `Format` button appears).
2. **Scroll-Preserving Format:** Leave caret at line 1, scroll Editor to Table 2, click `Format` -> Editor stays at Table 2.
3. **Scrollable Editor Blocks:** Scroll inside the C# or wide Table 3 block in Editor with `Shift+Wheel` or drag its scrollbar; toggle `View` -> `Scrollable Blocks` to compare wrapped vs. scrollable mode.
4. **Clean Table & Chrome Selection:** Drag across wrapped lines in Table 1 (`Notes` cell), across multiple cells/rows in Table 3, across the 3-level blockquote, and across the task list; paste into a scratchpad to verify zero border/marker glyphs.
5. **Native HTML & Theme Swap:** Press `Ctrl+Shift+T` while viewing the HTML section to verify dark/light `<picture>` logo switching and centered badges/links.
6. **Find Bar (`Ctrl+F`):** Search `computeScrollbarThumb`, toggle `Aa` Match Case, press `Enter` / `Shift+Enter`, and confirm both panes scroll and highlight cleanly.
7. **Image Viewer, Remote Images, SVG & Navigation History:** Click any local, remote, linked, or SVG image to open the Image Viewer (`Wheel` zoom, click-drag pan, `[` / `]` cycle, `Open Link` on linked images); click the floating `Open Link` pill to navigate in-place (`Alt+Left` / `Alt+Right` for Back/Forward) or `Ctrl+Click` / middle-click any local link to open it in a new EscMark window; toggle `View` -> `Remote Images` to switch between cached remote images and offline cards; press `o` in Preview to open the Link Picker.
8. **Vim & Box Editing:** Press `i` to edit, `Alt+Drag` to box-select columns, `Ctrl+Z` / `Ctrl+Y` to undo/redo, and `Ctrl+Q` while dirty to verify the Unsaved Changes guard.

---

## Bottom Anchor Section (Scroll Sync End-of-File Check)

When you scroll either the Editor or Preview all the way down to this final section, both panes should arrive cleanly at the bottom of the document without overshoot, blank-space drift, or scrollbar thumb clipping.

1. Scroll Editor to this line -> Preview shows this exact numbered list.
2. Scroll Preview back to the top -> Editor returns to `# EscMark Kitchen Sink & Edge-Case Verification`.
3. Select `## Multi-Language Code Blocks & Copy Button Verification` in Editor -> Preview automatically scrolls to show it.
4. Drag the Editor scrollbar thumb directly -> Preview tracks in real time without triggering the split divider resize cursor.
5. Drag the outer window border or corner -> the whole application window resizes smoothly without flickering.
