# Security Policy

## Supported Versions

Security fixes are applied to the latest minor release on the `main` branch.

| Version | Supported |
| --- | --- |
| `0.1.x` | Yes |

## Reporting a Vulnerability

Do not open a public GitHub issue for security vulnerabilities.

Instead, report vulnerabilities privately through [GitHub Security Advisories](https://github.com/Litenova-Solutions/EscMark/security/advisories/new) on this repository. Include a clear description of the issue, reproduction steps, and affected EscMark version and operating system.

We aim to acknowledge reports within 3 business days and coordinate a fix and disclosure timeline once confirmed.

## Security Design Notes

- All mutating workspace file operations (create, rename, move, delete) verify canonical path containment inside the active workspace root.
- Local image decoding enforces explicit file-size and decoded-dimension limits before allocating pixel buffers.
- Remote image URLs are not fetched automatically by default.
