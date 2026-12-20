# Release sign-off checklist

Items that need a person, a certificate or a decision. Code cannot close them. Record the date, build and result beside each item, and copy confirmed evidence into [Final release qualification](FINAL_RELEASE_QUALIFICATION.md) and the [roadmap](../roadmap.md).

Use a synthetic project. Keep client data and real rates out of notes and screenshots.

## 1. Signing

- [ ] Choose a code-signing identity (certificate with a private key, or a managed signing service) and record the decision in the [decision register](../decisions/README.md).
- [ ] Sign the app executable, installer and uninstaller. Include a timestamp.
- [ ] `Get-AuthenticodeSignature` returns `Valid` for all three files.
- [ ] Install on a clean Windows 11 x64 account. SmartScreen and the publisher name look correct.
- [ ] Recompute and publish SHA-256 for the signed installer and portable archive.
- [ ] Add the missing `LegalCopyright` version-resource key to the installer script.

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
- [ ] Light, Dark and High Contrast (Aquatic, Desert, Dusk, Night sky): every screen listed in the [accessibility audit](../accessibility-audit.md).
- [ ] Narrow window (about 800 px) uses the 4-column layout.
- [ ] Rupee symbol (₹) renders in the UI and Excel summary. (PDF rendering of ₹ was checked on a rendered page.)

## 5. Accessible exports

- [ ] The PDF report has structural tags and reading order. (The document title is already embedded; SkiaSharp has no tag tree, so tagging needs a dependency decision.) If tagging is not feasible, record the decision and offer an accessible alternative (Excel or CSV).
- [ ] Check with a PDF accessibility checker and with Narrator or Adobe Reader read-aloud.
- [ ] Excel export has header rows and sheet names that make sense to a screen reader.

## 6. Redistribution and rights

- [ ] Approve the Windows App SDK 2.7.0 self-contained payload terms for the installer.
- [ ] Review native component notices (SQLite, SkiaSharp, PDFium via PDFtoImage, HarfBuzz) and include them in the notices file.
- [ ] Confirm the licence for each NuGet dependency in the SBOM. PDFtoImage, PdfPig and SkiaSharp are now referenced from the infrastructure project.
- [ ] Decide rights for the optional source catalogue and the CAD assets. Record who may redistribute them.
- [ ] Confirm the installer still passes install, upgrade, repair, uninstall and rollback with the approved synthetic workbook.

## 7. Open follow-ups (not blockers unless you decide so)

- [ ] Zoning reference lacks Kalaburagi and Karnataka General; BBMP ground coverage and building line are not encoded; Hospet solar Table 14 is missing.
- [ ] Run `Test-WinUIWorkspace.ps1` against a publish output.
- [ ] Decide whether to add a coverage tool (needs a decision-register entry).
- [ ] Check "Calculate all" with a real mouse click.
- [ ] Drawing takeoff: exercise PDF calibration and tracing with a real drawing, and confirm the linked row after saving and reopening.

## Sign-off

| Area | Reviewer | Date | Build | Result |
| --- | --- | --- | --- | --- |
| Signing | | | | |
| Keyboard | | | | |
| Narrator | | | | |
| Scaling and contrast | | | | |
| Exports | | | | |
| Redistribution | | | | |
