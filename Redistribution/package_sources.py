from pathlib import Path
import hashlib
import os
import zipfile

root = Path(__file__).resolve().parent
up = root / "Upstream"
ff_src = root / "ffmpeg-corresponding-source"

files = sorted(
    p for p in list(up.rglob("*")) + list(ff_src.rglob("*"))
    if p.is_file() and not p.name.endswith((".part", ".tmp", ".retry"))
)
manifest = []
dest = root / "Diskbound-third-party-sources.zip"
tmp = dest.with_suffix(".tmp")

with zipfile.ZipFile(tmp, "w", zipfile.ZIP_STORED) as z:
    for p in files:
        with p.open("rb") as f:
            sha = hashlib.file_digest(f, "sha256").hexdigest().upper()
        name = p.relative_to(root).as_posix()
        manifest.append(f"{sha}  {name}")
        z.write(p, name)
    for rel in [
        "Current.md",
        "MAGICK-RELINKING.md",
        "Magick-sources.csv",
        "VLC-dependencies.csv",
        "resvg-dependencies.txt",
        "build-ffmpeg-msys2.sh",
        "fetch-vlc-9.py",
        "fetch-ffmpeg-deps.py",
        "msys_sources.py",
        "crates.py",
        "vlc.py",
    ]:
        fp = root / rel
        manifest.append(f"{hashlib.sha256(fp.read_bytes()).hexdigest().upper()}  {rel}")
        z.write(fp, rel)
    z.writestr("SHA256SUMS", "\n".join(manifest) + "\n")

with zipfile.ZipFile(tmp) as z:
    if z.testzip() or len(manifest) + 1 != len(z.namelist()):
        raise RuntimeError("Incomplete source ZIP")

os.replace(tmp, dest)
print(f"Packaged {len(files)} source files -> {dest.name} ({dest.stat().st_size / (1024*1024):.1f} MB)")
