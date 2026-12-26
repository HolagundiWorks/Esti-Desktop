# 0042 Esti Takeoff is a separate app

> Replaced by [ADR 0048](0048-one-arto-app.md): the window is part of ARTO again.

Date 2026-12-23. Owner ESTI project maintainers. Accepted; its CSV contract and tools are replaced by [ADR 0043](0043-takeoff-measures-into-the-project.md). Supersedes the two ADR 0041 records (DXF takeoff in the app, and the CAD Kit tools on it).

DXF viewing and measuring move out of ESTI into **Esti Takeoff** (`src/Esti.Takeoff`), a native WinUI 3 desktop app with a CAD layout: menu bar, tool bar, layers, model view, tool properties, takeoff schedule, command line and status bar. The layout follows the drafting page of AORMS-Works; no AORMS source code is copied.

**Contract between the apps.** Esti Takeoff saves the takeoff CSV that ESTI already imports from the Esti CAD Kit (same header). ESTI reviews it and makes a new unpriced draft. The apps share no database and no screens. The drawing identity is derived from the drawing's file name, so a later revision under the same name is reviewed as a revision. Deductions are netted before saving, because the format carries positive quantities.

**Removed from ESTI.** The DXF takeoff screen and the choice of a drawing in a quantity mapper node. Drawings, evidence rows and mapper values saved by earlier versions stay in workbooks and remain readable; a mapper drawing node keeps its last value.

**Not carried over.** Adding drawing quantities straight into chosen work items of an existing estimate, with drawing evidence on each row. A takeoff now arrives as a new draft.

**Consequences.** `DxfTakeoff` stays in `Esti.Infrastructure` for the new app and for reading earlier workbooks. Esti Takeoff has its own installer (`Build-Installer.ps1 -Product Takeoff`).
