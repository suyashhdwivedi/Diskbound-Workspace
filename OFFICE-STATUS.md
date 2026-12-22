# Diskbound Office feature map

Print layout uses a separate bundled LibreOffice process to render saved Office files. The PDF tab supports search, page navigation and export. The editable canvas remains an approximation. RTF, legacy Office and OpenDocument files use a read-only layout path. Check fonts, pagination and formulas in representative files before replacing originals.

Use Home or Ctrl+N to create local DOCX, XLSX and widescreen PPTX files. Each row describes the current boundary and the next compatibility check.

| Area | Current behavior | Remaining work and acceptance check |
| --- | --- | --- |
| Word editing | Continuous page, rich text, superscript, subscript, spacing, indentation, basic styles, alignment, undo and redo | Round-trip mixed styles, lists, indents and line spacing without changing untouched paragraphs |
| Word layout | Theme-aware paper, fit, zoom, print, real `<w:br w:type="page"/>` page break insertion | Paginate using original margins, sections, columns, headers and footers |
| Word insert | Editable simple tables (`Insert → Table 3×3` + round-trip `<w:tbl>`), page breaks, today's date, inline picture previews | Insert and edit links, pictures, captions and wrapped objects while preserving relationships |
| Word review | Find across adjacent runs, match case, previous and next, replace all, word/block/char count, offline Windows spell checking toggle | Comments, revisions and comparison |
| Word references | Existing complex material can require read-only mode | Footnotes, citations, cross-references, contents and mail merge |
| Excel cells | Address navigation, sheet tabs, new sheets, edit, copy, paste, cell undo and redo, freeze columns, row/column insert & delete (formula-free sheets), full-record sort A→Z / Z→A | Merged ranges, date handling, formula-reference shifting on row/col insert, and displayed styles |
| Excel calculations | Direct formula bar entry (`=…`) with local dependency recalculation, cycle detection (`#CYCLE!`), `$A$1` absolute & cross-sheet refs, comparisons, `&` concat, `SUM`, `COUNT`, `COUNTA`, `AVERAGE`, `MIN`, `MAX`, `MEDIAN`, `PRODUCT`, `SUMSQ`, `IF`, `AND`, `OR`, `NOT`, `ABS`, `ROUND`, `SQRT`, `COUNTIF`, `SUMIF`, `VLOOKUP`, `XLOOKUP`, `IFERROR`, `LEN`, `UPPER`, `LOWER`, `TRIM`, `CONCAT` | Dynamic array formulas, XLOOKUP match modes, charts/pivot recalc |
| Excel data | Trim, change case, clear contents, full-record sort, row/col insert & delete, per-column numeric statistics, saved number formats and alignment | Auto-filter, named tables, validation, conditional rules, charts and pivot tables |
| Excel layout | Scrollable grid | Page breaks, repeat headers, print ranges and scaled page previews |
| PowerPoint structure | Slide strip, insert, duplicate, reorder, and safe delete slide (cleans XML/rels/content types) | Apply master layouts, preserve notes on duplicate and update internal links |
| PowerPoint objects | Text, rectangles, ellipses, local pictures, corner resize drag handles, `Alt`+drag move, `Ctrl`+Arrow nudge (`Shift` for fine), front, back, delete, slide backgrounds, basic `schemeClr` theme color lookup | Group transforms, connectors, charts, tables and embedded media |
| PowerPoint presentation | Notes, keyboard presentation, forward fade, wipe and push | Object animation timing, embedded audio and video, presenter display and recording |
| Common | Save, Save As, local recovery, selected compatibility warnings, extracted text export, local editable batch conversions (`DOCX ↔ ODT`, `XLSX ↔ ODS`, `PPTX ↔ ODP`, `XLSX → CSV`, `DOC/RTF/XLS/PPT → OOXML`, `PDF → DOCX / DOCX (OCR) / ODT / TXT`, layout-preserving `PDF`) | Accessibility checks, broader compatibility checks and large-file performance |
| Outside this build | No cloud AI, remote collaboration or macro execution | Keep document processing local by default |

## Verification

Run Build.ps1 followed by check.ps1 on Windows x64. The test uses synthetic Office XML fixtures, a local MP4 and generated images and PDFs. It checks saved XML, positions in the slide list, spreadsheet updates, video controls and restoration. A passing test does not establish compatibility with Microsoft Office. Check representative full documents before relying on edited copies.

Reference guides used to group feature areas include [Word](https://support.microsoft.com/en-us/word/), [Excel](https://support.microsoft.com/en-us/excel/) and [PowerPoint](https://support.microsoft.com/en-us/powerpoint/).





