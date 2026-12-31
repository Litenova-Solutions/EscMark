# EscMark Testing Architecture

EscMark verifies correctness through realistic functional scenarios and rendered visual checks against the real application rather than isolated unit tests on internal classes. This document explains why isolated unit tests and mock-heavy suites are rejected in this repository, defines the three-tier end-to-end testing architecture, and sets the rules that human contributors and coding agents must follow when adding features, fixing defects, or replacing platform backends such as the upcoming direct Wayland renderer.

Read [AGENTS.md](../AGENTS.md) for EscMark's eleven-project boundaries and compiler gates. Read [CONTRIBUTING.md](../CONTRIBUTING.md) for local build and verification commands.

## Why Isolated Unit Tests Fail This Codebase

Traditional unit tests that isolate one class behind mocks or test private helper methods add maintenance cost without catching the defects that actually break a native desktop Markdown editor. The table below summarizes each rejected testing style and the concrete failure mode it produces in EscMark.

| Rejected Style | Primary Failure Mode | Replacement in EscMark |
| --- | --- | --- |
| Mocked unit tests on internal classes | Mocks encode assumed call order and hide real wiring bugs | Real `IWorkbench` scenarios with zero internal mocks |
| White-box tests via `InternalsVisibleTo` | Locks in internal types and breaks valid refactors | Public contract tests on `IMarkdownDocumentFactory` and `IWorkbenchFactory` |
| Pure coverage-chasing tests | Inflates test count on trivial getters without testing behavior | Behavior-driven user journeys covering real inputs and outputs |
| Text-only checks for UI features | Misses clipping, border bleed, HiDPI scaling, and GPU/pixel bugs | Golden-frame visual tests against the compiled `escmark` binary |

### Mocks Hide Real Integration and Ordering Bugs

Most defects in a desktop editor occur at the seam between subsystems, not inside an isolated helper function. In EscMark `0.1.1`, typing a character in the raw editor left syntax highlighting trailing by one keystroke because `Workbench.OnEditorMutated` called `EditorPane` wrapping before `OpenDocument` refreshed the `IMarkdownDocument` snapshot. Isolated unit tests on `EditorPane` with a mocked document or on `OpenDocument` alone would both pass while the shipped application remained broken. Driving the real `IWorkbench` instance with `InputEvent.KeyPressed` and `InputEvent.TextEntered` catches ordering defects immediately because the test exercises the exact composition wired in production.

### White-Box Tests Block Structural and Performance Refactors

EscMark enforces strict project encapsulation: `EscMark.Markdown` exposes only `MarkdownDocumentFactory`, and `EscMark.Workbench` exposes only `WorkbenchFactory`. That encapsulation made it possible in `0.2.0` to replace `Markdig` with a custom SIMD CommonMark and GFM parser, compact `StyledSpan` and `StyledLine` from heap classes into slab-allocated value types, and introduce copy-on-write 256-row `ChunkedHighlightRows` without changing any public caller. Had the repository accumulated hundreds of unit tests coupled to internal classes via `InternalsVisibleTo`, every structural improvement would have required rewriting the test suite even when user-visible behavior stayed identical.

### Text Assertions Miss Layout, Pixel, and Backend Defects

A native desktop renderer can pass every string assertion while rendering broken pixels. Table-cell drag selection bleeding across vertical column dividers, clipped code-block Copy buttons, misaligned HiDPI fonts, missing async image uploads, and broken window chrome only surface when real layout geometry and real rendered frames are inspected. As EscMark prepares to replace SDL2 and OpenGL with a direct `libwayland-client` and SIMD `wl_shm` software compositor, only end-to-end visual tests against the compiled binary can prove that two completely different rendering backends draw the same interface.

### Agentic Development Amplifies Brittle Test Churn

EscMark is developed with heavy AI coding agent workflows. When an agent encounters failing white-box unit tests after a legitimate architectural refactor, brittle mocks force the agent to spend iterations patching test scaffolding or weakening assertions instead of verifying product behavior. Scenario and visual tests anchor every agent session to observable user outcomes: real Markdown documents, real key and pointer events, real clipboard and file-system effects, and real rendered frames.

