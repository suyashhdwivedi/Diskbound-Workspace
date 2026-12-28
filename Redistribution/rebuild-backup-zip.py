"""Rebuild Diskbound - Complete backup.zip cleanly (source + scripts + docs + clean app/, no .dmp or 18 MS VC++ DLLs)."""
from pathlib import Path
import hashlib
import os
import re
import zipfile

ROOT = Path(__file__).resolve().parent.parent
DEST = ROOT / "Diskbound - Complete backup.zip"
TMP = DEST.with_suffix(".staging.zip")
RUNTIME_PAT = re.compile(r"^app/(office/program|qpdf)/(vcruntime|msvcp|vccorlib|concrt)140[^/]*\.dll$", re.I)
SKIP_TOP = {"vendor", "Diskbound-Setup.exe", "Diskbound-Setup.exe.tmp", "Diskbound-website-v0.1.0.zip", "Diskbound-website-v0.1.0.tmp", "Diskbound-Windows-preview.zip", "Diskbound - Complete backup.zip", "Diskbound - Complete backup.staging.zip"}
SKIP_REDIS = {"SHA256SUMS.txt", "Diskbound-third-party-sources.tmp", "Upstream", "ffmpeg-corresponding-source", "__pycache__"}


def main() -> None:
    count = 0
    skipped_runtime = 0
    with zipfile.ZipFile(TMP, "w", zipfile.ZIP_DEFLATED, compresslevel=1) as z:
        for item in sorted(ROOT.iterdir()):
            if item.is_dir() and item.name not in {"app","src","tests","installer","Redistribution"}:
                continue
            if item.is_file() and item.name not in {"LICENSE","SHA256SUMS.txt",".gitignore","Diskbound.ico","Install.cmd","DiskboundSetup.exe"} and item.suffix.lower() not in {".cs",".md",".ps1"}:
                continue
            if item.name=="CODEX-CHAT-REFERENCE.md":
                continue
            if item.name in SKIP_TOP:
                continue
            if item.is_file():
                z.write(item, item.name)
                count += 1
            elif item.is_dir():
                for fp in sorted(item.rglob("*")):
                    if "__pycache__" in fp.parts or fp.suffix.lower() in {".pyc",".pyo"} or not fp.is_file():
                        continue
                    rel = fp.relative_to(ROOT).as_posix()
                    if item.name == "Redistribution":
                        parts = fp.relative_to(item).parts
                        if parts and parts[0] in SKIP_REDIS:
                            continue
                    if fp.suffix.lower() in {".dmp", ".log", ".tmp", ".part", ".retry"}:
                        continue
                    if rel=="app/DiskboundPreview.exe": continue
                    if RUNTIME_PAT.fullmatch(rel):
                        skipped_runtime += 1
                        continue
                    z.write(fp, rel, compress_type=zipfile.ZIP_STORED if rel.endswith(".zip") else zipfile.ZIP_DEFLATED)
                    count += 1

    with zipfile.ZipFile(TMP) as z:
        assert "Redistribution/Diskbound-third-party-sources.zip" in z.namelist() and z.testzip() is None, "Backup ZIP integrity check failed"
        assert not [n for n in z.namelist() if RUNTIME_PAT.fullmatch(n)], "MS runtime DLL leaked!"
        assert not [n for n in z.namelist() if n.lower().endswith(".dmp")], "Crash dump leaked!"

    os.replace(TMP, DEST)
    with DEST.open("rb") as f:
        sha = hashlib.file_digest(f, "sha256").hexdigest().upper()
    print(f"Rebuilt {DEST.name}: {count} entries, {DEST.stat().st_size/(1024*1024):.1f} MB")
    print(f"Skipped: {skipped_runtime} MS VC++ runtime DLLs")
    print(f"SHA-256: {sha}")


if __name__ == "__main__":
    main()
