# Diskbound Workspace • Windows redistribution audit (historical baseline)

> **Superseded:** This is the earlier baseline audit recorded before the MIT license, minimal FFmpeg build, VLC plugin pruning, VC++ runtime check, and full corresponding-source archive were completed. See `Current.md` for the current `v0.1.0` status.

**Hold both ZIPs from public distribution.** This technical review assumes a free public Windows download. Distribution territories, distributor license agreements and private supplier materials were unavailable. Legal clearance remains open.

| Artifact | Entries | SHA-256 |
|---|---:|---|
| Diskbound-Windows-preview.zip | 19,802 | C37B15A971E7D7DC91B0352ECDA848D507B6516E30D5C91D88A4E4AB0C0A5AB0 |
| Diskbound - Complete backup.zip | 19,848 | 18B10456CAC8815F7DE5F801D82FCC9057474FE21F46F48690AF8033A27A9DE1 |

Inventory.csv lists each path, size and digest for both ZIPs. All Windows entries also appear identically in the backup. The backup adds 46 project files and carries the same binary redistribution issues. Five crash dumps were removed from each ZIP. Every retained entry matched its previous SHA-256. Local app/office/program still contains diagnostic files. Exclude dumps, logs, caches and profiles from future builds. Treat earlier copies as private.

All eight addresses in app/licenses/Sources.txt returned HTTP 200 to redirect-following HEAD requests. Availability alone does not establish that someone can reproduce each distributed binary.

## Priority findings

1. **FFmpeg 9.0.2 essentials** • The binary hash matches ffmpeg/NOTICE.txt. BUILD.txt identifies a static GPLv3 build with libx264, libx265, libxvid, librubberband and other components. The upstream FFmpeg tarball omits required external build inputs. Obtain exact covered dependency sources, patches and build and installation scripts. Provide equivalent access beside the binary at no extra charge, including clear directions and continued availability for externally hosted sources. A reproducible build from pinned inputs is an alternative. [GPLv3 §§1 and 6](https://www.gnu.org/licenses/gpl-3.0.html#section6) · [Build provider](https://www.gyan.dev/ffmpeg/builds/)
2. **VideoLAN 3.0.24** • Both core DLLs and all 289 plugins matched cached NuGet files. GPLv2 and LGPLv2.1 texts are present. Identify module licenses and contributed libraries, including libx26410b_plugin.dll. Verify Windows patches and build scripts. Provide complete corresponding source alongside applicable GPLv2 downloads. Preserve library replacement and modification/debugging rights under applicable LGPL terms. Assess plugin loading and linking before selecting release terms. [GPLv2 §3](https://www.gnu.org/licenses/old-licenses/gpl-2.0.html#section3) · [LGPLv2.1 §§4–6](https://www.gnu.org/licenses/old-licenses/lgpl-2.1.html)
3. **Microsoft Visual C++ runtimes** • Ten runtime DLLs appear under office/program and eight under qpdf. The Office files came from the installer System64 payload. Document the distributor's applicable grant and verify every file against the relevant redistribution list. If rights cannot be established, evaluate a separately installed Microsoft prerequisite and retest on clean Windows. [Microsoft redistribution terms](https://learn.microsoft.com/en-us/cpp/windows/redistributing-visual-cpp-files?view=msvc-170)
4. **Magick.NET 15.1.2** • Magick-Notice.txt lists ImageMagick, libheif, libde265, FriBidi, glib, gdk-pixbuf, liblqr and other components. Map these to the compiled Q8 DLL and selected licenses. Obtain required sources, patches and relinkable material for applicable LGPL dependencies. Replacing the outer DLL alone cannot establish relinkability of internal libraries. [LGPLv3 §4](https://www.gnu.org/licenses/lgpl-3.0.html) · [Magick.NET](https://github.com/dlemstra/Magick.NET/tree/6ae4bd45160b9de0b6e16f7f7a30602ab452b817)

## Other components and remaining checks

- **LibreOffice 26.8.3.1** • 19,454 entries. The source URL matches build ID 861effc5289d539f15c4c18d1ba8579ffd78728b. Preserve license.txt, LICENSE.html, NOTICE, CREDITS.fodt and the source directions. Reconcile 127 font entries, dictionaries, Python, extensions and native libraries with the release's separate sources and notices. The core archive alone leaves these checks open. [Official licensing](https://www.libreoffice.org/licenses/) · [MPL 2.0 §3](https://www.mozilla.org/en-US/MPL/2.0/)
- **PDFium 161.0.8218** • Binary matched the cached package. Preserve the wrapper MIT license at app/LICENSE, PDFium BSD notice and dependency notices. Verify the exact upstream revision and enabled libraries against the package build. The listed Chromium reference is a branch.
- **qpdf 12.4.4** • Executable and DLLs matched the cached package. Apache license and NOTICE present. Verify compression, image and cryptography notices for the specific Windows binary. See the Microsoft finding above.
- **resvg 0.51.0** • Executable matched the cached release. MIT and Apache texts present. Obtain the active Rust dependency list and reconcile credits with the build. [MIT](https://opensource.org/license/mit) · [Apache 2.0 §4](https://www.apache.org/licenses/LICENSE-2.0)
- **Diskbound** • Neither ZIP contains a project-level license. The app/LICENSE file covers the PDFium packager. Choose terms for original code before an open-source release. Confirm the origin and publication rights for brand artwork and test media before sharing source.
- **Codecs** • Patent exposure for H.264, HEVC and AAC depends on distribution territories and use. Review separately before launch. [FFmpeg legal information](https://ffmpeg.org/legal.html)

Keep exact source and build manifests alongside release records, verify access from the public download page and repeat the inventory after changes. Source rebuilds, clean Windows testing, third-party license grants and jurisdiction-specific patent review remain open.