## Testing Boundaries and Entry Points

Every automated test in EscMark enters exclusively through one of six stable public boundaries:

1. `IHtmlParser` (`EscMark.Html`): pure HTML subset fragment parsing, entity decoding, and block/inline boundary scanning.
2. `IDiagramRenderer` (`EscMark.Diagrams`): pure Mermaid (`flowchart`, `sequence`, `state`, `class`, `er`, `pie`) and LaTeX display math (`$$...$$`) SVG rendering and theme adaptation.
3. `IMarkdownDocumentFactory` (`EscMark.Markdown`): pure Markdown parsing, block layout, incremental `WithLineEdit` highlighting, link extraction, GFM table formatting, and standalone HTML export against real Markdown text.
4. `IWorkbenchFactory` and `IWorkbench` (`EscMark.Workbench`): full headless desktop state driven strictly by `Dispatch(InputEvent)`, `Execute(WorkbenchCommand)`, `Tick()`, `RequestQuit(bool)`, and `DrainEffects()` over real files and temporary workspace directories.
5. `IWindowSurfaceFactory` (`EscMark.Wayland`): offscreen SIMD framebuffer blending, clipping, premultiplied/area image scaling, clipboard/wakeup semantics, and Wayland frame pacing.
6. The compiled Native AOT `escmark` binary (`EscMark.Linux`): full process startup, CLI parsing, font loading, image decoding, windowing, rendering, frame export, and headless HTML/PDF export.

Tests must never use `InternalsVisibleTo` to reach internal parsers, tokenizers, routers, or painters. Tests must never introduce mocking libraries (`Moq`, `NSubstitute`, `FakeItEasy`) to fake EscMark's own components. Where a test needs filesystem isolation (for example testing save, external disk reload, or workspace file creation), it creates a unique temporary directory with real files on disk and deletes it on teardown.

## Three-Tier Test Architecture

The test suite lives in `tests/EscMark.Tests/` (added to `EscMark.slnx` and executed in `.github/workflows/ci.yml`) and is organized into three tiers with distinct responsibilities and speed budgets.

| Tier | Entry Point | Target Runtime | CI Gate |
| --- | --- | --- | --- |
| Tier 1 (Functional Workbench Scenarios) | `IWorkbench` and `IMarkdownDocument` in-process | Under 2 seconds | Blocking on every PR |
| Tier 2 (Visual End-to-End Frame Tests) | Compiled Native AOT `escmark` binary | 5 to 15 seconds | Blocking on every PR |
| Tier 3 (Startup and Engine Benchmarks) | Native AOT binary and harness | 30 to 90 seconds | Scheduled or opt-in summary |

### Functional Workbench Scenarios (Tier 1)

Tier 1 tests realistic user journeys end to end without opening an OS window. Each test opens a real Markdown file (such as `samples/kitchen-sink.md` or a temporary workspace), dispatches a viewport size, sends real keyboard and pointer inputs, and asserts on the resulting view state and drained `HostEffect` values.

Tier 1 covers five behavioral areas:

