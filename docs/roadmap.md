# ESTI development roadmap

This roadmap uses the consolidated handbook’s ordering. Phase 1 builds project and resource infrastructure, Phase 2 makes measurements usable, and Phase 3 delivers the traditional estimating workflow before drawing takeoff. Existing estimate records are part of the foundation. Each phase closes with an observable result. Dates and performance thresholds depend on implementation evidence.

## Status and next work

| Item | Status | Evidence or action |
| --- | --- | --- |
| P0.1 Repository and Windows build | Verified locally | Native .NET 10/WPF solution, lockfiles and Windows CI definition. Hosted workflow execution requires separate evidence. |
| P0.2 Documentation and decision baseline | Verified locally | Topic documentation, roadmap, agent rules and decision register. See the evidence log below. |
| P1.0 Project and estimate foundation | Verified locally | Independent workbooks, editable project metadata and estimate records, optimistic writes, backup/restore and schema 1 upgrade. |
| P1.1 Project session lifecycle | Verified locally | WPF smoke checks exercised the menu and Ctrl+W bindings, both discard choices, cancelled open, failed workbook load and closing from Estimates. The Release build and 11 integration tests passed. |
| P1.2 Preferences and recent projects | Verified locally | Recent history, locate, archive, remembering preferences and independent Save As. See [ADR 0002](decisions/0002-local-project-history.md). |
| P1.3 Workbook access and recovery | Verified locally | Concurrent editing policy, explicit read-only open, lock retry and failed-migration recovery. See [ADR 0003](decisions/0003-workbook-access.md). |
| P1.4 Resource library | Verified locally | Custom definitions, immutable versions and portable project pins. See [ADR 0004](decisions/0004-resource-library.md). |
| P1.5 SOR CSV import | Verified locally | Staged CSV mapping, diagnostics, transactional import, indexed code-prefix lookup and priced project snapshots. |
| Phase 1 | Complete locally | The offline project and SOR workflow passed the phase gate. |
| Phase 2 | Verified locally | Draft register, typed measurement templates, formulas and transactional grid edits. |
| Phases 3 and 4 | Verified locally as one milestone | Pinned and analyzed rates, local approved issues and calibrated drawing-linked quantities. See [ADR 0006](decisions/0006-pricing-issues-and-drawings.md). |
| Phases 5 and 6 | Verified locally in the release milestone | Parametric assemblies, approved issue review, tender reconciliation and exchange packages. |
| Phase 7 | Local Windows x64 release candidate | Public platform coverage, redistribution review and release sign-off remain open. |

## Phase 0 · Engineering baseline

| Item | Deliverable | Acceptance |
| --- | --- | --- |
| P0.1 | SDK and package pins, WPF solution, Windows CI and architecture baseline | Locked restore, Release build and tests on Windows |
| P0.2 | Reconcile source specs into maintained docs, decision register and agent instructions | Local links resolve, source handbook retained verbatim, and implementation status traceable to code and actual test results |

## Phase 1 · Projects, storage and resources

| Item | Deliverable and dependency | Acceptance |
| --- | --- | --- |
| P1.0 | Create, open and edit projects and estimates. Support backups and schema 1 compatibility. | Reload records, reject stale writes and duplicate destinations, restore snapshots and preserve the pre-upgrade backup. |
| **P1.1** | Add **Close project** and align new/open/close/shutdown with existing unsaved-change handling. | Closing from either tab returns home and clears active project commands and data. Users can cancel closing a draft. Failed and cancelled opens preserve the current project. Verify from keyboard and menu. |
| P1.2 | Local preferences and recent projects after D-01. Add locate missing, archive recent entries and duplication or Save As with a new project identity. | Recent list survives restart, failed opens preserve its order, archive preserves files and editing a duplicate leaves the source unchanged. |
| P1.3 | Resolve D-02 and implement selected writer, read-only and lock recovery behavior. | Exercise conflicting opens, read-only access, migration failure and snapshot recovery. |
| P1.4 | Versioned local work definitions, catalogue metadata and pinned definitions after D-01. | Editing a definition creates a new version and preserves prior pins. |
| P1.5 | SOR CSV import preview, mapping, atomic commit, diagnostic report and indexed search. Evaluate XLSX separately under D-09. | Synthetic catalogue imports, filters and pins by code. Invalid units, duplicates, locale errors and cancellation leave no partial data. |

**Gate** Create, reopen, close and back up an offline project. Publish a validated local synthetic SOR catalogue and select a pinned resource for the estimating workflow. [Product](product.md) · [Resources](resources-sor.md) · [Workbook format](workbook-format.md)

