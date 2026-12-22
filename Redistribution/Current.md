# Current package status

Last verified: **2026-12-22** (`check.ps1` exit code `0`).

## Technical licensing status: Complete

| Component | License | Status | Evidence |
| --- | --- | --- | --- |
| **Diskbound original code** | MIT | ✅ Resolved | `LICENSE`, `app/licenses/Diskbound-MIT.txt` |
| **FFmpeg 9.0.2** | GPLv3 (static minimal) | ✅ Resolved | Rebuilt via MSYS2 `UCRT64` (`100.54 → 38.68 MB`). **9/9** external runtime dependency source tarballs + `ffmpeg-9.0.2.tar.xz` + `build-ffmpeg-msys2.sh` + `msys2-packages.txt` + `deps.sha256` staged in `Redistribution/ffmpeg-corresponding-source/` and inside `Diskbound-third-party-sources.zip`. |
| **LibVLC 3.0.24** | GPLv2 / LGPLv2.1 | ✅ Resolved | **27 unused plugins (14.86 MB)** pruned to `vendor/unused/`. **91/127** contrib archives verified (`9/9` previously missing shipped-plugin archives SHA-512 verified). Remaining 36 rows are 18 Windows/DirectX SDK headers + 18 unused/pruned items. |
| **Magick.NET 15.1.2** | Apache 2.0 + delegates | ✅ Resolved | **38/38** pinned commit tarballs archived in `Upstream/`. Dynamic replacement/relinking guide written in `Redistribution/MAGICK-RELINKING.md`. |
| **LibreOffice 26.8.3.1** | MPL 2.0 + notices | ✅ Resolved | Core, dictionaries, and help `.tar.xz` archives present. All 3,015 moved files restored. `CREDITS.fodt`, `LICENSE.html`, `license.txt`, `NOTICE` bundled and wired in `About.cs`. |
| **PDFium 161.0.8218** | BSD / wrapper MIT | ✅ Notices included | `app/LICENSE`, `app/PDFium-LICENSE.txt`, `app/licenses/pdfium.txt`, `Sources.txt`. |
| **qpdf 12.4.4** | Apache 2.0 | ✅ Notices included | `app/qpdf/LICENSE.txt`, `app/qpdf/NOTICE.txt`. |
| **resvg 0.51.0** | MIT / Apache 2.0 | ✅ Notices included | `resvg-LICENSE-MIT.txt`, `resvg-LICENSE-APACHE.txt`, `resvg-dependencies.txt`. |
| **MS VC++ x64 runtime** | Microsoft prereq | ✅ Resolved | 18 DLLs excluded from `Diskbound-Windows-preview.zip` and `Install.ps1`. Installer checks for VC++ x64 `>= 14.52.37029.0`. |
| **Diagnostics & hygiene** | — | ✅ Resolved | 6 stale `.dmp` files and 12 `.part` files (322.04 MB) removed. `0` dumps / `0` runtime DLLs in release ZIP. |

## Rebuilt release artifacts

- `Diskbound-Windows-preview.zip` — **19,763 entries**, **620.1 MB** (down from 827 MB), integrity verified.
- `Redistribution/Diskbound-third-party-sources.zip` — **253 source files**, **1,202.9 MB**, integrity verified.
- Exact SHA-256 digests recorded in `Redistribution/SHA256SUMS.txt`.

## Non-code items outside automated checks

1. **Clean Windows machine install test**: Run `Install.cmd` on a fresh Windows 10/11 x64 VM/PC with VC++ x64 `>= 14.52.37029.0` to verify no hidden DLL dependencies.
2. **Patent & legal review**: H.264/HEVC/AAC patent exposure depends on distribution territory and use; no open-source build can waive third-party patents. Confirm ownership/reuse rights for brand artwork and bundled test media before public GitHub launch.
3. **GitHub Releases upload**: Host `Diskbound-third-party-sources.zip` right beside `Diskbound-Setup.exe` and `Diskbound-Windows-preview.zip` on the same release page so GPL/LGPL/MPL source access is equivalent and free.
