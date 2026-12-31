# Contributing to EscMark

Thank you for your interest in contributing to EscMark.

## Prerequisites

- .NET 11 SDK (pinned in `global.json`)
- Linux native development libraries for SDL2, FreeType, Fontconfig, and Native AOT linking: `clang`, `zlib1g-dev`, `libsdl2-dev`, `libfreetype-dev`, `libfontconfig-dev`

## Architecture and Rules

EscMark enforces strict inward dependencies across eleven projects (`EscMark.Html.Abstractions`, `EscMark.Html`, `EscMark.Diagrams.Abstractions`, `EscMark.Diagrams`, `EscMark.Markdown.Abstractions`, `EscMark.Markdown`, `EscMark.Workbench.Abstractions`, `EscMark.Workbench`, `EscMark.Wayland.Abstractions`, `EscMark.Wayland`, `EscMark.Linux`) with `TreatWarningsAsErrors=true`, `Nullable=enable`, XML documentation (`CS1591`), and Native AOT (`PublishAot=true`) compatibility.

Read [AGENTS.md](AGENTS.md) before making structural changes for folder budgets, encapsulation rules, naming conventions, and coding standards. Read [docs/TESTING.md](docs/TESTING.md) for EscMark's end-to-end functional and visual testing architecture before writing tests.

## Building and Verifying Locally

Run a full Release build and automated test suite (must produce zero warnings and zero errors):

```bash
dotnet build -c Release
dotnet test -c Release --no-build
```

Publish and install the local Native AOT binary to `~/.local/bin/escmark`:

```bash
./scripts/install-local.sh
```

Verify rendering changes with headless frame dumps across dark, light, and classic styles:

```bash
escmark samples/kitchen-sink.md --style islands --theme rider-dark --dump-frame /tmp/islands-dark.ppm
escmark samples/kitchen-sink.md --style islands --theme rider-light --dump-frame /tmp/islands-light.ppm
escmark samples/kitchen-sink.md --style classic --theme terminal-dark --dump-frame /tmp/classic-dark.ppm
escmark README.md --style islands --theme rider-dark --dump-image --dump-frame /tmp/image-viewer.ppm
```

## Pull Requests

- Keep pull requests focused on one feature or bug fix.
- Update `CHANGELOG.md` under `[Unreleased]` for user-visible changes.
- Verify `dotnet build -c Release` and Native AOT publishing before opening a pull request.
