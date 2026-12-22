# Magick.NET 15.1.2 — Source & Relinking Notice (Diskbound Workspace)

Diskbound Workspace loads `Magick.NET-Q8-x64.dll` and `Magick.Native-Q8-x64.dll` dynamically from `app/` as separate library files.

- **Wrapper version**: Magick.NET `15.1.2` (Apache License 2.0)
- **Wrapper commit**: `https://github.com/dlemstra/Magick.NET/tree/6ae4bd45160b9de0b6e16f7f7a30602ab452b817`
- **ImageMagick version**: `7.1.2-37` (`7f2697b5372ddd9ee47a8ee9ddedfa996090b07f`)
- **Full third-party notices**: `app/licenses/Magick-Notice.txt` and `app/licenses/Magick-Copyright.txt`
- **Archived delegate sources**: All **38/38** pinned source tarballs listed in `Redistribution/Magick-sources.csv` are included under `Redistribution/Upstream/Magick-*.tar.gz` (and inside `Redistribution/Diskbound-third-party-sources.zip`).

## Modifying or replacing the native library (LGPLv3 §4)

Because Diskbound loads `Magick.Native-Q8-x64.dll` dynamically from `app/` (no static linking into `Diskbound.exe`):

1. Obtain the Magick.NET build tree at commit `6ae4bd45160b9de0b6e16f7f7a30602ab452b817`.
2. Replace any delegate source tree with the pinned commit listed in `Redistribution/Magick-sources.csv` (or your modified version).
3. Rebuild `Magick.Native-Q8-x64.dll` using the upstream Magick.NET native build scripts (`build/windows/build.Native.ps1`).
4. Replace `app/Magick.Native-Q8-x64.dll` alongside `Diskbound.exe` with the rebuilt binary. Diskbound requires no recompilation for ABI-compatible replacements.

## Key delegate licenses covered in `Magick-Notice.txt`

- **LGPL-licensed delegates** (source archived in `Upstream/`): `libheif`, `libde265`, `fribidi`, `glib`, `gdk-pixbuf`, `liblqr`, `pango`, `cairo`, `libcroco`, `librsvg`, `pixman` (MIT), `libraqm` (MIT).
- **Permissive/BSD/Apache/MIT delegates** (source archived in `Upstream/`): `ImageMagick`, `aom`, `brotli`, `bzip2`, `openexr`, `imath`, `libffi`, `fontconfig`, `freetype`, `harfbuzz`, `highway`, `libjpeg-turbo`, `libjxl`, `lcms2`, `lzma`, `openh264`, `openjpeg`, `openjph`, `libpng`, `libraw`, `libtiff`, `libwebp`, `libxml2`, `libzip`, `zlib`, `zstd`.
