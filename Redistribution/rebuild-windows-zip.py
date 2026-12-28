"""Rebuild Diskbound-Windows-preview.zip cleanly (no .dmp/.log/.tmp, no 18 MS VC++ runtime DLLs)."""
from pathlib import Path
import hashlib
import os
import sys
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
    "SECURITY.md",
    "README.md",
    "OFFICE-STATUS.md",
    "Redistribution/Current.md",
    "Redistribution/MAGICK-RELINKING.md",
]


def app_files():
    for fp in sorted((ROOT / "app").rglob("*")):
        if "__pycache__" in fp.parts or fp.suffix.lower() in {".pyc",".pyo"} or not fp.is_file() or fp.suffix.lower() in {".dmp", ".log", ".tmp", ".part"}:
            continue
        rel = fp.relative_to(ROOT).as_posix()
        if not RUNTIME_PAT.fullmatch(rel) and fp.name != "DiskboundPreview.exe":
            yield fp, rel

def manifest():
    for path, rel in app_files():
        with path.open("rb") as stream:
            digest = hashlib.file_digest(stream, "sha256").hexdigest()
        yield f"{digest}  {rel[4:]}\n"

def main():
    index = ROOT / "installer/installed-files.sha256"
    if sys.argv[1:] == ["--manifest"]:
        index.write_text("".join(manifest()), encoding="utf-8")
        return
    if index.read_text(encoding="utf-8") != "".join(manifest()):
        raise SystemExit("App files changed. Run BuildSetup.ps1 again.")
    with zipfile.ZipFile(TMP, "w", zipfile.ZIP_DEFLATED, compresslevel=1) as z:
        for rel in TOP_FILES:
            z.write(ROOT / rel, rel)
        for fp, rel in app_files():
            z.write(fp, rel)
    with zipfile.ZipFile(TMP) as z:
        if z.testzip() is not None or any(RUNTIME_PAT.fullmatch(n) for n in z.namelist()):
            raise SystemExit("Invalid Windows archive")
    os.replace(TMP, DEST)
    print("Verified", DEST)

if __name__ == "__main__":
    main()
