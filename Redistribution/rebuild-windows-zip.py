"""Rebuild Diskbound-Windows-preview.zip cleanly (no .dmp/.log/.tmp, no 18 MS VC++ runtime DLLs)."""
from pathlib import Path
import hashlib
import os
import re
import zipfile

ROOT = Path(__file__).resolve().parent.parent
DEST = ROOT / "Diskbound-Windows-preview.zip"
TMP = DEST.with_suffix(".staging.zip")
RUNTIME_PAT = re.compile(r"^app/(office/program|qpdf)/(vcruntime|msvcp|vccorlib|concrt)140[^/]*\.dll$", re.I)
TOP_FILES = [
    "DiskboundSetup.exe",
    "Install.cmd",
    "Install.ps1",
    "LICENSE",
    "README.md",
    "OFFICE-STATUS.md",
    "Redistribution/Current.md",
    "Redistribution/MAGICK-RELINKING.md",
]


def main() -> None:
    count = 0
    skipped_runtime = 0
    skipped_diag = 0
    with zipfile.ZipFile(TMP, "w", zipfile.ZIP_DEFLATED, compresslevel=1) as z:
        for rel in TOP_FILES:
            fp = ROOT / rel
            if fp.is_file():
                z.write(fp, rel)
                count += 1
        app_dir = ROOT / "app"
        for fp in sorted(app_dir.rglob("*")):
            if not fp.is_file():
                continue
            rel = fp.relative_to(ROOT).as_posix()
            if fp.suffix.lower() in {".dmp", ".log", ".tmp"}:
                skipped_diag += 1
                continue
            if RUNTIME_PAT.fullmatch(rel):
                skipped_runtime += 1
                continue
            z.write(fp, rel)
            count += 1

    with zipfile.ZipFile(TMP) as z:
        assert z.testzip() is None, "ZIP integrity check failed"
        bad_rt = [n for n in z.namelist() if RUNTIME_PAT.fullmatch(n)]
        bad_dmp = [n for n in z.namelist() if n.lower().endswith(".dmp")]
        assert not bad_rt, f"MS runtime DLLs leaked: {bad_rt}"
        assert not bad_dmp, f"Crash dumps leaked: {bad_dmp}"

    os.replace(TMP, DEST)
    with DEST.open("rb") as f:
        sha = hashlib.file_digest(f, "sha256").hexdigest().upper()
    print(f"Rebuilt {DEST.name}: {count} entries, {DEST.stat().st_size/(1024*1024):.1f} MB")
    print(f"Skipped: {skipped_runtime} MS VC++ runtime DLLs, {skipped_diag} diagnostic files")
    print(f"SHA-256: {sha}")


if __name__ == "__main__":
    main()
