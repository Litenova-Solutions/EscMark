# EscMark Agent and Contributor Guide

This guide defines the architecture, invariants, naming conventions, and verification workflow for contributors and coding agents working in the EscMark repository.

## Stack and Compiler Gates

- **Runtime and SDK:** .NET 11 (`net11.0`), `Nullable=enable`, `ImplicitUsings=enable`, `TreatWarningsAsErrors=true`, `CS1591` XML documentation enforced on all public types and members.
- **Native AOT:** `EscMark.Linux` builds with `PublishAot=true`. Do not introduce reflection-based serialization, runtime code generation, or unannotated reflection. JSON settings use source-generated `SettingsJsonContext`.
- **Linux Native Interop:** Direct P/Invoke bindings under `src/EscMark.Wayland/Interop/` (`libwayland-client`, `libwayland-cursor`, `libxkbcommon`, `libc`) and `src/EscMark.Linux/Interop/` (FreeType, Fontconfig, and SDL2 X11 fallback). No browser engine or managed UI toolkit dependencies.

## Eleven-Project Boundaries and Encapsulation

Dependencies point strictly inward. Never invert a dependency or leak an implementation detail across project boundaries:

1. **`src/EscMark.Html.Abstractions/`**
   - Zero NuGet dependencies and zero project references.
   - Public entry points are `IHtmlParser`, `HtmlParseOptions`, `Nodes/` (`HtmlFragment`, closed `HtmlNode` union, `HtmlAttribute`, `HtmlTagKind`), and `Scanning/` (`IHtmlEntityDecoder`, `IHtmlBlockScanner`, `IHtmlInlineScanner`, `HtmlBlockBoundary`, `HtmlInlineMatch`).
   - Contains only pure HTML contracts and models. Never reference EscMark Markdown, Workbench, or OS concepts.
2. **`src/EscMark.Html/`**
   - References only `EscMark.Html.Abstractions` (zero NuGet dependencies, zero Markdown references).
   - **Only `HtmlParserFactory` is `public`.** Every entity table, tag lexer, attribute reader, block/inline scanner, and fragment tree builder is `internal` or `internal sealed`.
3. **`src/EscMark.Diagrams.Abstractions/`**
   - Zero NuGet dependencies and zero project references.
   - Public entry points are `IDiagramRenderer`, `DiagramKind` (`Mermaid`, `MathDisplay`), `DiagramThemeColors`, `DiagramColor`, and the closed `DiagramRenderResult` union (`Rendered`, `Unsupported`, `SyntaxError`).
   - Contains only pure OS-agnostic diagram and math SVG contracts and color models.
4. **`src/EscMark.Diagrams/`**
   - References only `EscMark.Diagrams.Abstractions` (zero NuGet dependencies, zero reflection, `IsAotCompatible=true`).
   - **Only `DiagramRendererFactory` is `public`.** Every Mermaid parser/renderer (`flowchart`, `sequence`, `state`, `class`, `er`, `pie`), Sugiyama layered graph layout engine, LaTeX math parser/renderer, and SVG canvas writer is `internal` or `internal sealed`.
5. **`src/EscMark.Markdown.Abstractions/`**
   - Zero NuGet dependencies and zero project references.
   - Public entry points are `IMarkdownDocumentFactory` and the `IMarkdownDocument` aggregate root (`SourceText`, `SourceLines`, `Blocks`, `Links`, `Tables`, `CreateLayout(DocumentLayoutOptions)`, `Highlight()`, `FormatTables()`, `FormatTable(EditorTableId)`, `ExportHtml(HtmlExportOptions)`).
   - Contains only pure Markdown contracts and models (`Layout/`, `Parsing/`, `Styling/`, `Syntax/`, `Tables/`). Never reference EscMark UI, Workbench, or OS concepts in types or XML comments.
6. **`src/EscMark.Markdown/`**
   - References only `EscMark.Markdown.Abstractions` and `EscMark.Html.Abstractions` (zero NuGet dependencies).
   - **Only `MarkdownDocumentFactory` is `public`.** Every parser, HTML-to-Markdown projector, layout strategy, tokenizer, table helper, and HTML exporter is `internal` or `internal sealed`.
   - Internal `MarkdownDocument` lazily evaluates `Blocks`, `Links`, `Tables`, and `DocumentHighlight`, supports O(1) immutable copy-on-write line edits via `WithLineEdit(...)`, and caches the last `DocumentLayout` by `(MaxColumns, UseScaledHeadings)` so raw typing triggers zero full parses.
