# Security Policy

## Preview notice
Diskbound Workspace is currently a **preview** release for local Windows evaluation:
- Open only files you trust. The bundled document renderer (LibreOffice, macros disabled) is not a security sandbox.
- Both `Diskbound-Setup.exe` and `Diskbound.exe` are currently unsigned; verify SHA-256 checksums against `Redistribution/SHA256SUMS.txt` on the GitHub Release page.
- Archive extraction (`ZIP` / `CBZ`) blocks path traversal (`../`) and caps extraction size.
- XML parsing in `Office`, `TextDesk`, `BookDesk`, and `Modern` disables DTD processing and external entity resolution.
- PDF redaction (`Redact area`) rasterizes the affected page to remove original text under the selected area; inspect exported copies carefully before sharing.

## Reporting a vulnerability
Please report security issues privately through **GitHub Security Advisories** (`Security` tab → `Report a vulnerability`) rather than opening a public issue. Include:
- Affected version / SHA-256
- Minimal reproduction steps (no sensitive personal files)
- Expected vs. actual behavior