## Phase 2 · Estimate items, measurements and calculation

| Item | Deliverable and dependency | Acceptance |
| --- | --- | --- |
| P2.1 | Draft revisions, packages/chapters, item register and custom or pinned work items, including 00-Default work specifications. Migrate existing estimate records. | Old estimates open with draft state. Items remain in the correct estimate and revision. |
| P2.2 | Typed decimal quantities, precise conversions and versioned templates. Resolve unit and default policy in D-03. | Core template fixtures agree. Required blanks and incompatible units are surfaced. |
| P2.3 | Manual measurements, deductions, original inputs, notes, provenance and net quantity | Wall quantities reconcile from persisted inputs after reopen. |
| P2.4 | Bounded expressions, stable references, diagnostics and dependency order | Cycles, missing references, unit errors, overflow and divide-by-zero block issue. |
| P2.5 | Virtualized grid, dynamic columns, keyboard navigation, TSV paste/preview, fill-down and transactional undo/redo | One paste equals one command. Undo restores values and totals, and sorting preserves references. |

**Gate** Complete a manual measurement sheet from item selection through independently verified quantities. [Estimation](estimation.md) · [Desktop UX](desktop-ux.md)

## Combined milestone · Phases 3 and 4

### Phase 3 · Traditional estimation, pricing and issue

| Item | Deliverable and dependency | Acceptance |
| --- | --- | --- |
| P3.1 | Pinned rates, decimal amounts and rounding policy after D-03 | Golden totals agree after reopen. Missing and zero rates retain distinct statuses. |
| P3.2 | Component rate analysis using pinned material, labour and machinery rates, explicit output basis, ordered markups and resource statements | Verify consumption, conversions, nested cycles and adjustment duplication. Require an explicit billing basis where a rate has no source unit. |
| P3.3 | Abstract, priced/unpriced BOQ plus XLSX/PDF/CSV/JSON in tested increments. Review D-09 for each output. | Totals reconcile. Failed export preserves the previous file. Unpriced output omits rates and amounts throughout. |
| P3.4 | Local validation and approval, immutable snapshots and new draft lineage. Resolve applicable D-07 items. | Failed validation blocks approval. Library changes and write attempts leave the approved output intact. |

**Gate** Create, price, validate, approve and export a traditional offline estimate with reconciled documents. [Estimation](estimation.md) · [Verification](quality-release.md)

### Phase 4 · Drawing register and takeoff

| Item | Deliverable and dependency | Acceptance |
| --- | --- | --- |
| P4.1 | Versioned drawing register, hashes and storage/references after D-06 | Changed or missing source is identified. Portable copies preserve approved evidence. |
| P4.2 | DXF adapter and Skia viewport after D-09. Confirm units and support length, area and count. | Known layer and transform fixtures agree. Unsupported entities are flagged. |
| P4.3 | PDF renderer, region/page calibration, manual tracing and reviewed vector extraction | Known amounts agree through rotation and crop. Uncalibrated takeoff is blocked. |
| P4.4 | Linked measurements, source revision review and stale mapping | Links preserve source, geometry, scale and units. Approved evidence remains reproducible. |

**Gate** Confirm calibrated vector and raster takeoff with original evidence. [Takeoff and relationships](takeoff-relationships.md)

## Combined release milestone · Phases 5–7

### Phase 5 · Parametric quantities

| Item | Deliverable | Acceptance |
| --- | --- | --- |
| P5.1 | Typed ports, acyclic graph validation and dependency-order evaluation | Invalid edges or cycles change no published graph. |
| P5.2 | Versioned assemblies, form workflow, generated row ownership and incremental recomputation | Wall fixture reconciles. Input changes update the same rows. Removal previews the impact. |
| P5.3 | Native node editor and undo/redo using the same application commands | Form and editor produce matching results without duplicate outputs. |

**Gate** Recalculate a construction assembly and explain the generated quantities from inputs to item. [Takeoff and relationships](takeoff-relationships.md)

### Phase 6 · Advanced workflows

| Item | Deliverable and dependency | Acceptance |
| --- | --- | --- |
| P6.1 | Revision comparison, audit and advanced reports after applicable D-07 decisions | Scope, quantity and cost changes reconcile using stable lineage. |
| P6.2 | Tender comparison extension after D-10 | Frozen issue stays intact. Unmatched items are flagged and returns reconcile. |
| P6.3 | Resource/template interchange and portable projects after D-08 | Verify manifests, dependencies, rights, hashes and missing source handling. |

### Phase 7 · Release

