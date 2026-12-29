# Diskbound Workspace v0.1.2 · Windows x64

Diskbound is a free, open-source Windows workspace for PDFs, documents, images and media. Work locally without an account, Microsoft Office or Adobe software.

[**Download for Windows x64**](https://github.com/suyashhdwivedi/Diskbound-Workspace/releases/tag/v0.1.2) · [Watch the 17-second demo](https://diskbound.pages.dev/#demo) · [Format support](#format-coverage-and-gaps) · [Security](SECURITY.md)

[![Diskbound on Windows showing a six-page portfolio reduced from 10.22 MB to 1.53 MB](Diskbound-demo.png)](https://diskbound.pages.dev/#demo)

### A 2 MB upload limit and a 10 MB portfolio

We opened a six-page image PDF, selected **Compress**, kept the defaults and saved a copy. The file went from **10.22 MB to 1.53 MB** at 78% JPEG quality and a 1920 px longest edge. All six pages stayed in the copy.

Results vary. Compression turns pages into images, so keep the original for interactive forms, signatures, links and selectable text. OCR can add a searchable text layer.

### Install and verify

This preview is unsigned. Check the installer against SHA256SUMS.txt before opening it. A digest cannot verify the publisher. Keep Windows protections enabled.

Run `Diskbound-Setup.exe` from the [Releases page](https://github.com/suyashhdwivedi/Diskbound-Workspace/releases) to install Diskbound Workspace (no ZIP extraction, console window, or admin password needed). The installer checks the Microsoft Visual C++ x64 runtime (`14.52.37025.0+`), installs into your local Programs folder, creates Start menu and Desktop shortcuts, and registers an uninstaller in Settings → Apps. It removes matching installed files and leaves modified files and DiskboundUninstall.exe in place. For source or portable builds, keep all `app/` files and subfolders together and launch `app/Diskbound.exe` directly (`Install.cmd` remains available as an optional script installer). Requires Windows 10/11 x64 and .NET Framework 4.8.

### First steps

Diskbound starts maximized within the monitor work area. Use the restore button for a floating window. The plus beside the tabs opens files (Ctrl+O). Right-click it, press Ctrl+N or choose a new document, workbook or presentation from Home. Choose an unused local filename. Ctrl+S saves to the current file. The arrow beside Save opens Save As. The built-in editors and PDF tools work without Microsoft Office or Adobe software.

Click the logo in the title bar to return home without closing your tabs. Ctrl+Tab and Ctrl+Shift+Tab cycle through open files. The local recent list records up to 16 file paths in %LOCALAPPDATA%/Diskbound/recent.txt. Pin up to eight. Clear history removes the list, including pins, without changing your files. Turning off history in Settings also clears it. Office recovery is separate. Use Settings → Review recovery copies to review and discard closed drafts. Settings can disable motion effects.

The page panel starts closed. Press F4 or use the top-left button to toggle it. Ctrl+F opens search, Enter finds the next matching page, and Escape hides the panel. Page Up and Page Down work while the panel is hidden.

Read text runs Windows OCR locally on the selected image or page. Find, Copy text and Export text (.txt) use OCR for scans and edited pages. Install a matching Windows OCR language for best results. Review the output for recognition errors. Export → Searchable PDF creates a flattened copy with a Windows OCR text layer for Western European text. Check recognition before relying on results.

Each tab has a close button. Use the sun or moon to switch modes and the gear to choose Cinder, Cobalt, Amber, Rose or Graphite. Animation respects Windows motion settings. Preferences are stored in the local Diskbound settings folder.

Compress saves a JPEG for one image or a raster PDF for documents and multipage tabs. Choose quality and maximum edge length. PDF compression loses interactive content and original text. Optional OCR adds recognized text to the copy. A copy can be larger than the original, especially for vector documents.

Open files with Ctrl+O or drag them in. Each file opens in a tab. Use Edit to reveal tools on photos. PDFs open with their tools visible. Drag rectangles to crop or highlight. Draw / sign adds one freehand stroke at a time. Enter text in the toolbar and click Place text, then click the page. Ctrl+wheel zooms, F11 switches full screen, Ctrl+P prints the current preview and Ctrl+W closes the tab.

Use Add pages to append photos or PDF pages in one tab. Move pages with the arrows below the page list. Export saves the current tab to PDF, extracts a page, or saves the current page to PNG, JPEG, TIFF or BMP. The More menu combines all tabs in tab order and extracts original PDF text. Choose Play GIF to animate an unedited GIF. TIFF pages have separate navigation and edits. Image export produces a still frame. Adjust lets you change brightness, saturation, contrast, sharpness, blur and size.

Plain PDF page copies and rotations retain page content. Document-level features such as forms, bookmarks and signatures may be lost. Drawing, highlighting, cropping, text placement and image effects flatten affected pages to JPEG on PDF export. Search, copy and text export use embedded text or local recognition of the rendered page. Only the dedicated Redact area tool removes pixels inside the selected rectangle. Handwritten marks are visual only. Password-protected files needing a password are unsupported. Changes stay in memory until export. Only open trusted files.

Files are processed locally. No account, uploads or online services are needed. The app uses temporary files beside the output during export. PDFium x64 from bblanchon/pdfium-binaries chromium/8230 (162.0.8230.0, non-V8) is bundled with its notices. See app/LICENSE, app/PDFium-LICENSE.txt and app/licenses.

For a source build, run ./Build.ps1 in Windows PowerShell from the source root. The WPF layout is embedded during compilation. The included check.ps1 uses synthetic files to test the desktop and export workflows.




## All tools

Use All tools to build a PDF from selected files, merge tabs, edit and rearrange pages, or recognize scanned pages. Scan & OCR uses imported files. For a comment or signature request, place the note or signer line, export and deliver the copy manually. These are visible flattened marks. Electronic delivery, signer authentication, tracking and digital certificates are outside this release.

Use Redact area and drag a rectangle covering all sensitive pixels. Export a fresh PDF and inspect it. The edited page is rebuilt from pixels without its original text. Check other pages, duplicate copies, metadata and attachments separately. Protect PDF takes an unedited PDF and writes an AES-256 copy through qpdf. Reopen a newly exported PDF first if you made changes. A password-capable reader is needed to open the protected copy.

DOCX, XLSX and PPTX open in separate native editing views. The ribbon chevron or Ctrl+F1 hides the command row while keeping Save and the section names visible. Choose a section to expand it. In image and PDF views, F11 hides the tab strip while keeping the document controls available. Click the fullscreen button again or press Escape to exit. Click the disk icon or press Ctrl+S to save the current file in place. The arrow or Ctrl+Shift+S opens Save As. Saving under another name makes that file the current document in the same tab. Diskbound writes and checks a temporary package before replacing an existing file. If the original changed outside the app, saving stops. Text export uses extracted text, including potentially hidden material. Keep a separate original of important documents since unsupported formatting may change. For accurate printing and advanced editing, File can open the original in a separately installed Microsoft desktop application, which uses its own privacy settings. Diskbound does not require that application.

- Word opens a continuous page in the current palette. Layout has indentation, spacing, strikethrough and clear formatting. Insert adds editable 3×3 tables, page breaks and today's date. Review toggles offline Windows spell checking (right-click underlined words). Home includes superscript and subscript. Select text for font, size, styling, headings or alignment. Ctrl+F or Ctrl+H opens Find. Search across formatting changes within a paragraph, match case, and jump with F3 or Shift+F3. Replace all groups up to 10,000 replacements into one undo step. Complex documents (drawings, fields, comments, footnotes) open read-only. Edits rebuild modified paragraphs/tables and may lose unsupported styling.
- Data includes trim, change case, clear contents (skipping formulas), full-record sort A→Z / Z→A, and row/column insert & delete (paused safely on sheets with formulas). Excel supports undo and redo of cell edits and pasted ranges with Ctrl+Z and Ctrl+Y while the grid has focus. History resets when you change sheets. Excel supports Ctrl+F to search within the active worksheet. Enter and Shift+Enter cycle through matching cells. Type `=formula` directly into the formula bar for local dependency recalculation with cycle detection (`#CYCLE!`), `$A$1` and cross-sheet references, plus `IF`, `AND`, `OR`, `NOT`, `ABS`, `ROUND`, `SQRT`, `SUM`, `AVERAGE`, `COUNT`, `COUNTA`, `MIN`, `MAX`, `MEDIAN`, `PRODUCT`, `SUMSQ`, `COUNTIF`, `SUMIF`, `VLOOKUP`, `XLOOKUP`, `IFERROR`, `LEN`, `UPPER`, `LOWER`, `TRIM` and `CONCAT`. Pasting text beginning with an equals sign does not execute it. The grid displays up to 512 columns and 100,000 rows per sheet. Formatting commands write to the file and may not appear in the grid.
- PowerPoint opens slide thumbnails and a canvas. Click a text box to edit. Drag the bottom-right corner handle to resize, hold Alt and drag to move, or nudge with Ctrl+Arrow (Ctrl+Shift+Arrow for fine steps). Delete slide safely removes the slide, its XML, relationships and content type. Use Arrange to resize and layer objects. Design sets the slide background, and basic theme (`schemeClr`) colors are read from `theme1.xml`. Slide show contains notes and Present. F5 starts at the current slide. Arrow keys navigate and Escape exits. Transition choices are saved to the file. Forward navigation plays basic fade, push and wipe transitions when animations are enabled. Duplicated slides omit speaker notes and comments. Imported themes, groups, placeholders and visual effects are approximate.

Always review copies in the intended reader. The test suite exercises synthetic examples, not full compatibility with every Office file. See OFFICE-STATUS.md for coverage and remaining work.

## Player

Videos open inside the workspace. Switching tabs pauses playback. Use the fixed Play/Pause button under the seek bar. Select media files together to queue them. Double-click an entry to play it. Space pauses or resumes, Left and Right seek ten seconds, E advances a frame, M toggles mute, F11 toggles fullscreen. Move the pointer to reveal playback controls. They fade out after about 2.25 seconds of inactivity. Escape restores the workspace. The queue plus appends local tracks without interrupting playback. Use the trash icon beside a track or select it and press Delete to remove it from the queue only. The speaker shows the current mute state. Audio and Subtitles select tracks. External subtitle files, playback speeds, repeat, aspect ratio and PNG snapshots are available. Only local files are intended. Streaming plugins have been omitted.

Media uses VideoLAN.LibVLC.Windows 3.0.24 (https://www.nuget.org/packages/VideoLAN.LibVLC.Windows/3.0.24). See app/licenses and https://download.videolan.org/pub/videolan/vlc/3.0.24/ for upstream files. PDF protection uses qpdf 12.4.4 from https://github.com/qpdf/qpdf/releases/tag/v12.4.4 with notices in app/qpdf. The tests directory contains synthetic fixtures for local testing.









## Local batch conversion

Select **Convert files** on Home, **Convert** on an image or media tab, or press Ctrl+Shift+C outside the Office editor. Drop files into the converter or use Add files. In a player with several tracks, Add queue includes the whole queue. Convert reads the saved source files. For unsaved image edits, use Export first.

Choose one target for the batch. Mix video and audio to extract audio, or start an image batch separately.

- Video targets are MP4, MOV, MKV and WebM. The first three encode H.264 and optional AAC, while WebM uses VP9 and optional Opus. Copy without re-encoding skips transcoding when the destination accepts the original codecs. If it fails, select Balanced. Video exports use the first video and optional first audio stream and omit subtitles, chapters and extra tracks. Re-encoding uses 8-bit 4:2:0 with stereo audio, padding odd dimensions to even numbers.
- Audio targets are MP3, M4A, WAV, FLAC, OGG, Opus and AAC. An input without audio is skipped with an error. Lossy audio presets mix to stereo.
- Image targets are PNG, JPG, WebP, AVIF, BMP, TIF and PDF. Each source produces one output using the first frame. The converter also accepts still WebP directly. Select High for lossless WebP encoding. To combine images into one PDF, use All tools.
- Document targets run locally via the Diskbound Document Engine (macros disabled, isolated temp profile) and Windows OCR: **PDF** → `DOCX`, `DOCX (OCR)`, `ODT`, `TXT`; **DOCX/ODT/DOC/RTF** → editable Word/ODT/RTF, layout-preserving `PDF`, `TXT`; **XLSX/ODS/XLS** → editable `XLSX`/`ODS`, `PDF`, `CSV`; **PPTX/ODP/PPT/PPS/PPSX** → editable `PPTX`/`ODP`, `PDF`; **ODG** → `PDF`. Always review complex layouts, columns, tables, formulas and OCR output in the copy before replacing originals.
- Compact, Balanced and High are encoding presets, with no guarantee of a smaller file. Change folder sets one destination for all outputs. By default each copy goes beside its source. Existing names get a numeric suffix. Click a saved result to locate it. Cancellation keeps completed files and removes the current temporary output.

The app launches the included local FFmpeg build for media. Keep `app/ffmpeg` with the other application files. Build and license information is in `app/ffmpeg/NOTICE.txt`. Corresponding source for bundled third-party engines is published in `Diskbound-third-party-sources.zip` on the Releases page.

## Format coverage and gaps

The 70 extensions in Open and the Windows installer include aliases. Media decoding also depends on the streams inside a file.

| Category | Opens locally | Important limitations |
| --- | --- | --- |
| Images | JPG, JPEG, PNG, BMP, GIF, TIF, TIFF, WebP, HEIC, HEIF, AVIF, SVG, PSD, ICO, DNG, CR2, NEF, ARW, ORF, RW2, JP2, QOI, TGA | Still exports include WebP and AVIF. HEIC/HEIF and camera RAW (`DNG`, `CR2`, `NEF`, `ARW`, `ORF`, `RW2`) are input only. `PSD` opens flattened. `SVG` supports a subset of self-contained shapes and text, rasterized on open. |
| Documents | PDF, DOCX, XLSX, PPTX | Save Office files in their existing format. Batch convert supports `PDF → DOCX / DOCX (OCR) / ODT / TXT`, `DOCX ↔ ODT`, `XLSX ↔ ODS`, `PPTX ↔ ODP`, `XLSX → CSV`, legacy `DOC/RTF/XLS/PPT` → editable OOXML, and layout-preserving `PDF`. Review complex layouts and OCR accuracy. See OFFICE-STATUS.md. |
| Video | MP4, MOV, MKV, WEBM, AVI, M4V, WMV, FLV, MPEG, MPG, TS | Playback, PNG snapshots, local FFmpeg clip trimming (stream copy or re-encode), conversion and audio extraction. |
| Audio | MP3, WAV, FLAC, OGG, AAC, M4A, OPUS | Playback and conversion. No waveform editor. |
| Text & data | TXT, MD, MARKDOWN, CSV, TSV, JSON, XML, LOG, SRT, VTT, ASS, SUB | Native theme-aware editor (`Ctrl+S` / `Ctrl+Shift+S`), Find & Replace, word wrap, Mono/Prose toggle, offline spelling (`TXT`/`MD`/`LOG`), Markdown preview, JSON/XML validate/format/minify, and RFC-4180 CSV/TSV table grid + cross-export. Subtitle files also load inside the player. Max 25 MB per file. |
| Archives | ZIP, CBZ | Browse, filter, extract with path and size checks and choose Keep both, Skip or Replace on conflicts and create ZIP archives via All tools using built-in .NET compression. |
| E-books | EPUB | Offline chapter reader with chapter sidebar, Prev/Next, font scaling, search and theme-aware styling. |

`RAR` and `7Z` are intentionally omitted to avoid restrictive third-party licenses and extra bundled binaries.

### Candidates for future support

- WMA, AIFF, ALAC in additional containers, M2TS, OGV and playlist files.
- Waveform editor and subtitle sync controls.
- CAD viewers (DXF, STL, OBJ, GLB) pending license review.

### Print layout

Save changes in DOCX, XLSX or PPTX, then choose Print layout to open a separate PDF snapshot. Choose Export → PDF in that tab to save it. Reopen Print layout after edits. DOC, XLS, PPT, PPS, PPSX, ODT, ODS, ODP, ODG and RTF open directly as rendered pages for viewing and PDF export. They do not have in-place editing. Text export remains a simplified extraction.

Diskbound uses bundled LibreOffice 26.8.3.1 locally with a separate temporary profile and macros disabled. Fonts, print areas, page breaks and unsupported objects can differ from Microsoft Office. Password-protected input may fail. Rendered PDFs stay in temporary storage until normal exit. A crash can leave temporary files. Only open documents you trust. This renderer is not a security sandbox.

The Windows package also includes Magick.NET Q8 x64 and resvg 0.51.0. See `app/licenses` and `app/office` for notices. Keep all application folders together.

### Office recovery and compatibility

Diskbound checks for unsaved Office edits every 30 seconds. It writes a complete local document copy under %LOCALAPPDATA%/Diskbound/Recovery. A successful save or deliberate discard removes that draft. After an interruption, choose Yes to save a recovered copy under a fresh name, No to delete the draft, or Cancel to keep it for later. Edits since the last successful snapshot can be lost. Drafts use the same protection as ordinary files in your Windows profile.

Save and Save As flag selected features that can change during editing. Review the copy before replacing an important file. Signed packages and files changed on disk are blocked. Find bundled notices and upstream source references in Settings → About → Third-party licenses.

## Redistribution

Diskbound contributors license their original code under the MIT license in LICENSE. Bundled software, fonts and other third-party materials retain their own licenses. See app/licenses and each engine's notices. `Diskbound-Setup.exe` and `Install.cmd` check for the Microsoft Visual C++ x64 runtime (`14.52.37025.0+`) supplied by Microsoft. Corresponding source for bundled GPL/LGPL/MPL engines is published in `Diskbound-third-party-sources.zip` beside the release binaries. Patent exposure for H.264, HEVC and AAC depends on jurisdiction and use.
