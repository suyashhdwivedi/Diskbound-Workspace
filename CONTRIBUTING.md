# Contributing to Diskbound Workspace

Thank you for helping improve Diskbound Workspace!

## Build from source (Windows 10/11 x64)
Requirements:
- .NET Framework 4.8 (built into Windows 10/11)
- Local `app/` third-party runtime dependencies (installed via `Diskbound-Setup.exe` from the `v0.1.0` Release, copying the installed folder contents into `app/`)

```powershell
# Compile app/Diskbound.exe
.\Build.ps1

# Compile the native GUI installer stub (DiskboundSetup.exe)
.\BuildSetup.ps1

# Run the automated synthetic test suite
.\check.ps1
```

## Guidelines
- Keep file processing **local and offline** — no telemetry, accounts, or cloud uploads.
- Do **not** commit bundled third-party binaries (`app/`, `vendor/`, `*.exe`, `*.dll`, `*.zip`).
- Flag any new dependency and its license **before** adding it. Preserve all third-party notices under `app/licenses/`.
- Run `.\check.ps1` after code changes and note any untested scenarios in your pull request.

## License
Contributions to original Diskbound code are licensed under the **MIT License** (`LICENSE`). Third-party components retain their own licenses.
