# Diskbound Workspace 0.1.2 distribution notes

Diskbound's original code is MIT licensed. Third-party licenses, patent considerations and publisher signing are independent. This inventory records packaging work and does not certify legal clearance.

| Component | Terms and evidence |
| --- | --- |
| FFmpeg 9.0.2 | Separate local executable, GPL v3 or later. See ffmpeg/BUILD.txt, COPYING.txt and NOTICE.txt. The source companion contains the build script, version list, upstream archives and MSYS2 package recipes with detached signatures under ffmpeg-corresponding-source. |
| LibreOffice 26.8.3.1 | MPL 2.0 and additional terms in office/license.txt, LICENSE.html, NOTICE and CREDITS.fodt. See the companion for core, dictionaries and help. |
| LibVLC 3.0.24 | LGPL 2.1 family and module-specific terms. See bundled notices and VLC-dependencies.csv for the upstream records. |
| PDFium 162.0.8230.0 | BSD-3-Clause with additional component notices and MIT wrapper. See PDFium-LICENSE.txt and licenses/pdfium.txt. |
| qpdf 12.4.4 | Apache-2.0 and included notices. |
| resvg 0.51.0 | Apache-2.0 OR MIT, with crate details in resvg-dependencies.txt. |
| Magick.NET 15.1.2 | Apache-2.0 wrapper. See separate ImageMagick and delegate notices, Magick-sources.csv and MAGICK-RELINKING.md. |
| Microsoft runtime | Obtain the Visual C++ x64 runtime from Microsoft. The installer checks for 14.52.37025.0 or newer. This is a configured prerequisite, not an independently determined minimum. |

Distribute Diskbound-third-party-sources.zip beside the corresponding installer. SHA256SUMS inside that archive lists each other member. Preserve notices and access to matching source for past releases. Consult licenses/Sources.txt in the installed directory for upstream links.
