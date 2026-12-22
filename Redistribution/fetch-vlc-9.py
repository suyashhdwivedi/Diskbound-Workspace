"""Fetch and SHA-512 verify the 9 remaining shipped LibVLC 3.0.24 contrib archives."""
from pathlib import Path
import csv
import hashlib
import sys
import urllib.request

ROOT = Path(__file__).resolve().parent
CSV_PATH = ROOT / "VLC-dependencies.csv"
OUT_DIR = ROOT / "Upstream" / "vlc-contrib"

SHIPPED_MISSING = {
    "aom",
    "libarchive",
    "dav1d",
    "fluid",
    "gme",
    "zvbi",
    "vpl",
    "harfbuzz",
    "mysofa",
}

CANDIDATES = {
    "libaom-3.15.0.tar.gz": [
        "https://download.videolan.org/pub/videolan/contrib/aom/libaom-3.15.0.tar.gz",
        "https://storage.googleapis.com/aom-releases/libaom-3.15.0.tar.gz",
    ],
    "libarchive-3.8.9.tar.xz": [
        "https://download.videolan.org/pub/videolan/contrib/libarchive/libarchive-3.8.9.tar.xz",
        "https://www.libarchive.org/downloads/libarchive-3.8.9.tar.xz",
    ],
    "dav1d-1.5.4.tar.xz": [
        "https://download.videolan.org/pub/videolan/contrib/dav1d/dav1d-1.5.4.tar.xz",
        "https://downloads.videolan.org/pub/videolan/dav1d/1.5.4/dav1d-1.5.4.tar.xz",
    ],
    "fluidsynth-2.1.8.tar.gz": [
        "https://download.videolan.org/pub/videolan/contrib/fluid/fluidsynth-2.1.8.tar.gz",
        "https://github.com/FluidSynth/fluidsynth/archive/refs/tags/v2.1.8.tar.gz",
    ],
    "game-music-emu-0.6.5.tar.gz": [
        "https://download.videolan.org/pub/videolan/contrib/gme/game-music-emu-0.6.5.tar.gz",
        "https://github.com/libgme/game-music-emu/archive/refs/tags/0.6.5.tar.gz",
    ],
    "zvbi-0.2.45.tar.gz": [
        "https://download.videolan.org/pub/videolan/contrib/zvbi/zvbi-0.2.45.tar.gz",
        "https://github.com/zapping-vbi/zvbi/archive/refs/tags/v0.2.45.tar.gz",
    ],
    "libvpl-2.13.0.tar.gz": [
        "https://download.videolan.org/pub/videolan/contrib/vpl/libvpl-2.13.0.tar.gz",
        "https://github.com/intel/libvpl/archive/refs/tags/v2.13.0.tar.gz",
    ],
    "harfbuzz-14.2.1.tar.xz": [
        "https://download.videolan.org/pub/videolan/contrib/harfbuzz/harfbuzz-14.2.1.tar.xz",
        "https://github.com/harfbuzz/harfbuzz/releases/download/14.2.1/harfbuzz-14.2.1.tar.xz",
    ],
    "libmysofa-1.2.1.tar.gz": [
        "https://download.videolan.org/pub/videolan/contrib/mysofa/libmysofa-1.2.1.tar.gz",
        "https://github.com/hoene/libmysofa/archive/refs/tags/v1.2.1.tar.gz",
    ],
}


def sha512_file(path: Path) -> str:
    h = hashlib.sha512()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest().lower()


def main() -> int:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    with CSV_PATH.open(encoding="utf-8-sig", newline="") as f:
        rows = list(csv.DictReader(f))

    targets = [r for r in rows if r["Package"] in SHIPPED_MISSING and r["Status"] != "verified"]
    print(f"Checking {len(targets)} shipped LibVLC contrib archives...")

    verified = 0
    for row in targets:
        name = row["Name"]
        expected = row["SHA512"].strip().lower()
        dest = OUT_DIR / name

        if dest.exists() and sha512_file(dest) == expected:
            print(f"[OK] {name} (already verified)")
            row["Status"] = "verified"
            verified += 1
            continue

        ok = False
        for url in CANDIDATES.get(name, []):
            tmp = dest.with_suffix(dest.suffix + ".tmp")
            try:
                print(f"[GET] {name} <- {url}")
                req = urllib.request.Request(url, headers={"User-Agent": "Diskbound-Source-Fetcher/1.0"})
                with urllib.request.urlopen(req, timeout=60) as resp, tmp.open("wb") as out:
                    while chunk := resp.read(1 << 16):
                        out.write(chunk)
                actual = sha512_file(tmp)
                if actual == expected:
                    tmp.replace(dest)
                    print(f"[OK] {name} (SHA-512 verified)")
                    row["Status"] = "verified"
                    verified += 1
                    ok = True
                    break
                print(f"[MISMATCH] {name} from {url} (got {actual[:16]}...)")
                tmp.unlink(missing_ok=True)
            except Exception as exc:
                print(f"[FAIL] {name} from {url}: {exc}")
                tmp.unlink(missing_ok=True)
        if not ok:
            print(f"[MISSING] {name}")

    with CSV_PATH.open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=["Name", "Package", "SHA512", "Status"])
        writer.writeheader()
        writer.writerows(rows)

    print(f"Done: {verified}/{len(targets)} verified.")
    return 0 if verified == len(targets) else 1


if __name__ == "__main__":
    sys.exit(main())
