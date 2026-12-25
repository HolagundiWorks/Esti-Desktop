# Release sign-off checklist

Items that need a person, a certificate or a decision. Code cannot close them. Record the date, build and result beside each item, and copy confirmed evidence into [Final release qualification](FINAL_RELEASE_QUALIFICATION.md) and the [roadmap](../roadmap.md).

Use a synthetic project. Keep client data and real rates out of notes and screenshots.

## 1. Signing

- [ ] Choose a code-signing identity (certificate with a private key, or a managed signing service) and record the decision in the [decision register](../decisions/README.md).
- [ ] Sign the app executable, installer and uninstaller. Include a timestamp.
- [ ] `Get-AuthenticodeSignature` returns `Valid` for all three files.
- [ ] Install on a clean Windows 11 x64 account. SmartScreen and the publisher name look correct.
- [ ] Recompute and publish SHA-256 for the signed installer and portable archive.
- [x] `LegalCopyright` version-resource key added to the installer script (2026-12-20 build; confirm it shows in the installer properties).

## 2. Keyboard-only walkthrough

Complete each route without the mouse. Focus must stay visible, order must follow the screen, and Esc and Enter must behave as the buttons say.

- [ ] Create a project, add levels, elements and a specification.
- [ ] Create an estimate, enter measurement rows (Tab between cells, Ctrl+D fill-down, Paste rows), add and apply an assembly.
- [ ] Open Drawings and takeoff: import a DXF, confirm units, select a vector path, preview, link. Note that tracing points on a PDF needs a pointer; record this as a documented exception.
- [ ] Price, approve, freeze an agreement, certify an RA bill, export.
- [ ] Resource library: publish a definition and import a SOR CSV.
- [ ] Destructive confirmations (remove assembly, discard changes) work from the keyboard.

## 3. Narrator walkthrough

- [ ] Navigation, tabs and breadcrumbs announce name, role and selection.
- [ ] Every input announces its label. Validation errors are announced.
- [ ] Tables announce row, column and header.
- [ ] Status messages (saved, linked, imported) are announced without moving focus.
- [ ] The drawing viewer has a name and the vector path list is reachable.
- [ ] Charts have a text alternative.

## 4. Display scaling, theme and contrast

- [ ] 100%, 150%, 175% and **200%** scaling: no clipped text or controls, no horizontal scrolling on forms, tables scroll inside their own area.
- [ ] Text size set to 150% in Windows accessibility settings.
- [ ] Light, also with Windows in dark mode, and High Contrast (Aquatic, Desert, Dusk, Night sky): every screen listed in the [accessibility audit](../accessibility-audit.md).
- [ ] Narrow window (about 800 px) uses the 4-column layout.
- [ ] Rupee symbol (₹) renders in the UI and Excel summary. (PDF rendering of ₹ was checked on a rendered page.)

## 5. Accessible exports

- [x] PDF reports are not tagged. Decided in [ADR 0024](../decisions/0024-tagged-pdf-output.md) (2026-12-20): keep the SkiaSharp writers and offer Excel and CSV as the accessible exports. The document title, subject and creator are embedded.
- [x] The manual says PDF reports are untagged and points to Excel and CSV.
- [x] Excel export: every sheet has a name and a complete text header row (asserted by `ExcelEstimateSheetsHaveNamesAndCompleteHeaderRows`). Confirm with a screen reader.

## 6. Redistribution and rights

- [ ] Approve the Windows App SDK 2.7.0 self-contained payload terms for the installer.
- [ ] Audit done: Native component notices (SQLite, SkiaSharp, PDFium via PDFtoImage, HarfBuzz) are listed in `THIRD-PARTY-NOTICES.md` and collected by the installer. A person must still approve them.
- [ ] Audit done: NuGet licences read from the locked graph (53 packages): 28 MIT, 10 Apache-2.0, the rest Microsoft licence files. Nothing copyleft. A person must still approve.
- [ ] Decide rights for the optional source catalogue and the CAD assets. Record who may redistribute them.
- [x] Installer lifecycle: `Test-Installer.ps1` passed install, startup, repair, uninstall, and upgrade and rollback between 1.0.2-beta.7 and 1.0.2-beta.8 with a synthetic workbook (2026-12-20, unsigned build, SBOM 45 components).

## 7. Open follow-ups (not blockers unless you decide so)

- [x] Zoning reference now covers Kalaburagi and Karnataka General (derived from the calculators). Hospet Table 14 solar is in the Hospet reference. BBMP ground coverage and building line are still not encoded: the calculator does not use them and the values must be read from the RMP 2015 regulations and its amendments, so they stay "confirm in RMP 2015".
- [x] `Test-WinUIWorkspace.ps1` passes against a self-contained publish output.
- [x] Coverage tool: [ADR 0025](../decisions/0025-test-coverage-tool.md) adopts coverlet. Baseline 91.8% lines and 75.9% branches.
- [x] "Calculate all" checked with a real mouse click in BYLO Calc (Hospet, 20 m × 15 m plot, 12 m road): FAR 1.75, 525.00 m² floor area, results and PDF export enabled.
- [x] Drawing takeoff: PDF calibration and tracing checked with a synthetic PDF, and the linked row survived closing and reopening the app (item quantity 53.38 m², amount 3,736.25).

## Sign-off

| Area | Reviewer | Date | Build | Result |
| --- | --- | --- | --- | --- |
| Signing | | | | |
| Keyboard | | | | |
| Narrator | | | | |
| Scaling and contrast | | | | |
| Exports | | | | |
| Redistribution | | | | |