| Item | Deliverable and dependency | Acceptance |
| --- | --- | --- |
| P7.1 | Accessibility and measured performance after D-11 | Record Windows UI Automation, keyboard and contrast results, hardware, workloads and accepted thresholds. |
| P7.2 | NSIS installer, support matrix, dependency audit, SBOM, notices and recovery guide | Offline install/start/upgrade/uninstall preserves projects. Verify exact redistribution terms. |
| P7.3 | Release review against the handbook definition of done | Reproduce a portable estimate from import to revised issue with verified calculations, recovery and outputs. |

Optional AORMS interoperability and AI-assisted workflows can be considered separately after core release. [Verification and release](quality-release.md)

## Planned CPWD-oriented workflow

Implement project profiles and estimate reporting first, followed by agreement schedules and rate analysis, work-done measurement books and reconciliation, then running account and final bills. Confirm the governing forms and contract profile against the acceptance fixture before implementation. [CPWD-oriented workflow specification](cpwd-workflow.md)

Project profiles and estimate reporting retain saved client and preparer details on approved reports. The native app now includes office directories, quarterly RateCard versions and contractor agreement schedules stored in schema 8. Work-done measurement books, reconciliation and contractor billing remain planned.

## WinUI 3 migration

| Slice | Release gate |
| --- | --- |
| Native shell and projects | Launch a single WinUI 3 window. Open, edit, create and save existing workbook formats using shared services. |
| Office and RateCard | Exercise read-only and edit states, party selectors, catalogue navigation, version creation and CSV round-trip. |
| Agreements | Reproduce per-project draft and freeze behavior and derived rate versions. |
| Estimating | Reproduce drafts, measurements, resource pins, drawings, pricing, issue/revision and exports. |
| Cutover | Verify that all screens use built-in WinUI 3 controls as defined in ADR 0009. Pass full workflow parity, the applicable WCAG 2.2 AA desktop checks in the [accessibility audit](accessibility-audit.md), and packaged and portable smoke tests before replacing the WPF distribution. |

The separate WinUI preview includes project and directory workflows, RateCard, agreements, estimate editing, measurement row entry, rate analysis, approvals and report export. Drawing takeoff, assembly editing, bulk spreadsheet-style editing, custom resource publishing, and tender comparison still require porting or parity checks. The production installer remains on WPF.

See [ADR 0009](decisions/0009-winui-desktop.md) for the scope and migration constraints.

## Evidence

