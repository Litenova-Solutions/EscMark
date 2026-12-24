## Summary

State concisely what this pull request changes.

## Changes

-

## Verification

- [ ] `dotnet build -c Release` passes with 0 warnings and 0 errors
- [ ] Native AOT publish (`dotnet publish src/EscMark.Linux/EscMark.Linux.csproj -r linux-x64 -c Release`) succeeds
- [ ] Visual changes checked with `--dump-frame` across dark and light themes (if applicable)
