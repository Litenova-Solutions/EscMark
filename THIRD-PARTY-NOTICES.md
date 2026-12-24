# Third-Party Notices

EscMark is licensed under the [MIT License](LICENSE). EscMark builds on and dynamically interacts with the third-party software components listed below. Every direct, transitive, and runtime dependency uses a permissive open-source license compatible with MIT.

## Summary

| Component | Version | Integration | License | Source |
| --- | --- | --- | --- | --- |
| Markdig | 1.4.0 | Bundled NuGet package | BSD-2-Clause | https://github.com/xoofx/markdig |
| Sdcb.SimdCodecs (`Abstractions`, `Bmp`, `Color.Icc`, `Gif`, `Jpeg`, `Png`, `Webp`) | 2.1.0 | Bundled NuGet packages | MIT | https://github.com/sdcb/SimdCodecs |
| .NET Runtime and Native AOT (`Microsoft.DotNet.ILCompiler`, `Microsoft.NET.ILLink.Tasks`) | 11.0.1 | Statically linked runtime in Native AOT releases | MIT (plus upstream permissive notices) | https://github.com/dotnet/runtime |
| SDL2 (`libSDL2-2.0.so.0`) | System | Dynamically loaded at runtime (not bundled) | Zlib | https://libsdl.org/ |
| FreeType (`libfreetype.so.6`) | System | Dynamically loaded at runtime (not bundled) | FreeType License (FTL) / GPL-2.0-or-later | https://freetype.org/ |
| Fontconfig (`libfontconfig.so.1`) | System | Dynamically loaded at runtime (not bundled) | MIT-style / HPND | https://www.freedesktop.org/wiki/Software/fontconfig/ |

---

## Bundled Packages and Runtime

### Markdig

- **Package:** `Markdig` `1.4.0`
- **Project:** https://github.com/xoofx/markdig
- **License:** BSD-2-Clause

```text
Copyright (c) 2016-2026, Alexandre Mutel
All rights reserved.

Redistribution and use in source and binary forms, with or without modification,
are permitted provided that the following conditions are met:

1. Redistributions of source code must retain the above copyright notice, this
   list of conditions and the following disclaimer.

2. Redistributions in binary form must reproduce the above copyright notice,
   this list of conditions and the following disclaimer in the documentation
   and/or other materials provided with the distribution.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND
ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED
WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE FOR
ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES
(INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES;
LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON
ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS
SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```

### Sdcb.SimdCodecs

- **Packages:** `Sdcb.SimdCodecs.Abstractions`, `Sdcb.SimdCodecs.Bmp`, `Sdcb.SimdCodecs.Color.Icc`, `Sdcb.SimdCodecs.Gif`, `Sdcb.SimdCodecs.Jpeg`, `Sdcb.SimdCodecs.Png`, `Sdcb.SimdCodecs.Webp` (`2.1.0`)
- **Project:** https://github.com/sdcb/SimdCodecs
- **Origin note:** Derived from `SharpAstro/Codecs` (released under The Unlicense). EscMark does not reference the optional `Sdcb.SimdCodecs.Heif` package.
- **License:** MIT

```text
MIT License

Copyright (c) 2026 sdcb

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

### .NET Runtime and Native AOT

- **Packages:** `Microsoft.DotNet.ILCompiler`, `Microsoft.NET.ILLink.Tasks`, and the .NET 11 Runtime (`dotnet/runtime`)
- **Project:** https://github.com/dotnet/runtime
- **License:** MIT

```text
The MIT License (MIT)

Copyright (c) .NET Foundation and Contributors

All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

Native AOT binaries include statically linked runtime components from `dotnet/runtime` (such as zlib-ng, Brotli, ICU, Unicode data, xxHash, and LLVM-derived utilities), all under permissive open-source licenses. See the upstream .NET Runtime third-party notices at https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT.

---

## Dynamically Loaded Linux System Libraries

The Linux host (`EscMark.Linux`) does not bundle the native libraries below; it loads the user's installed system shared libraries at runtime via P/Invoke (`[LibraryImport]`).

### SDL2

- **Library:** `libSDL2-2.0.so.0`
- **Project:** https://libsdl.org/
- **License:** Zlib License (`Copyright (c) 1997-2025 Sam Lantinga <slouken@libsdl.org>` and contributors)

### FreeType

- **Library:** `libfreetype.so.6`
- **Project:** https://freetype.org/
- **License:** Dual-licensed under the FreeType License (FTL) or GPL-2.0-or-later; EscMark uses FreeType under the FreeType License.
- **Credit notice (FTL):** Portions of this software are copyright (c) 1996-2025 The FreeType Project (www.freetype.org). All rights reserved.

### Fontconfig

- **Library:** `libfontconfig.so.1`
- **Project:** https://www.freedesktop.org/wiki/Software/fontconfig/
- **License:** MIT-style / HPND (`Copyright (c) 2001,2003 Keith Packard`)

---

## Trademarks

JetBrains and Rider are trademarks of JetBrains s.r.o. KDE and Konsole are trademarks of KDE e.V. Microsoft and Windows Terminal are trademarks of Microsoft Corporation. EscMark is an independent open-source project developed by LiteNova Solutions and is not affiliated with, sponsored by, or endorsed by these organizations.
