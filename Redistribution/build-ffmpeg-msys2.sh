#!/usr/bin/env bash
# Reproducible minimal GPLv3 FFmpeg build for Diskbound Workspace (MSYS2 UCRT64).
# Run from an MSYS2 UCRT64 shell in the Diskbound project root:
#   bash Redistribution/build-ffmpeg-msys2.sh
#
# Enables ONLY the external codecs Diskbound actually invokes in Conversion.cs:
#   libx264 (MP4/MOV/MKV), libvpx (VP9/WebM), libopus (WebM/Opus),
#   libmp3lame (MP3), libvorbis+libogg (OGG), libdav1d (AV1 decode), zlib.
# Also includes lavfi (testsrc2/sine) so check.ps1 passes cleanly.

set -euo pipefail

ROOT="$(pwd)"
FF_VERSION="9.0.2"
FF_ARCHIVE="$ROOT/Redistribution/Upstream/FFmpeg.tar.xz"
WORK="$ROOT/vendor/ffmpeg-build"
STAGE_SRC="$ROOT/Redistribution/ffmpeg-corresponding-source"
OUT_DIR="$ROOT/app/ffmpeg"

if [[ "${MSYSTEM:-}" != "UCRT64" ]]; then
  echo "Run this script from an MSYS2 UCRT64 shell (MSYSTEM=UCRT64)." >&2
  exit 1
fi

if [[ ! -f "$FF_ARCHIVE" ]]; then
  echo "Missing $FF_ARCHIVE. Place ffmpeg-${FF_VERSION}.tar.xz there first." >&2
  exit 1
fi

mkdir -p "$WORK" "$STAGE_SRC" "$OUT_DIR"

echo "==> Installing minimal MSYS2 UCRT64 build dependencies..."
pacman -S --needed --noconfirm \
  mingw-w64-ucrt-x86_64-gcc \
  mingw-w64-ucrt-x86_64-make \
  mingw-w64-ucrt-x86_64-pkgconf \
  mingw-w64-ucrt-x86_64-nasm \
  mingw-w64-ucrt-x86_64-x264 \
  mingw-w64-ucrt-x86_64-libvpx \
  mingw-w64-ucrt-x86_64-opus \
  mingw-w64-ucrt-x86_64-lame \
  mingw-w64-ucrt-x86_64-libvorbis \
  mingw-w64-ucrt-x86_64-libogg \
  mingw-w64-ucrt-x86_64-dav1d \
  mingw-w64-ucrt-x86_64-zlib

echo "==> Recording exact installed package versions..."
pacman -Q \
  mingw-w64-ucrt-x86_64-gcc \
  mingw-w64-ucrt-x86_64-x264 \
  mingw-w64-ucrt-x86_64-libvpx \
  mingw-w64-ucrt-x86_64-opus \
  mingw-w64-ucrt-x86_64-lame \
  mingw-w64-ucrt-x86_64-libvorbis \
  mingw-w64-ucrt-x86_64-libogg \
  mingw-w64-ucrt-x86_64-dav1d \
  mingw-w64-ucrt-x86_64-mpg123 \
  mingw-w64-ucrt-x86_64-zlib \
  > "$STAGE_SRC/msys2-packages.txt"

echo "==> Staging FFmpeg tarball and this build script..."
cp -f "$FF_ARCHIVE" "$STAGE_SRC/ffmpeg-${FF_VERSION}.tar.xz"
cp -f "$0" "$STAGE_SRC/build-ffmpeg-msys2.sh"

echo "==> Extracting FFmpeg..."
rm -rf "$WORK/src"
mkdir -p "$WORK/src"
tar -xf "$FF_ARCHIVE" -C "$WORK/src" --strip-components=1

cd "$WORK/src"
echo "==> Configuring minimal static GPLv3 FFmpeg..."
./configure \
  --prefix="$WORK/install" \
  --enable-gpl \
  --enable-version3 \
  --enable-static \
  --disable-shared \
  --disable-autodetect \
  --disable-network \
  --disable-doc \
  --disable-debug \
  --disable-ffplay \
  --disable-ffprobe \
  --pkg-config-flags="--static" \
  --extra-ldflags="-static -static-libgcc -static-libstdc++" \
  --extra-libs="-lmpg123 -lshlwapi" \
  --enable-libx264 \
  --enable-libvpx \
  --enable-libopus \
  --enable-libmp3lame \
  --enable-libvorbis \
  --enable-libdav1d \
  --enable-zlib

echo "==> Building FFmpeg (using $(nproc) jobs)..."
make -j"$(nproc)"
make install

cp -f "$WORK/install/bin/ffmpeg.exe" "$OUT_DIR/ffmpeg.exe"
"$OUT_DIR/ffmpeg.exe" -version > "$OUT_DIR/BUILD.txt"
"$OUT_DIR/ffmpeg.exe" -buildconf >> "$OUT_DIR/BUILD.txt"
sha256sum "$OUT_DIR/ffmpeg.exe" > "$STAGE_SRC/ffmpeg.exe.sha256"
cp -f "$WORK/src/COPYING.GPLv3" "$OUT_DIR/COPYING.txt"

cat > "$OUT_DIR/NOTICE.txt" <<'EOF'
Diskbound runs FFmpeg as a separate local command-line program.

Executable: FFmpeg minimal static GPLv3 build (Diskbound MSYS2 UCRT64 build).
Enabled external libraries: libx264, libvpx, libopus, libmp3lame (with libmpg123), libvorbis, libogg, libdav1d, zlib.
Build configuration and version: BUILD.txt
License: GNU General Public License version 3 or later (COPYING.txt).
Corresponding source and build script: Redistribution/ffmpeg-corresponding-source/
(Collect the exact MSYS2 MINGW-packages source tarballs for the versions listed in msys2-packages.txt before public release.)
EOF

echo "==> Done. New ffmpeg.exe written to $OUT_DIR/ffmpeg.exe"
echo "==> Next: archive the exact matching source tarballs for msys2-packages.txt into $STAGE_SRC/ and run check.ps1."