| Date | Item | Evidence |
| --- | --- | --- |
| 2026-12-02 | WinUI UI audit, second pass | Source review recorded in the [accessibility audit](accessibility-audit.md#second-pass-source-audit). Fixed project shortcuts, RateCard category state, agreement override names, empty states, required-name validation and confirmations. No Windows build or UI Automation run was available; Windows verification is outstanding. |
| 2026-12-02 | WinUI workspace breadcrumbs | Locked Release build passed with zero warnings. Windows UI Automation verified navigation back through measurements, estimates, and projects, including both outcomes of the unsaved-edit prompt. |
| 2026-12-02 | WinUI RateCard table | Locked Release build passed with zero warnings. Windows UI Automation verified category-specific headers, rate sorting in both directions, paging, fixed headers during vertical scrolling, and access to the source column by scrolling horizontally. |
| 2026-12-02 | PWD RateCard and contractor revisions | Imported 1,969 local catalogue rows from the five supplied PDFs as 2026-Q1. The Release build passed with zero warnings and all 54 integration tests passed. WinUI UI Automation verified catalogue navigation and froze contractor revisions A and B, with both visible in RateCard. |
| 2026-12-02 | WinUI project party autofill | Solution Release build passed with zero warnings. All 50 catalogue-free tests passed, including persisted party snapshots. Windows UI Automation verified client and contractor autofill and replacement of details when switching clients. |
| 2026-12-02 | WinUI menu bar | Locked Release build passed with zero warnings. Windows UI Automation verified File, Office, and Resources at 430 pixels, including Alt+F, editor-aware Save validation, and the sidebar toggle and F6. |
| 2026-12-02 | WinUI shell integration | Locked Release build passed with zero warnings. UI Automation verified native caption controls, the title-bar sidebar toggle, F6 focus transfer, and all five commands at narrow width. |
| 2026-12-02 | WinUI title bar and commands | Locked Release build passed with zero warnings. Windows UI Automation verified the system caption buttons, maximize and restore, and all five equal-size commands at default and narrow widths. |
| 2026-12-02 | WinUI project commands | Locked Release build and 49 catalogue-free tests passed. Windows UI Automation verified disabled commands without an open workbook, saved a measurement through the Projects menu, and archived a recent entry while preserving its workbook. |
| 2026-12-02 | WinUI shell redesign | Locked Release build passed without warnings. Windows UI Automation verified equal command sizes at default and narrow window widths, all five commands, the empty recent-project state, and the synthetic estimating workflow through Rate analysis. |
| 2026-12-02 | WinUI missing-catalogue recovery | Locked Release build passed with zero warnings. All 49 catalogue-free tests passed. With the catalogue absent, Windows UI Automation verified the recovery message, access to saved agreement lines, and continued navigation. |
| 2026-12-02 | WinUI 3 accessibility fixes | Locked Release build passed with zero warnings. Targeted Windows UI Automation checks passed with synthetic data. The shared suite passed 49 of 52 tests, with three failures due to missing bundled catalogue files. Full desktop accessibility verification remains open. See the [accessibility audit](accessibility-audit.md). |
| 2026-12-02 | WinUI 3 accessibility source review | Verified stock control composition in the preview and recorded findings for list labels, focus, validation and layout. The Windows runtime audit remains open. See the [accessibility audit](accessibility-audit.md). |
| 2026-12-02 | WinUI 3 preview | Locked restore and Windows Release build passed with zero warnings. All 51 shared integration tests passed. The extracted self-contained ZIP passed the WinUI startup, local preferences, Company settings, RateCard and Notes smoke test. An existing synthetic workbook opened from Recent projects, Project details entered and canceled edit mode, and the frozen agreement and Estimates views opened. |
| 2026-12-02 | Native RateCard and agreement hardening | Windows Release build had zero warnings. All 51 integration tests passed. WPF checks exercised project editing, company navigation, frozen rates with a missing custom base, and search selection retention. A local WPF benchmark of 72 simulated changes in eight typing bursts measured a median of 5.59 s in the previous portable build and 1.94 s in the updated Release build. |
| 2026-12-01 | P1.2 | Windows Release build passed with zero warnings. All 13 integration tests passed. A WPF smoke check using isolated data verified Home selection, open, archive, Save As shortcut binding and preference persistence. |
| 2026-12-01 | P0.1, P1.0 | Local Windows Release build reported zero warnings and errors. Eleven workbook integration tests passed. The live shell displayed the Estimates tab. The integration tests verified estimate editing and snapshot recovery. |
| 2026-12-01 | P0.2 | Verified 88 local references across 17 maintained Markdown files and matched the copied handbook to its source by SHA-256. Re-ran locked restore and the Windows Release build with the pinned SDK. The build reported zero warnings and errors, and all 11 integration tests passed. |
| 2026-12-01 | P1.3 | Windows Release build passed with zero warnings. All 16 integration tests passed, including concurrent reads and writes, post-lock retry, byte-identical schema 1 inspection and recovery after a failed migration. A WPF smoke check verified read-only fields, edit commands, backup availability and return to editable draft mode. |
| 2026-12-01 | P1.4 | Windows Release build passed with zero warnings. All 18 integration tests passed. A WPF smoke check published a definition, pinned it, and published a revision while the project retained its original version. |
| 2026-12-01 | P1.5 and Phase 1 gate | Locked restore and Windows Release build passed with zero warnings. All 27 integration tests passed. A local WPF exercise previewed two synthetic rows, changed metadata to invalidate the preview, committed, searched by code, pinned the rate, closed and reopened the project, and verified the restored snapshot. |
| 2026-12-01 | Phase 2 gate | Locked restore and Windows Release build passed with zero warnings. All 38 integration tests passed. A local WPF exercise selected a pinned work, generated masonry columns, previewed and committed a TSV range, verified transactional undo/redo and sorted fill-down, and reconciled the persisted wall quantity to 7.4106 m³. |
| 2026-12-01 | Combined Phase 3–4 gate | Locked restore and Windows Release build passed with zero warnings. All 44 tests passed. The WPF check rendered a non-square PDF, extracted a vector path, traced a raster page, enforced calibration, linked 50 m² and issued a reconciled INR 5,000 PDF. Integration fixtures covered transformed DXF geometry, stale links, portable approved evidence, rounding, nested rate cycles and all four export formats. |
| 2026-12-01 | Combined Phase 5–7 local gate | Locked restore and Release build passed with zero warnings. All 47 tests passed. The WPF check verified assembly output, stable transactional undo/redo, keyboard binding, UI Automation naming and system color bindings. The end-to-end fixture approved two revisions, restored their portable package and reconciled a tender. The self-contained Windows x64 installer ran install, startup, reinstall and uninstall on Windows 11 and preserved a user file. The installed SBOM contained 31 NuGet package entries. See the release evidence for remaining public distribution checks. |
