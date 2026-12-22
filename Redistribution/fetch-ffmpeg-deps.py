"""Collect exact upstream source tarballs for Diskbound's minimal GPLv3 FFmpeg build."""
from pathlib import Path
import hashlib
import shutil
import sys
import urllib.request

ROOT = Path(__file__).resolve().parent
VLC_DIR = ROOT / "Upstream" / "vlc-contrib"
OUT_DIR = ROOT / "ffmpeg-corresponding-source" / "deps"

SOURCES = [
    ("x264-b35605a.tar.gz", [], [
        "https://code.videolan.org/videolan/x264/-/archive/b35605ace3ddf7c1a5d679f8e66538d392bc753a/x264-b35605ace3ddf7c1a5d679f8e66538d392bc753a.tar.gz",
        "https://github.com/mirror/x264/archive/b35605ace3ddf7c1a5d679f8e66538d392bc753a.tar.gz",
    ]),
    ("libvpx-1.17.0.tar.gz", [], [
        "https://github.com/webmproject/libvpx/archive/refs/tags/v1.17.0.tar.gz",
    ]),
    ("opus-1.6.1.tar.gz", [VLC_DIR / "opus-1.6.1.tar.gz"], [
        "https://downloads.xiph.org/releases/opus/opus-1.6.1.tar.gz",
        "https://github.com/xiph/opus/releases/download/v1.6.1/opus-1.6.1.tar.gz",
    ]),
    ("lame-4.0.tar.gz", [], [
        "https://downloads.sourceforge.net/project/lame/lame/4.0/lame-4.0.tar.gz",
        "https://github.com/rbrito/lame/archive/refs/tags/RELEASE__4_0.tar.gz",
    ]),
    ("libvorbis-1.3.7.tar.xz", [VLC_DIR / "libvorbis-1.3.7.tar.xz"], [
        "https://downloads.xiph.org/releases/vorbis/libvorbis-1.3.7.tar.xz",
    ]),
    ("libogg-1.3.6.tar.xz", [VLC_DIR / "libogg-1.3.6.tar.xz"], [
        "https://downloads.xiph.org/releases/ogg/libogg-1.3.6.tar.xz",
    ]),
    ("dav1d-1.5.5.tar.xz", [], [
        "https://downloads.videolan.org/pub/videolan/dav1d/1.5.5/dav1d-1.5.5.tar.xz",
        "https://code.videolan.org/videolan/dav1d/-/archive/1.5.5/dav1d-1.5.5.tar.xz",
    ]),
    ("mpg123-1.33.7.tar.bz2", [], [
        "https://www.mpg123.de/download/mpg123-1.33.7.tar.bz2",
        "https://downloads.sourceforge.net/project/mpg123/mpg123/1.33.7/mpg123-1.33.7.tar.bz2",
    ]),
    ("zlib-1.4.tar.gz", [], [
        "https://github.com/madler/zlib/releases/download/v1.4/zlib-1.4.tar.gz",
        "https://zlib.net/zlib-1.4.tar.gz",
    ]),
]


def sha256(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest().upper()


def main() -> int:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    sums = []
    ok_count = 0

    for name, local_candidates, urls in SOURCES:
        dest = OUT_DIR / name
        if dest.exists() and dest.stat().st_size > 0:
            print(f"[OK] {name} (already present)")
            sums.append(f"{sha256(dest)}  deps/{name}")
            ok_count += 1
            continue

        copied = False
        for src in local_candidates:
            if src.exists() and src.stat().st_size > 0:
                shutil.copy2(src, dest)
                print(f"[COPY] {name} <- {src.name}")
                sums.append(f"{sha256(dest)}  deps/{name}")
                ok_count += 1
                copied = True
                break
        if copied:
            continue

        got = False
        for url in urls:
            tmp = dest.with_suffix(dest.suffix + ".tmp")
            try:
                print(f"[GET] {name} <- {url}")
                req = urllib.request.Request(url, headers={"User-Agent": "Diskbound-Source-Fetcher/1.0"})
                with urllib.request.urlopen(req, timeout=60) as resp, tmp.open("wb") as out:
                    while chunk := resp.read(1 << 16):
                        out.write(chunk)
                if tmp.stat().st_size > 0:
                    tmp.replace(dest)
                    print(f"[OK] {name} ({dest.stat().st_size} bytes)")
                    sums.append(f"{sha256(dest)}  deps/{name}")
                    ok_count += 1
                    got = True
                    break
                tmp.unlink(missing_ok=True)
            except Exception as exc:
                print(f"[FAIL] {name} from {url}: {exc}")
                tmp.unlink(missing_ok=True)
        if not got:
            print(f"[MISSING] {name}")

    sums_path = OUT_DIR.parent / "deps.sha256"
    sums_path.write_text("\n".join(sums) + "\n", encoding="utf-8")
    print(f"Done: {ok_count}/{len(SOURCES)} FFmpeg dependency archives staged.")
    return 0 if ok_count == len(SOURCES) else 1


if __name__ == "__main__":
    sys.exit(main())