- **Editing and file lifecycle:** Entering Vim Insert mode, typing, `Backspace`, `Enter`, Undo/Redo round-trips, `Ctrl+S` saving to disk, external file modification reload, and the Unsaved Changes guard when switching files or quitting.
- **Selection, copy, and cross-pane sync:** Forward and upward mouse drag inside wrapped Preview table cells, `Ctrl+C` clipboard output (`HostEffect.CopyToClipboard`), triple-click cell selection, cross-cell and cross-row drag fallback, `SplitHorizontal` Preview-to-Editor `SyncedSelectionFromPreview`, single-word repeated-token selection sync (`native`, `it`), and `Alt+Drag` rectangular box selection in the editor.
- **Search, navigation, and formatting:** Dual-pane Find (`Ctrl+F`), `MatchCase` toggle via pointer click, `Enter` and `Shift+Enter` match cycling, `Ctrl+Alt+L` GFM pipe-table alignment and second-pass idempotence, view-mode transitions (`Preview`, `SplitHorizontal`, `SplitVertical`, `Editor`), link picker, and modal open/close behavior.
- **Markdown specification and incremental editing invariants:** CommonMark and GFM parsing (Setext headings, closing ATX hashes, intraword underscores, backslash escapes, multi-backtick code spans, reference links, angle and bare autolinks, linked images, escaped table pipes, task lists, nested blockquotes, indented and tilde code fences, HTML entities, empty/single-line files, CRLF vs LF equivalence, parallel large-document parsing) and span-for-span parity between `IMarkdownDocument.WithLineEdit(...)` and a fresh full `Highlight()` across edits inside prose, headings, fences, and tables, verifying full snapshot immutability.
- **Security and containment invariants:** Rejecting path-traversal attempts (such as `../../escape.md`) across workspace file creation, rename, move, and delete via `PathContainment`.

### Visual End-to-End Frame Tests (Tier 2)

Tier 2 executes the real published Native AOT `escmark` binary to catch rendering, typography, layout, theme, and interaction regressions that state assertions cannot see.

The visual matrix renders a deterministic window size and pinned font configuration across:

- Styles, views, and themes: `islands` Dark, `islands` Light, `classic` Dark, `flat` Dark, `shadcn` Dark, Document Outline (`--dump-scenario outline`), and zero-argument Start Page.
- Chrome, dialogs, and exports: open `View` popup menu (`--dump-menu 2`), dual-pane Find Bar highlighting inside fenced code blocks (`--dump-find`), Image Viewer (`--dump-image` on `README.md`), About dialog (`--dump-about`), Unsaved Changes prompt (`--dump-unsaved`), and headless `--export-html` / `--export-pdf` verification.
- Scripted interaction frames: a lightweight, deterministic dump scenario option (for example `--dump-script <path>` or named dump states) that replays pointer and keyboard inputs before capturing the frame so wrapped table-cell selection, Split Horizontal sync highlights, scrollable editor tables, and File Explorer filtering are visually verified automatically.

Each scenario compares the rendered frame against a committed golden PNG under `tests/EscMark.Tests/Goldens/`:

- **Same-backend comparison:** Enforces exact pixel parity (zero unexpected differing pixels) when running on the pinned CI environment (`ubuntu-latest` with standard distro fonts), so unintended pixel shifts fail immediately.
- **Cross-backend comparison (SDL2 vs direct Wayland):** Supports a bounded perceptual/channel-delta tolerance mode to compare two rendering backends (for example SDL2 OpenGL vs a direct Wayland `wl_shm` SIMD compositor) where subpixel rounding can differ by 1 channel unit.
- **Actionable failure artifacts:** On any mismatch, the test writes `<name>.actual.png`, `<name>.expected.png`, and `<name>.diff.png` (amplified visual diff heatmap) into the test output directory and prints pixel diff count, percentage, and max channel delta so a developer or agent can inspect the exact regression without reproducing it manually.

For CI validation of the upcoming direct Wayland backend, Tier 2 runs against both an offscreen CPU `ShmSurface` target (zero compositor dependency) and a headless Wayland compositor (such as `weston --backend=headless-backend.so`) so protocol negotiation, `xdg-shell` configure events, `wl_shm` buffer commits, and keyboard/pointer input paths are exercised on every pull request.

### Startup and Engine Performance Benchmarks (Tier 3)

Performance is a core product requirement for EscMark, but wall-clock timings fluctuate on shared CI runners and must not cause flaky build failures. Tier 3 therefore runs as an explicit benchmark suite (`--filter Category=Perf` or a dedicated benchmark harness) rather than a strict millisecond assertion inside Tier 1.

Tier 3 measures:

