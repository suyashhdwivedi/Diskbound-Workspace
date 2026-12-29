# Security Policy

## Security notes
Diskbound Workspace `v0.1.2` processes files locally on Windows 10/11 x64:
- Open only files you trust. The bundled document renderer (LibreOffice, macros disabled) is not a security sandbox.
- Both `Diskbound-Setup.exe` and `Diskbound.exe` are currently unsigned; verify SHA-256 checksums against `SHA256SUMS.txt` on the GitHub Release page.
- A matching hash alone cannot establish publisher identity. Keep Windows protections on.
- Installers before 0.1.1 could delete an entire custom install directory during uninstall. Move personal files out before using the old uninstaller. Version 0.1.1 limits removal to files matching its embedded inventory.
- Clearing history does not erase Office recovery copies. Review them separately in Settings.
- Archive extraction (`ZIP` / `CBZ`) blocks path traversal (`../`) and caps extraction size.
- XML parsing in `Office`, `TextDesk`, `BookDesk`, and `Modern` disables DTD processing and external entity resolution.
- PDF redaction (`Redact area`) rasterizes the affected page to remove original text under the selected area; inspect exported copies carefully before sharing.

- ImageMagick has limits for memory, disk, dimensions, sequence length and profile size. GIF animation input requires an explicit GIF header and is limited to 128 MiB.
- SVG previews reject drawings deeper than 128 levels or over 100,000 elements. Office conversion checks the size before copying. Legacy binary document header checks cannot validate internal structures.
- Review the exported PDF for identifying information on other pages, in annotations and in metadata. The original and older exports remain on disk.

## Handling files in 0.1.2

- Setup checks the staged files against the embedded SHA-256 list before activation. Use a dedicated local directory. An upgrade keeps the previous folder beside the current installation with a .previous- suffix. Review the old folder for personal files before removing it. Avoid running its old uninstaller.
- ZIP extraction checks the selected paths and conflict decisions before writing. It stages contents before replacing files and attempts rollback on errors. If recovery fails, check the destination for .diskbound-*.tmp.bak copies. Keep backups before replacing files.
- Image checks include a 64 megapixel limit per frame and a 32,768 pixel side limit. PDF input is limited to 256 MiB. Documents with excessive expansion, macros or linked resources can be rejected by the Office package checks. Older binary formats do not receive all these checks.
- Diskbound applies Windows job limits to preview, export and conversion workers. These limits bound time and memory. Workers still run under the current user's account. Some parsers and media playback run in the main application.
- Image and PDF previews use one file per worker. Diskbound may keep a spare process ready for up to two minutes. A memory-only cache holds up to 12 previews with an 80 MiB pixel budget for open tabs. Switching tabs checks the page edits, file length and modification time. Closing a tab drops its entries. Reopen a file if an external editor replaced it without changing its size or timestamp.
- The website demo reads file names and sizes locally. Its deployment archive includes only approved static assets and a browser security policy. Verify the headers on the production site after deploying.

## Reporting a vulnerability
Please report security issues privately through **GitHub Security Advisories** (`Security` tab → `Report a vulnerability`) rather than opening a public issue. Include:
- Affected version / SHA-256
- Minimal reproduction steps (no sensitive personal files)
- Expected vs. actual behavior