7. **`src/EscMark.Workbench.Abstractions/`**
   - References only `EscMark.Markdown.Abstractions` (zero NuGet dependencies, zero concrete palettes, zero OS-specific concepts such as KDE Konsole).
   - Public entry points are `IWorkbenchFactory` and `IWorkbench`, which is strictly command-and-input driven (`Dispatch(InputEvent)`, `Tick()`, `Execute(WorkbenchCommand)`, `RequestQuit(bool)`, `DrainEffects()`) and exposes 9 read-only host views (`Workspace`, `Document`, `Editor`, `Preview`, `FindBar`, `Dialogs`, `Chrome`, `Appearance`, `Layout`).
   - Do not promote internal workbench plumbing (`*Controller`, `*Router`, `*Mutator`, `*Storage`, `*Coordinator`) into `.Abstractions`.
8. **`src/EscMark.Workbench/`**
   - References only `EscMark.Workbench.Abstractions` and `EscMark.Markdown.Abstractions` (zero NuGet dependencies, zero SDL/Linux interop).
   - **Only `WorkbenchFactory` is `public`.** All other types are `internal` or `internal sealed`.
   - Composes true domain aggregates (`Workspace`, `OpenDocument`, `EditorPane`, `PreviewPane`, `FindBar`, `DialogOverlay`, `WorkbenchChrome`, `WorkbenchAppearance`, `WorkspaceLayout`) directly inside `Workbench` without a central `WorkbenchContext` or coordinator middleman layer.
9. **`src/EscMark.Wayland.Abstractions/`**
   - Zero NuGet dependencies and zero EscMark project references (kept cleanly isolated so it can spin out into a standalone reusable Wayland/2D surface library later).
   - Public entry points are `IWindowSurfaceFactory`, `IWindowSurface`, `ISurfaceCanvas`, `IWindowHitTestClassifier`, `WindowOptions`, `PointerButton`, and the closed `WindowEvent` union.
10. **`src/EscMark.Wayland/`**
   - References only `EscMark.Wayland.Abstractions` (zero NuGet dependencies, zero EscMark references).
   - **Only `WaylandSurfaceFactory` is `public`.** Organized into `Interop/`, `Connection/`, `Shell/`, `Input/`, `Clipboard/`, and `Raster/`, with all protocol objects and SIMD BGRA8888 blitters `internal` or `internal sealed`.
11. **`src/EscMark.Linux/`**
   - Single composition root in `src/EscMark.Linux/Program.cs`.
   - All host-internal interfaces live under `src/EscMark.Linux/Abstractions/` (never beside concrete implementations), including `Abstractions/Rendering/IRenderTarget.cs` which decouples all 20+ UI painters from both `FramebufferRenderTarget` (`EscMark.Wayland`) and `SdlRenderTarget` (SDL2 fallback).
   - All visual differences between `Flat`, `ClassicTui`, `Islands`, and `Shadcn` live behind `ISurfaceStyle` in `src/EscMark.Linux/Styles/`. Zero `IsIslands`, `IsClassic`, or `IsShadcn` branches are permitted in painters or chrome code.
   - Linux-specific terminal integration (`KonsoleProfileDiscovery`, `KonsoleThemeReader`), native file dialogs (`kdialog`/`zenity`), XDG Desktop Portal system theme monitoring, and standalone HTML/Cairo vector PDF export live under `src/EscMark.Linux/`.

## Critical Invariants

- **Workspace path containment:** Every mutating workspace operation (`CreateFile`, `CreateDirectory`, `RenameSelected`, `MoveSelected`, `DeleteSelected`) in `src/EscMark.Workbench/Workspace/Tree/WorkspaceFileOperations.cs` must verify canonical paths with `PathContainment.IsInsideRoot(...)`.
- **Automatic cursor scrolling:** `src/EscMark.Workbench/Input/Keyboard/KeyboardRouter.cs` enforces `FollowEditorCursorIfMoved(...)` centrally after every key press, text entry, and paste. Any new cursor navigation or edit command automatically keeps the caret visible vertically, horizontally (in wide table blocks and unwrapped editor mode), and synced with Preview.
- **O(1) theme checks:** `ThemePreference` caches the active `ColorPalette`; never call `ThemeResolver.Resolve(...)` on hot render paths.
- **No silent exception swallows:** Route all recoverable I/O, watcher, settings, and theme-reader failures through `IDiagnosticSink` or return an explicit closed result union (`DocumentLoadResult`, `DocumentSaveResult`, `FileOperationResult`).

## Coding Style and Naming Grammar