- **True interactive time-to-first-frame:** Measured via a dedicated `--benchmark-first-frame` flag on `EscMark.Linux` that initializes the real host backend, renders and presents frame 1, and exits immediately without `--dump-frame`'s `SDL_RenderReadPixels` GPU readback or 24 MB PPM disk write.
- **Native AOT engine latency and allocations:** Median and p95 timings across `README.md`, `samples/kitchen-sink.md`, 260 KB (6,048 lines), and 1.0 MB (24,195 lines) for full parse/layout/highlight, cached-AST resize re-layout, GFM table formatting, dual-pane Find, incremental single-line keystroke + wrap, and PNG/JPEG/WebP image probe and decode.
- **Binary and dependency footprint:** Stripped Native AOT binary size and `ldd` verification confirming direct ELF links remain restricted to `libc` and `libm` (all graphics, typography, and optional codec libraries remain dynamically loaded).

## Planned Project Layout

The test project follows EscMark's folder budget (at most 10 `.cs` files per folder, one top-level type per file, file-scoped namespaces):

```text
tests/
  EscMark.Tests/
    EscMark.Tests.csproj
    Fixtures/
      TempWorkspaceFixture.cs
      WorkbenchTestSession.cs
      VisualFrameRunner.cs
      PngImageComparer.cs
    Scenarios/
      EditingLifecycleTests.cs
      TableCellSelectionTests.cs
      SelectionSyncTests.cs
      FindAndNavigationTests.cs
      MarkdownParsingTests.cs
      IncrementalHighlightTests.cs
      WorkspaceSecurityTests.cs
    Visual/
      VisualParityTests.cs
    Goldens/
      islands-dark.png
      islands-light.png
      classic-dark.png
      view-menu.png
      find-code.png
      image-viewer.png
      about.png
      unsaved.png
```

## Rules for Contributors and Coding Agents

Follow these rules in every session that modifies EscMark:

1. **Test through public boundaries only.** Drive `IMarkdownDocumentFactory`, `IWorkbenchFactory`, or the compiled `escmark` binary. Do not add `InternalsVisibleTo` or mock internal classes.
2. **Reproduce every bug with a realistic scenario first.** When fixing a bug (such as keystroke highlight lag or wrapped table-cell selection bleed), add a Tier 1 scenario or Tier 2 visual case that reproduces the exact user input and fails before the fix.
3. **Verify visual changes visually.** Whenever a change alters layout, typography, styles, or a rendering backend, run Tier 2 visual tests and inspect any generated `.actual.png` and `.diff.png` artifacts before updating golden PNGs. Never blindly regenerate goldens to make a failing check pass.
4. **Keep Tier 1 fast and deterministic.** Tier 1 scenarios must complete in under 2 seconds total, use isolated temporary directories for file-system writes, and never depend on `~/.config/escmark/settings.json` or host desktop state.
5. **Prove backend parity before switching defaults.** Any new platform host or rendering backend (such as direct Wayland `wl_shm`) must pass the full Tier 2 visual matrix and Tier 1 scenario suite before replacing the existing backend as the default.
6. **Separate interactive startup from frame export in measurements.** Use `--benchmark-first-frame` when measuring interactive startup latency; reserve `--dump-frame` for visual verification and golden image generation.

## Trade-Offs and Limits

This architecture accepts three deliberate trade-offs in exchange for refactor freedom and real-world bug detection:

- **Golden PNG sensitivity to system fonts:** FreeType rasterization can vary slightly across Linux distributions or FreeType minor versions. Exact pixel checks therefore target the pinned CI image (`ubuntu-latest`) and local runs use a small perceptual tolerance unless running in strict CI mode.
- **Deliberate golden maintenance on UI changes:** Intentional visual updates (new chrome elements, spacing changes, theme palette tweaks) require reviewing the diff images and committing updated golden PNGs in the same pull request.
- **Coarser failure localization than single-method unit tests:** When a Tier 1 scenario fails, the assertion identifies the broken user-visible behavior rather than a specific private helper method. Because EscMark's codebase is compact and strictly layered, locating the faulty module from a clear scenario failure takes seconds while avoiding thousands of lines of mock maintenance.