- **Folder and file budgets:** Keep every folder at or under 10 `.cs` files, one top-level type per file, file-scoped namespaces matching folder paths.
- **Models vs. value objects:** Use `readonly record struct` strictly for small, immutable value objects (IDs, ranges, colors, text positions, `PaneRect`, `GlyphEntry`, `HeadingMetrics`). Use explicit `sealed class` declarations with `required` and `init` properties for models, snapshots, options, layouts, and results. Use `abstract class` with `sealed class` cases for closed unions (`WorkbenchCommand`, `InputEvent`, `HostEffect`, `ActiveOverlay`, `MarkdownBlock`, `ThemeId`).
- **Explicit C#:** No primary constructors on classes, no `!` null-forgiving operators, no procedural `static class` dumps (reserve `static class` for extensions, P/Invoke bindings, and `Program`), and no fake pattern names (use `*Builder` only for actual Builders).
- **Project naming grammar:**
  - `EscMark.Markdown`: `Layout/` + `IBlockLayout` / `*BlockLayout` / `LayoutComposer`, `Syntax/Tokenizers/` + `ILanguageTokenizer` / `*Tokenizer`, zero-allocation `ref struct LineCursor`, `Tables/GfmTable*`.
  - `EscMark.Workbench`: plain domain nouns for aggregates (`Workspace`, `OpenDocument`, `EditorPane`, `PreviewPane`, `FindBar`, `DialogOverlay`, `WorkbenchChrome`, `WorkbenchAppearance`, `WorkspaceLayout`), `*CommandHandler`, `*Mode`, `*Drag`, `*Region`, `*Store`, `*Reader`.
  - `EscMark.Linux`: `*Painter`, `*SurfaceStyle`, `ClipScope` (`ref struct`), `SdlWindowSurface`, `SdlEventLoop`, `SdlCursorHost`.
- **Documentation prose:** Keyboard ASCII only (no em/en dashes, curly quotes, emojis, or arrow glyphs in prose or XML comments) and one line per Markdown paragraph.

## Testing Policy

EscMark uses realistic functional scenarios and rendered visual end-to-end tests instead of isolated mocked unit tests. Read [docs/TESTING.md](docs/TESTING.md) before adding tests, fixing bugs, or replacing platform backends:

- Test exclusively through public boundaries (`IHtmlParser`, `IDiagramRenderer`, `IMarkdownDocumentFactory`, `IWorkbenchFactory`/`IWorkbench`, `IWindowSurfaceFactory`, and the compiled `escmark` Native AOT binary). Never add `InternalsVisibleTo` or mock internal components.
- Reproduce every bug fix with a realistic input scenario or visual frame case rather than a white-box test on private helpers.
- Verify visual changes by inspecting actual and diff images; never blindly overwrite golden frames to silence a failure.

## Build, Install, and Verification Commands

Run a full Release build after every code change (must produce `0 Warning(s)` and `0 Error(s)`):

```bash
dotnet build -c Release
```

Publish Native AOT and install locally to `~/.local/bin/escmark`:

```bash
./scripts/install-local.sh
```

Run headless visual verification using the built-in frame dump options (creates a hidden SDL window, renders one full frame, writes a PPM image, and exits):

```bash
escmark samples/kitchen-sink.md --style islands --theme rider-dark --dump-frame /tmp/islands-dark.ppm
escmark samples/kitchen-sink.md --style islands --theme rider-light --dump-frame /tmp/islands-light.ppm
escmark samples/kitchen-sink.md --style classic --theme terminal-dark --dump-frame /tmp/classic-dark.ppm
escmark samples/kitchen-sink.md --style flat --theme rider-dark --dump-menu 2 --dump-frame /tmp/view-menu.ppm
escmark samples/kitchen-sink.md --style islands --theme rider-dark --dump-find "computeScrollbarThumb" --dump-frame /tmp/find-code.ppm
escmark README.md --style islands --theme rider-dark --dump-image --dump-frame /tmp/image-viewer.ppm
escmark README.md --style islands --theme rider-dark --dump-about --dump-frame /tmp/about.ppm
escmark README.md --style islands --theme rider-dark --dump-unsaved --dump-frame /tmp/unsaved.ppm
```

## Current Scope Boundaries

- The Linux Native AOT host (`EscMark.Linux`) is the active desktop target.
- Keep `EscMark.Html.*`, `EscMark.Diagrams.*`, `EscMark.Markdown.*`, and `EscMark.Workbench.*` completely OS-agnostic so future hosts (such as a Windows host) require only a thin platform project.
