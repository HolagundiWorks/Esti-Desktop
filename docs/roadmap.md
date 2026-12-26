# ARTO development roadmap

This roadmap uses the consolidated handbook’s ordering. Phase 1 builds project and resource infrastructure, Phase 2 makes measurements usable, and Phase 3 delivers the traditional estimating workflow before drawing takeoff. Existing estimate records are part of the foundation. Each phase closes with an observable result. Dates and performance thresholds depend on implementation evidence.

## Pending work

Updated 2026-12-26. This is the single list of what is left; the sections below hold the detail. Order within a group is the suggested order.

### Office network and administration

| Item | Work | Done when |
| --- | --- | --- |
| N1 Two-PC check | Run sharing between two real PCs, including Windows Firewall. | Take out and send back succeed from the second PC. |
| N2 Hardening | Built: a time limit before sign-in, project access for each user, a lasting activity log and a cap on files held in memory. Open: the owner accepts the risks that remain. | The [remaining network risks](threat-model.md#remaining-network-risks) are closed or accepted. |
| N3 Shared company records | Built: connected PCs receive the company profile, clients, contractors, rate lists, mapped items, saved mapper groups and link chains. Open: the check from a second PC, with N1. ARTO has no library of specification templates to share. | A change on the main PC appears on a connected PC. |
| N4 Windows service | Serve, and make the daily backup, while ARTO is closed. | Sharing survives sign-out and restart of the main PC. |
| A2 Signed file checks | The signed additional work exchange is checked on screen (2026-12-26). Open: decide whether to keep received bills. | The decision on received bills is recorded. |
| N6 ARTO on site | Built: site records and running bills both ways on the office network ([ADR 0045](decisions/0045-site-records-from-arto.md)). Open: a check over real office Wi-Fi with Windows Firewall, a fix in ARTO for a snag closed offline that opens again when the office replied meanwhile, and the optional Supabase route for use away from the office. | A record made away from the office reaches ARTO without the office network. |
| A3 Server version | The same service on a hosted server. | Later. |

### Product

| Item | Work |
| --- | --- |
| Quantity mapper | Using a mapped item with PWD work all the way to pricing and a frozen issue on screen. On-screen checks of renaming and deleting groups, the slab, column, add, subtract, divide, waste and measured item nodes, canvas zoom and arrow-key moves. |
| Linked quantities | Built: saved chains, and floor and ceiling links (proposed rule D-18). Both are checked on screen. Open: on-screen checks of editing, removing and undoing links. |
| S4 Site and stores | Done: work calendars ([ADR 0049](decisions/0049-work-calendar.md)), baselines, suppliers, stock value and material requirements ([ADR 0050](decisions/0050-site-planning.md)). |
| CAD Kit | Live AutoCAD check of a real kit export and push; BricsCAD and ZWCAD builds. |
| Drawing takeoff | A window of ARTO that measures into the open project ([ADR 0043](decisions/0043-takeoff-measures-into-the-project.md), [ADR 0048](decisions/0048-one-arto-app.md)). On-screen checks of the file dialogs, wheel zoom and pan, ortho, a changed drawing and High Contrast. |
| Legacy WPF | It adds DXF drawings only now; stored PDFs still open. Retire the WPF app at cutover. |
| Zoning side names | `SiteSides` names Front 1, Rear, Left and Right from the roads, and is tested but not shown on any zoning form. Hospet and Hampi let the user choose the primary front, so the two rules must be reconciled first. |
| WinUI cutover | Full workflow parity and the gates under [WinUI 3 migration](#winui-3-migration). |

### Decisions needed

Proposed rules stay proposals until approved: D-12 bar spacing count, D-13 IS detailing and standards, D-14 opening reveals, D-15 floor outline, D-16 tender evaluation, D-17 linked plaster and paint openings, D-18 cut-outs in linked floors and ceilings. D-04, D-05, D-07 and D-11 are also open. See the [decision register](decisions/README.md#open-decisions).

### Release

Publisher approval, code signing, redistribution rights and the support matrix remain ([checklist](release/product-readiness-checklist.md)). Install, startup, repair and uninstall passed for the ARTO and COBIT installers built from `5d47098` (2026-12-26). Upgrade and rollback have not been run on them. The Narrator and keyboard-only walkthroughs, 200% scaling and High Contrast checks are postponed by the owner's choice and remain open.

## Zoning regulations

BYLO Calc beta.19 corrects BBMP stilt setbacks and the controlling footprint for Hospet and Hampi. It adds solar and public-building screening, regional apartment parking and conditional premium FAR, Karnataka General courtyard and EV inputs, and Kalaburagi draft road lines. Updated BYLO branding from the supplied assets. Verified calculations for all seven profiles in the installed app, Karnataka General PDF export, installer startup, repair and uninstall, and 71 targeted tests.

**BYLO Calc beta.19 installed regression**

The BBMP test used a 300 m² plot with 11 m above a 2 m parking stilt and returned 3.00 m front, 2.00 m rear, and 1.00 m on each side.

| Profile and plot | Coverage or use limit | Setback envelope | Controlling footprint |
| --- | ---: | ---: | ---: |
| Hospet, 20 × 20 m | 280.00 m² | 247.50 m² | 247.50 m² |
| Hospet, 60 × 60 m | 2,160.00 m² | 3,024.75 m² | 2,160.00 m² |
| Hampi, 20 × 15 m | 180.00 m² | 161.25 m² | 161.25 m² |
| Hampi, 50 × 50 m | 1,250.00 m² | 1,849.00 m² | 1,250.00 m² |


BYLO Calc beta.18 defaults all seven profiles to ordinary-height inputs, adds the higher setback bands for BBMP, Belagavi and Hubballi–Dharwad, and updates Karnataka General frontage setbacks and confirmed FAR and coverage inputs. Verified all seven defaults in the app, a two-frontage setback calculation, a transition to Table 5, PDF export, installer smoke checks and 68 targeted tests.

BYLO Calc beta.17 adds searchable Kalaburagi definitions, project details on PDF covers and local versioned `.bylo` files. Verified a save and reopen across Hospet and Kalaburagi, the exported cover, installer startup, repair and uninstall, and 58 targeted tests.

BYLO Calc beta.16 includes [Kalaburagi Draft 2041](user/manual.md#kalaburagi-draft-2041) screening for standard rectangular sites, with directional setbacks, FAR, parking, corridor widths and a draft-labelled PDF. Verified a two-frontage apartment calculation, the ambiguous 15 m boundary, PDF export, installer startup, repair and uninstall, and 56 zoning tests.

Beta.15 rebrands the standalone companion as **BYLO Calc** (Building Bye-Laws Calculator). The supplied splash artwork appears until an authority is selected. Verified launch, authority switching, and isolated installer upgrade from beta.14, repair, removal, and rollback.

The standalone **Zoning Calculators** beta.13 installer combines all six profiles in a single WinUI window with an authority selector. Verified all six forms, input retention when switching, and isolated install, startup, repair and uninstall. All 49 targeted zoning tests passed. See [BYLO Calc for miscellaneous sites](user/manual.md#bylo-calc-for-miscellaneous-sites).

Beta.14 groups authority results and PDFs using Hospet's layout as the reference. It adds corridor reporting for BBMP, Belagavi and Hubballi–Dharwad and records each profile's limits in the manual. Verified all six forms, BBMP and regional corridor results, Karnataka building-line results, BBMP and Karnataka PDF exports, installer repair and uninstall, and 49 zoning regression tests.

Hospet is available in **Project zoning**, under **Reference → Zoning** for miscellaneous sites, and as a standalone app. ARTO saves survey data, road inputs and zoning settings in each project workbook. The WinUI preview was verified by saving and reopening a test project, recalculating with its surveyed area and opening the independent calculator. All 64 targeted workbook and zoning tests passed. See [Project property and zoning](user/manual.md#project-property-and-zoning).

Hampi adds a standalone and in-app preliminary screening workflow for mapped parcels, with village selection, use filtering, worked development limits and PDF export. See [Hampi Zoning Calculator](user/manual.md#hampi-zoning-calculator).

BBMP has standalone and in-app preliminary calculators for standard rectangular plots in Residential (Main), Residential (Mixed), Commercial (Central) and Commercial (Business). The calculator uses amended RMP 2015 setback bands and keeps the 2003 Table 4 comparison separate. See [BBMP Zoning Calculator](user/manual.md#bbmp-zoning-calculator) for scope and sources.

**Project zoning** uses the authority saved in Project details. Select Hospet, Hampi, BBMP, Belagavi or Hubballi–Dharwad when creating a project. Change the saved authority through **Edit project details**. Each authority retains its project inputs.

Belagavi and Hubballi–Dharwad have project forms and independent standalone calculators for standard single-frontage sites. See [the regional calculator guide](user/manual.md#belagavi-and-hubballidharwad-zoning-calculators).

Karnataka General Zoning is a separate WinUI companion for standard rectangular sites outside declared Local Planning Areas. It screens setbacks, relevant road and plot thresholds, low-rise industrial FAR and coverage, and Table 8 parking, with PDF export. The beta.12 x64 installer passed isolated install, startup, repair and uninstall. Installed UI checks covered residential and industrial calculations, a road-width finding, PDF export and stale-report protection. All 49 targeted zoning tests passed. See [Karnataka General Zoning](user/manual.md#karnataka-general-zoning).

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
| Administration and office network | In progress | Administration pages inside ARTO and COBIT, with project sharing over TLS. See [Administration](#administration). |
| Full-system qualification | Local 1.0.0 candidate | [Numerical references, package verification and outstanding acceptance checks](testing/FINAL_RELEASE_QUALIFICATION.md). |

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
| P2.5 | Virtualized grid, dynamic columns, keyboard navigation, TSV paste/preview, fill-down and transactional undo/redo | One paste equals one command. Undo restores values and totals, and sorting preserves references. WPF has the full undo/redo. WinUI has Undo and Redo in the measurement book (2026-12-21): saved changes, including those saved from the row editor, assembly editor and rate analysis pages, and a discard and restore of the unsaved table edits as one step. The SOR rate version choice and drawing links are not in the history. |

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

The [CAD takeoff companion plan](cad-kit-takeoff-plan.md) tracks the separate CAD kit, draft BOQ handoff, host checks and remaining measurement-profile and workbook-import work.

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

Project profiles and estimate reporting retain saved client and preparer details on approved reports. The WinUI preview includes office directories, quarterly RateCard versions, contractor agreements and running account bills stored in schema 9. Bills include work-done measurement rows and carry forward certified quantities. Standalone measurement-book, reconciliation and payment workflows remain planned.

## Carbon and WinUI design system rollout

The rows below are the record of December 2026. [ADR 0047](decisions/0047-one-light-carbon-design.md) has since replaced their themes, font and sizes with one light, ultra compact design. Use ARTO as the reference implementation. See the [desktop design rules](desktop-ux.md#carbon-and-winui-foundation). Keep the release gates below in effect while these phases progress.

| Phase | Status | Deliverables and exit checks |
| --- | --- | --- |
| 1. Foundation and tokens | Verified locally | Shared Carbon palette primitives, semantic WinUI brushes, spacing and IBM Plex typography. System, Gray 10 and Gray 100 switched in the running app. Windows High Contrast activated ARTO's text branding, and Calculator remained usable. |
| 2. Native components | Verified locally | Settings opens the Component gallery when `ESTI_COMPONENT_GALLERY` is `1`. Of the gallery controls, commands, text input, combo boxes, checkboxes and switches passed the live pointer, keyboard and disabled interaction matrix in Gray 10, Gray 100 and Windows High Contrast at 100% and 125%. Shared resources map command and selection states, text-field focus and InfoBar severity to Carbon colors. High Contrast and disabled states retain their native WinUI resources. The WinUI executable declares Per-Monitor V2 DPI awareness. |
| 3. Layout and composition | Verified locally | The shared page container provides a level-one heading, divider and scrolling. The 4/8/16-column grid supports structured forms, the Projects overview, measured-element and directory list-detail layouts, and editor-inspector layouts. Live checks exercised the scope grid, project overview, measured-element selection and editor, and company settings at narrow, medium and wide widths. |
| 4. Shell and visualization | Verified locally | Shared command creation and shell bands, native modal shortcut isolation and adaptive dialog sizing. LiveCharts2 renders an accessible billing chart using shared Carbon styles and Productive motion. The chart also appears in the component gallery and respects Windows animation and contrast settings. |
| 5. Migration and enforcement | Implemented across the available sources, release gates open | AORMS-UI is published and both Works workflows pin its exact revision. Form and CAD Kit consume generated adapters for their native interfaces. ARTO passed local package and cross-host workbook checks. The Form Windows build, interactive CAD host coverage, and ARTO production promotion remain open. |

Phase 1 local evidence (2026-12-11). The WinUI publish contains the compiled shared Carbon dictionary. The live check restored the original Windows contrast setting after exercising the app. Verification covered theme switching and observed app behavior. Full visual contrast, display scaling and keyboard coverage for every screen remain part of the component and application migration gates.

Phase 2 local evidence (2026-12-11). Live window DPI was measured at 96 and 120. The interaction sweep passed all six theme and scale combinations. A Gray 10 primary-button pixel check confirmed the normal, hover and pressed fills. Per-pixel coverage for the full matrix and screenshots of application-specific screens remain application migration and visual regression work. The test restored the original display scale and contrast setting.

Phase 3 local evidence (2026-12-11). The scope grid displayed one, two and four entries per row in 550, 920 and 1650-DIP windows. At 550, 920 and 1500 DIP, the measured-element register stacked its inspector at the narrow width and paired it at both wider widths. The measurement editor, Projects overview and company form paired their secondary sections at expanded width. The narrow measurement evidence remained reachable by vertical scrolling. All 178 tests passed.

Phase 4 local evidence (2026-12-11). The discard guard, Keep editing and Discard passed from the Projects breadcrumb. Pixel checks confirmed the gallery chart rendered with standard appearance, disabled Windows animations and High Contrast. The RA register showed its recent final bill chart after finalising RA 2 in a disposable Maple Court copy. Normal and installer locked restore passed, all 178 tests passed, and the NuGet advisory scan found no vulnerable dependencies from its configured source. [Chart library decision](decisions/0021-winui-charts.md)

Phase 5 local evidence (2026-12-11). The ARTO Dashboard showed saved measurement, estimating and billing status on a Maple Court copy, and both register shortcuts opened. The gallery regression verified stacked and paired layouts at 550 and 1400 DIP, accessible names, keyboard focus, validation focus and disabled state. The palette gate verified configured contrast pairs and Windows High Contrast delegation. All 178 ARTO tests and 16 AORMS-UI token tests passed. AORMS-Works built and opened its native shell with the shared UI library. CAD engine workflows and hosted CI remain unverified.

Phase 5 qualification follow-up (2026-12-11).

- **AORMS-UI and Works.** AORMS-UI published the shared Carbon revision and its hosted checks passed. Works removed the copied UI library and pinned that revision in both Windows workflows. The Works app built and started locally. [AORMS-UI revision](https://github.com/HolagundiWorks/AORMS-UI/commit/eb82b5e48f6f59b8cac20d728ad3708b3d7d140f) · [Works revision](https://github.com/HolagundiWorks/AORMS-Works/commit/8724a948d7f50a99e377283c03929f4adc24784e) · [Hosted Works CI](https://github.com/HolagundiWorks/AORMS-Works/actions/runs/48714501956)
- **Form.** The native app template consumes generated Carbon palette roles and IBM Plex Sans, reads Windows appearance when there is no document override, and gives High Contrast precedence. Four isolated adapter tests and Python compilation passed on local commit 631b8a0. A packaged Form application and the Windows C++ build toolchain were unavailable for a native launch.
- **CAD Kit.** The shared WinForms adapter keeps native controls, uses Carbon surfaces and selection colors, and defers to system colors in High Contrast. AutoCAD 2022 build and CAD-free compile passed, 674 logic tests passed, 14 core-console scripts passed, and the native schedule grid accepted the light and dark palette in an STA test. Interactive AutoCAD coverage and the BricsCAD and ZWCAD builds remain open.
- **ARTO.** The beta.5 WinUI installer passed with the rebuilt AutoCAD bundle, and the relocated portable package passed its smoke test. Both desktop hosts opened the same approved workbook read-only and retained its hash. WinUI reproduced INR 301.53. WinUI now accepts a direct workbook path and the installer registers it separately under Open with. A launch with spaces in the workbook path passed and preserved the file hash. Full workflow parity, WCAG 2.2 AA acceptance, distribution approvals and signing remain open. [Qualification details](testing/FINAL_RELEASE_QUALIFICATION.md)

## WinUI 3 migration

### Element-first workflow

The WinUI scope screen combines applicability, specification assignment and measurement status. Project, client and contractor display numbers use the [local numbering registry](decisions/0020-local-entity-numbering.md). The shared form footer now covers measured elements, wall openings, room finishes, reinforcement, specification assignment, rate analysis and RA bills. On 2026-12-10, the Release build passed with zero warnings and all 165 tests passed. In the published WinUI app, a synthetic estimate verified same-column Enter navigation, F6 focus on the footer Save command and a workbook write. Other editor walkthroughs, remaining action placement, master entities, distributed reconciliation, automatic assembly activities, measurement import and residential/commercial acceptance remain open.

BIM catalogue v2 introduces the 11-group hierarchy, an explicit upgrade from v1, 27 verified source item links and activity-level specification overrides. Excavation, PCC blinding, formwork, backfill, disposal and area-based wall work have independent measured quantities and require explicit specification mapping. Remaining work includes reviewing the full item-by-item crosswalk, implementing service components and validating IFC interoperability and authority-specific measurement rules.

The [architecture brief](reference/ESTI-Developer-Architecture.md#19-implementation-phases-and-exit-gates) defines the phased rollout. The project profile stores building IDs, the numeric datum and referenced levels. Optional surveyed datum setup adds Natural Ground, Road and Plinth references, numbered levels above and below LVL 0, and lintel heights. Existing projects can keep the numeric datum and custom levels. Manual workflows continue during rollout.

The WinUI family checklist pins the starter catalogue version and records applicability. After saving the families, select each family's permitted specifications and optional default. Building and level selectors use that family's list and retain saved assignments. Measured elements are browsed by family. Their editors use element-kind-specific dimension types and calculate structural geometry, including rectangular RCC slabs, approved-input reinforcement where supported, positioned opening deductions, wall face finishes, stair waist volumes, fabricated member mass and rectangular panel areas. The default estimate path reviews quantities, effective specifications and rates by building and level before creating a snapshot. Manual and frozen-specification estimates remain available as separate routes. The CAD CSV adapter stages measured quantities into an unpriced draft.

| Phase | Remaining gate |
| --- | --- |
| 2–4 | Remaining structural definitions and reinforcement layout rules beyond documented segment lengths and spacing-zone bar counts (proposed rule D-12). Cover and anchorage are inputs. Lap and development lengths, bend deductions, hooks and stirrup cutting lengths come from the proposed IS rules in the IS detailing helper (D-13), and the bar editor fills the unit mass and adds a lap allowance on request. |
| 5 | Independently reviewed automatic contractual deductions. Layered room finishes and opening reveals (proposed rule D-14) are in place. |
| 6 | Complex panels and multi-component fabrication assemblies. |
| 7 | Automatic composite-rule selection, revision-wide reconciliation and additional reports. |
| 8 | Other drawing dimensions (lengths, counts and the area of panel and area elements link to ARTO CAD Kit rows) and automatic revision reconciliation. CSV worksheet import of measured elements is in place (2026-12-21). Saved calibrated drawing lengths can be linked to elements, and newer drawing revisions block draft creation until relinking. |
| 9 | Published compatibility and accessibility acceptance, signed release, native cutover and independent verification of rule packs. |

| Slice | Release gate |
| --- | --- |
| Native shell and projects | Launch a single WinUI 3 window. Open, edit, create and save existing workbook formats using shared services. |
| Office and RateCard | Exercise read-only and edit states, party selectors, catalogue navigation, version creation and CSV round-trip. |
| Agreements | Reproduce per-project draft and freeze behavior and derived rate versions. |
| Estimating | Reproduce drafts, measurements, resource pins, drawings, pricing, issue/revision and exports. |
| Cutover | Verify that all screens use built-in WinUI 3 controls as defined in ADR 0009. Pass full workflow parity, the applicable WCAG 2.2 AA desktop checks in the [accessibility audit](accessibility-audit.md), and packaged and portable smoke tests before replacing the WPF distribution. |

The separate WinUI preview includes project and directory workflows, RateCard, agreements, estimate editing, measurement row entry, rate analysis, approvals and report export. The production installer remains on WPF.

**Cutover review (2026-12-11).** Beta.5 passed the packaged common workflow from levels and specifications through approval, agreement freeze and RA billing. JSON, Excel and PDF exported. Full parity remains open for the five WPF workflows listed above. High Contrast, layout and UI Automation smoke checks passed through 175% display scaling. Whole-workflow keyboard and Narrator checks, 200% coverage and PDF tagging remain open. The catalogue- and CAD-free installer passed local qualification. Production distribution still requires publisher approval and an Authenticode identity. [Workflow and release evidence](testing/FINAL_RELEASE_QUALIFICATION.md#102-beta5-winui-cutover-qualification) · [Accessibility audit](accessibility-audit.md#beta5-cutover-review)

See [ADR 0009](decisions/0009-winui-desktop.md) for the scope and migration constraints.

## Site management and materials

COBIT only.

| Item | Status | Work |
| --- | --- | --- |
| S1 Tasks and schedule | Done | Tasks, dependencies, critical path, progress and late work, per project and across the company. |
| S2 Warehouses and stock | Done | Warehouses, stock items, issues, transfers, adjustments and reorder levels. |
| S3 Purchase orders | Done | Orders from draft to received, with receipts into a warehouse. |
| S4 Later | Done | Printed orders, project work calendars, baselines, supplier records, materials needed from estimates, and stock value. |

Decisions: [ADR 0032](decisions/0032-schedule-and-stores.md) and [ADR 0049](decisions/0049-work-calendar.md).

## Administration

In progress. The design is in [ADR 0040](decisions/0040-connector-app-and-storage-modes.md) and [ADR 0048](decisions/0048-one-arto-app.md); what is left is listed under [Pending work](#office-network-and-administration).

| Item | Status | Work |
| --- | --- | --- |
| A1 Administration | In progress: pages inside ARTO and COBIT, profile, users, clients, contractors, backup (manual and daily), restore and network sharing work on one PC | Company, users, database and daily backup on the office's main PC, served over the office network. |
| A2 Signed files | In progress: signatures, sender trust, `.estibill` and encrypted bids work; additional work files are checked on screen in both directions | Company signatures on tender, bid, additional work and running bill files; bids encrypted for the issuing office. |
| A3 Server version | Later | The same service on a hosted server. |

The [data and drawing rules](../AGENTS.md#data-and-drawing-rules) apply to all of them: no site photos or attached documents, outside data
from CSV only, and drawings in DXF only. Existing features that do not yet follow them:

- The legacy WPF app still imports PDF drawings.
## Evidence

| Date | Item | Evidence |
| --- | --- | --- |
| 2026-12-26 | Bills from the contractor's phone | The connection code of a phone app made from COBIT ran on a PC, with stand-ins for Android's storage and JSON classes, against the real office server and a synthetic contractor's company. 73 checks passed: fingerprint, refused sign-ins, agreement with rates, a bill without rates sent, returned, sent again, taken and certified, a new agreement version, a deleted bill, and server records lost. The phone's total was ₹55,037.19 and the desktop's ₹55,036.93, because the phone rounds each row. Not checked: the phone's screens, a phone on Wi-Fi, and **From site** in COBIT on screen. |
| 2026-12-26 | A2 signed additional work | Two test copies with synthetic companies. COBIT raised two new items for 550.00 and exported the signed request. ARTO refused a copy with a changed rate, then showed the sender's fingerprint, which matched the one on COBIT's Settings page, and opened the file once the sender was trusted. The office accepted 8 of 10 on one item and refused the other, and the client's approval was recorded at 360.00. COBIT opened the signed decision from a trusted sender without asking. A draft bill offered only the approved item, and 6 m² at 45.00 gave 270.00. Faults found and fixed: a new item's code, description, unit and rate stayed in the form after it was added, and COBIT named the wrong menu for mapped items. All 933 tests pass. Not checked on screen: the trust question in COBIT (its trusted sender was set in the test data), an unsigned file, a changed key, omissions and more of an agreed item. |
| 2026-12-26 | S4 site planning, floor links and chains, takeoff sizes, assemblies as nodes | Seen in ARTO and COBIT test copies with synthetic data. A baseline showed each task three days late after the start moved by three. Stock of 200 kg at an average of 8.50 gave 1,700.00. Materials needed led to an order for the rest, and a purchase order saved as a PDF with its supplier. A slab linked to a floor and a ceiling of 19.75 m² each; a saved chain gave 18.00 m² on a second wall. Opening an assembly gave 7.411 m³. Drawing takeoff started a slab at 0.125 m and a footing at 0.45 m, and a slab picked with the mouse gave 24 m² × 0.125 m = 3.00 m³ on the estimate. Faults found and fixed: table rows out of line with their headings, four wrong icons, tall and stretched icon buttons, and the wrong menu on Linked quantities. All 933 tests pass. Not checked on screen: the libraries shared between PCs, and the WPF drawing filter. |
| 2026-12-25 | S4 site planning, floor links and chains, takeoff sizes, shared libraries, assemblies as nodes | All 933 tests passed and the solution built without warnings. Tests cover baselines and slip, average rates, suppliers, the stores upgrade from version 1 with its copy, material requirements and what is still to order, slab links from typed and drawn rows, chains, usual sizes, records from servers with and without the new libraries, and assemblies giving the same values as nodes. **None of these screens has been seen in the running app.** The WPF drawing filter was built, not exercised. |
| 2026-12-25 | N5 backup and restore; S4 work calendar | In a COBIT test copy with synthetic data: **Back up company…** and **Restore company…** ran through the Windows file dialogs, and the restored company opened with its project and schedule. With Sundays off and a two-day holiday, a five-day programme from 2027-01-01 moved its finish from 2027-01-05 to 2027-01-08; the calendar was kept after closing, reopening and restoring. A holiday ending before it starts was refused. Automated tests cover the dates, float, milestones, limits, storage and late-task notices. Removing the holiday moved the finish to 2027-01-06. All 922 desktop tests and the layout check pass. Not checked on screen: the company schedule's late counts. |
| 2026-12-25 | One ARTO app | ARTO Admin and ARTO Takeoff became the Administration tab and the takeoff window. In a test copy with a synthetic company: an administrator saw Administration, a manager could edit company records but not see it, and a viewer could do neither. The takeoff window opened on the open estimate with its drawing, and a row deleted there was gone from the estimate page on return. It was refused with unsaved edits and closed on lock. Closing ARTO with sharing on asked first, a second window reported that it could not share, sharing resumed on reopening, and COBIT showed the same tab. Rows were seeded, not picked with the mouse. Sharing was tested on one PC, on the loopback address. Not run: removal of the two old apps by the ARTO installer. |
| 2026-12-25 | ARTO and COBIT names, Noto Sans and light theme | The rename, the phone link and the shared design were merged. 919 desktop and 676 CAD kit tests passed, with the token, documentation and secret checks. On a PC with Windows in dark mode, ARTO, ARTO Admin, COBIT and ARTO Takeoff opened light, with Noto Sans and Carbon Blue. COBIT was checked at its sign-in only. Not checked: High Contrast, display scaling and the CAD kit dialogs inside a CAD program. |
| 2026-12-25 | N3 Shared company records | On screen with a synthetic company: ESTI connected to a server, took its records, showed a client added on the server within a minute without a refresh, and published a contractor rate that was stored on the server and returned. Esti Admin on the connected copy refused to add a client and named the server. Tests cover logos, rate versions that differ, stale rate lists, roles, damaged records and the copy kept of earlier records. Server and client ran on one PC. |
| 2026-12-25 | N2 Network hardening | A project can be limited to chosen users; others do not see it and are refused by name. Sign-ins, take-outs, reads, returns, releases and additions are logged and included in the company backup. Tests cover hidden projects, a damaged access file, removed users, and the log after a restart and a restore. On screen in Esti Admin with a synthetic company: access was limited through the dialog, the second user's client then no longer listed the project, and the change appeared under Activity. The server and clients ran on one PC; N1 still needs two. |
| 2026-12-25 | Site records from ARTO | All tests passed, including hidden projects and stale and locked records and bills taken once. A phone, connected to a synthetic company through a USB forward, sent a snag and two running bills; the first became RA bill 1 at ₹1,05,218.91 and was finalised, and the second showed its previous quantities, was taken, returned with a note and sent again. A reply and a closed status reached the phone. Not checked: real Wi-Fi with Windows Firewall. |
| 2026-12-25 | Audit for missing implementation | Every public library member was matched against the screens that call it, and every button label against its icon. Connected or added: sizes of drawn rows on the measurement sheet and in printed measurements, agreed quantities in the agreement report, printed purchase orders, company restore and daily backup, hooked and cranked bar lengths, renaming and deleting mapper groups, the recent projects setting, all Hospet road width bands and a light theme for Esti Takeoff. Wrong icons on **Back up company…** and **Cancel order…** were corrected. 896 tests passed. On screen: drawn sizes, settings, a daily backup made at the start of Esti Admin, and the light Takeoff shell. Restore, printed orders, bar lengths and group commands are covered by tests or builds only, not on screen. |
| 2026-12-25 | Esti Takeoff into the project | In the running app over a synthetic drawing: a 19.61 m² outline at the level's 3.2 m default height gave 62.76 m³, a column with a picked height was copied twice to Nos 3, two points counted 2 each, a deduction reduced the total, a row was deleted, a takeoff layer was hidden and another level showed none of the first level's shapes. Drawing units came from the project. |
| 2026-12-23 | Encrypted bids | 882 tests passed, including round trip, other recipients, changed and cut-off content, re-signing by another company, lost keys and a key put into an unsigned tender. In running portable copies with synthetic companies, ESTI exported a signed tender, ESTI-Builder opened it after confirming the sender, named the recipient and submitted a bid with no readable text, and ESTI imported it. An unsigned earlier bid was flagged and marked not encrypted, and with the office key removed the bid was refused with its explanation. Bidder confirmation of a changed key was not exercised on screen. |
| 2026-12-23 | Signed files | 866 tests passed, including changed, unknown and unsigned files and the protected office certificate. In the running app a test company exported a signed bill, a tampered copy was refused, the genuine one asked for the sender once and showed its abstract and measurements, and an unsigned bid was flagged and stayed marked. The unknown sender was made by replacing the test company's key on the same PC; signed tender, bid and additional work files were not exchanged on screen. |
| 2026-12-23 | Sign-in security | 852 tests passed, including refusal of a sixth sign-in attempt. In the running app, with the idle wait set to one minute for the test, the window locked, showed only the sign-in and returned to the same page. The server connection limits were not exercised by a test. |
| 2026-12-23 | Mapped items in running bills | 851 tests passed. In the running app a draft bill took 20.22 m² of executed plaster from typed dimensions at the agreed rate (₹6,167.10), marked an item outside the agreement as not billed, kept earlier measurements, and returned to zero when the mapped item was removed. |
| 2026-12-23 | Mapped items | 850 tests passed. In the running app a two-item wall face was defined, added to a test estimate, two dimension rows gave 35.22 m² on both items (20.22 + 15.00), an incomplete row was refused by name, the figures survived a restart and removing the mapped item removed its items. |
| 2026-12-23 | Quantity mapper, step 2 | Tests cover the wall, deduction, slab, column, group, link and layer calculations. In the running app a DXF layer gave 24 m², a deduction node 22.11 m² and a wall 30 m² and 6.465 m³; a group was saved and added, links were shown and the mapper saved. |
| 2026-12-23 | Quantity mapper, step 1 | Engine and storage tests cover units, circular wires, stale saves and schema upgrade. In the running app two numbers were wired through a multiply node into a plaster item, saved and seen on the measurement sheet; dragging a wire and a node, Undo and Delete worked. |
| 2026-12-22 | Linked quantities | Engine tests cover each opening choice, a paint chain, removal of the source and a drawing wall; all 835 tests pass. In the running app a synthetic wall was linked to two plaster faces and their paint, and lengthening a wall row raised the plaster by the expected area. |
| 2026-12-22 | CAD Kit tools in DXF takeoff | Engine tests cover the wall, opening, floor outline and column rules; all 827 tests pass. In the running app a synthetic drawing gave 2.76 m³ of wall, a 0.483 m³ door deduction, and 3.45 m³, 23 m² and 3.6 m² from a floor outline with one cut-out; a repeated shape was refused and the rows showed on the measurement sheet. |
| 2026-12-22 | Office network sharing | Six tests run a server and clients on one PC: fingerprint and sign-in, one holder per project, a changed server copy not overwritten, viewer and bad-file refusals, and removal ending a session; all 824 tests pass. In the running apps, Esti Admin shared a synthetic company and ESTI on the same PC connected, took a project out and sent it back, leaving one backup of the earlier copy. A blank Office server page found in that check was fixed. Not tried from a second PC. |
| 2026-12-10 | Installed beta.2 UOM entry, approval and export | Installed WinUI saved three area orientations and one volume row and approved the 25-line Maple Court estimate at INR 694,287.37. JSON reconciled. Fixed the post-export crash and added billing unit and quantity to Excel and PDF reports. JSON and Excel from the rebuilt application reconciled to the approval. All 178 automated tests passed. |
| 2026-12-10 | Maple Court end-to-end WinUI test | On a demo copy, saved level settings and a new mapped excavation, approved a 22-line estimate at INR 673,607.94, froze agreement revision B, certified RA 2 at revision A and created RA 3 at revision B with INR 45,783 carried forward. Fixed a spurious unsaved-edits prompt and replaced the crashing RA finalisation dialog with inline confirmation. All 174 automated tests passed. |
| 2026-12-10 | Responsive composition for Office, agreements and billing | Published WinUI saved synthetic company, client and contractor records, froze a contractor agreement and created and saved an RA bill. The shared composition also covers the rate analysis, estimate review, detailed measurement, reinforcement, opening and finish forms. All 174 automated tests passed. |
| 2026-12-10 | Material 3 Expressive and adaptive WinUI workspace | Shared spacing, typography, tones and shape resources are in use. In published WinUI, scope sections displayed one, two and three items per row at window widths of 550, 920 and 1,650 DIP. The expanded project overview displayed the 8/4 composition. All 174 tests passed. |
| 2026-12-10 | Area-based wall measurement | Published WinUI saved a synthetic blockwork measurement with its mapped area specification. The regression suite verified the square-metre quantity and explicit specification behavior. All 174 tests passed. |
| 2026-12-10 | Independently measured foundation formwork, backfill and disposal | Published WinUI saved all three activities with distinct mapped specifications. The regression suite verified units, quantities, explicit mapping and lack of RCC default inheritance. All 173 tests passed. |
| 2026-12-10 | Saved level review and collapsible specifications | Published WinUI exercised cancelling and confirming the level-edit warning, saving back to the read-only view, and retaining two Earthworks depth bands in the collapsible list. Both depth bands were used in saved excavation rows. All 170 automated tests passed. |
| 2026-12-10 | Automatic SOR suggestions and multiple specifications | Published WinUI retained Earthworks 1.4.1 and 1.4.2 through filtering and saving. A compound trench and foundation pit then saved as separate excavation rows with their respective specifications. All 170 automated tests passed. |
| 2026-12-10 | Zero datum and plinth-based floor generation | Published WinUI fixed Road Level at 0.00 m, generated floors above and below plinth with uniform and individual heights, and saved an edited floor offset. All 169 automated tests passed. |
| 2026-12-10 | Three-screen WinUI estimating workflow | Published WinUI verified scope checkbox selection, the per-item specification dropdown, and a spreadsheet-style measurement row that saved 3.6 m³ with the mapped specification. All 168 automated tests passed. |
| 2026-12-10 | [BIM estimating workflow case study](testing/bim-estimating-workflow-case-study.md) | Mapping opens on pending items and the measurement handoff reports missing prerequisites. The published app blocked an unmapped footing on both paths, saved 3.6 m³ after mapping and saved 9 m² for a custom screen. All 168 tests passed. |
| 2026-12-10 | Enforced scope, specification and measurement sequence | Published WinUI blocked measurement creation for an unmapped footing, then saved 3.6 m³ after mapping its specification. A custom rectangular-area item saved with its own mapping and a 9 m² measurement. All 168 tests passed, including a custom item and measurement workbook round trip. |
| 2026-12-10 | BIM item selection → specification → measurement | In the published WinUI app, saved the Foundations selection, published a synthetic custom work specification, made it the family default, and saved a 3.6 m³ footing. The measurement trace showed the saved custom specification. Scope selection is limited to the shipped BIM catalogue. The Measured elements tab also allowed entry before specification assignment, so the intended sequence is available but unenforced. |
| 2026-12-10 | Independently measured foundation excavation and PCC blinding | 24 targeted tests and 167 total tests passed. The published WinUI app saved each synthetic measurement and displayed 3 m³. Tests verified that neither activity inherits the RCC specification and that zero depth is rejected. |
| 2026-12-10 | WinUI editor action placement | Moved engineer and wall finish saves, project specification save and freeze review, and agreement draft and freeze commands into the shared footer. Engineer and finish removal commands sit with their records. Release publish succeeded and all 165 automated tests passed. The published app saved a synthetic engineer and displayed the unsaved-changes confirmation on cancel. Agreement, wall finish and specification walkthroughs remain open. |
| 2026-12-03 | Reviewed scope, drawn lengths and measurement extensions | 149 tests passed. Published WinUI saved a documented quantity override and created the reviewed estimate, then imported a CAD draft. Integration tests verified coverage without double billing, explicit specification inheritance, room finishes, and stale drawing revision rejection. |
| 2026-12-03 | Finish and specialist quantities, draft generation, CAD and BBS imports | 141 tests passed. Published WinUI automation created a measured-element snapshot, previewed and imported CAD quantities into an unpriced draft, and previewed and replaced a bar schedule. Beta 7 passed checksum, install, startup, repair, uninstall and beta 6 upgrade and rollback smoke checks with a preserved synthetic file. |
| 2026-12-03 | Positioned wall openings | 133 tests passed with a warning-free Release build. Published WinUI automation saved the golden opening, displayed 0.4347 m³ deduction and 3.0153 m³ net wall volume, and rejected an overlapping opening. |
| 2026-12-03 | Approved-input reinforcement schedule | 131 tests passed with a warning-free Release build. The golden bar mark measured 17.76 kg for one member. Published WinUI automation saved the approved bar mark and displayed 53.28 kg across three identical footings. Workbook tests confirmed successful reopen and rejection of duplicate marks. |
| 2026-12-03 | Reusable dimension types and rectangular structural members | 129 tests passed with a warning-free Release build. Fixtures verified type persistence, compatible instance dimensions, distinct activity IDs, and clear-length concrete volumes. Remote interactive acceptance is pending. |
| 2026-12-03 | Measured footing and wall quantity pilot | Release build passed without warnings and 128 tests passed. Packaged WinUI automation saved footings and a wall, verified 3.6 m³ and 3.0153 m³ respectively, and inspected source and deduction evidence. The wall test verified recalculation from a level change with the same activity ID. |
| 2026-12-03 | Building and level specification inheritance | 126 tests passed, including scope precedence, explicit clear, reset, and invalid-scope rejection. Published WinUI automation saved and reset a building override and verified the effective source shown by the inspector. |
| 2026-12-03 | Element family catalogue and project applicability | 125 tests passed. The published WinUI app loaded the bundled catalogue, marked an enabled masonry family incomplete without a specification, and saved and reopened the applicability setting. |
| 2026-12-03 | Element-first building and level slice | 123 tests passed. Packaged WinUI automation saved a synthetic basement level and an SOR selection to the specification draft. The x64 installer passed checksum, startup, repair and removal checks with the AutoCAD companion. |
| 2026-12-03 | Specification-first estimation and tool widgets | Release build passed with zero warnings and all 122 tests passed. Packaged WinUI automation completed selection, review, freeze and estimate creation, then verified the seeded work and pinned rate source in the workbook. It also verified both native always-on-top toggles and the calculator help flyout. |
| 2026-12-03 | CAD takeoff companion pilot | 674 CAD kit logic tests and 120 ESTI tests passed. The CAD-free compile check, AutoCAD 2022 API build and ESTI Release build passed. ESTI portable startup, installer startup/reinstall/uninstall, artifact checksums and the bundled CAD ZIP/SBOM hash checks passed. Live CAD workflow and authority-specific quantity checks remain open. |
| 2026-12-03 | Branded material and work selection | All 120 integration tests passed, including pricing an estimate from a pinned branded work. The portable WinUI smoke test opened both existing-item dropdowns. The supplied catalogue contains matches for uPVC windows, fire doors, doors and fabrication. |
| 2026-12-03 | Project specifications and branded materials | Release build passed with zero warnings. All 120 tests passed, including project scope persistence, blank quote export, contractor mismatch rejection, frozen custom work rates, and branded material pins. The portable WinUI smoke test opened Branded materials. |
| 2026-12-03 | Enterprise hardening Phase 7 | 119 tests passed with locked restore. The Release solution and benchmark builds had zero warnings. The WPF installer and portable WinUI preview passed local smoke checks. Cross-version upgrade and public release gates remain open. |
| 2026-12-02 | WinUI UI audit, second pass | Source review recorded in the [accessibility audit](accessibility-audit.md#second-pass-source-audit). Fixed project shortcuts, RateCard category state, agreement override names, empty states, required-name validation and confirmations. No Windows build or UI Automation run was available; Windows verification is outstanding. |
| 2026-12-02 | WinUI preview and shared workflows | Locked Release build passed with zero warnings and all 54 integration tests passed. WinUI checks covered the adaptive shell, four menus, breadcrumbs, pending-edit protection, party autofill, RateCard table navigation, and contractor revisions A and B. The 2026-Q1 catalogue contains 1,969 rows. A prior self-contained preview ZIP passed startup and navigation smoke checks. See the [accessibility audit](accessibility-audit.md) for outstanding checks. |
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
| 2026-12-21 | WinUI workflow connections | The Dashboard lists the nine project stages from saved data and opens each. The Agreement schedule adds SOR works from an approved estimate in both specification modes and compares agreed rates with the approved quantities (four unit tests). Project zoning and Scope of work open read-only with Edit. The 682-test suite reached 690 passing. The WinUI smoke check passed against a self-contained publish. |
| 2026-12-21 | P2.5 WinUI undo/redo | `EditHistory` has four unit tests for order, redo clearing, version binding and the 50-step bound. In the running WinUI app a Length edit from 2.5 to 9 changed the quantity from 10.63 to 19.85 m³. Undo restored both values and Redo reapplied them. Keyboard shortcuts and undo after Add work item were not exercised. |
| 2026-12-21 | Installer 1.0.2-beta.8 | Built from `8cc4c09`, 139,354,954 bytes, SHA-256 `48C2FAD1AB28462D691D0AC68B6553645ADAC53EDF80823D0C6DA4DDE439C1E7`, unsigned and without the SOR catalogue. The release-artifact check verified it and a silent install started. The install, repair, uninstall, upgrade and rollback lifecycle was not rerun on this build. |
| 2026-12-21 | Phase 8 worksheet-to-element import | `ElementWorksheet` reads a CSV worksheet into measured elements and checks every row with the element editor's own quantity calculation (five unit tests: valid rows, per-line errors with all-or-nothing, duplicates, file-level errors, quoted names and column order). In the running WinUI app a worksheet with one unknown level listed the bad line and left Add elements disabled. A valid two-row worksheet added a masonry wall and a slab, and a read-back of the saved project matched their dimensions, count, opening area and source. Specification and drawing-evidence columns, XLSX input and worksheet export were not covered. |
| 2026-12-21 | Installer lifecycle, 1.0.2-beta.8 | Built from `981e402` (139,364,858 bytes, SHA-256 `4A9DBA9D5348718E579BBA9E3DA14F7602459895E2DB644BEE3A9E34352BF9AD`). `Test-Installer.ps1 -WinUI -WithoutCatalogue` passed install, startup, repair and uninstall in an isolated folder, with 45 SBOM components. Upgrade and rollback passed against a 1.0.2-beta.7 installer built from the same source with a lower version number, so this tests the installer mechanics and data preservation, not differences between two releases. Still unsigned. |
| 2026-12-21 | Phase 8 calibrated count link | `MeasuredElement.CountEvidence` must be Count/each evidence equal to the element count, and the evidence travels with the estimate draft row, where the existing drawing-revision check applies. Four unit tests cover a matching count, a mismatch, wrong evidence type and the draft row. The WinUI link page (Link saved drawing length or count) builds and the 699-test suite passes, but I did not exercise it in the running app against an imported drawing. Area evidence is not linkable: an element has no single area input to follow it. |
| 2026-12-21 | Roadmap audit, phases 0 to 7 | Each acceptance sentence was matched to the tests that assert it. Gaps found and closed: P4.3 had no test for calibrated amounts through page rotation or crop (four new renderer tests, which also confirm vector paths are withheld on rotated or cropped pages); P4.1 had no test that a damaged stored drawing blocks approval (added); P6.1 and P6.2 had no test that revision deltas add up to the change in total or that tender returns reconcile and flag unmatched and missing lines (three tests added); P5.2 "removal previews the impact" was only a confirmation prompt, and now states the quantity before and after (two tests). Still open: P2.5 WinUI undo covers saved changes only; P7.1 records hardware and workloads but no accepted thresholds because D-11 is unresolved; P1.1 and P1.2 behaviours that are UI-only (menu and keyboard close, failed-open order) rest on earlier WPF evidence, not an automated WinUI check; P4.1 compares stored drawing bytes with their hash and does not look at the original file on disk. |
| 2026-12-21 | Installer lifecycle with the SOR catalogue, 1.0.2-beta.8 | Built from `7a4cd91` without `-OmitCatalogue` (139,453,377 bytes, SHA-256 `A8350F11A3EA6678B8B84E8C4EE5FA86BDC137D0548219B29722BC5937F44D08`). Earlier 2026-12-21 installs were built without the catalogue and so had no SOR rates; that was corrected and the installed RateCard now lists Works 2026-Q1. `Test-Installer.ps1 -WinUI` passed install, startup, repair and uninstall with the five catalogue CSVs checked, 45 SBOM components, and upgrade and rollback against a 1.0.2-beta.7 installer built from the same source with a lower version number. Still unsigned. |
| 2026-12-21 | Esti CAD Kit as the only drawing input | TOQ-CAD-KIT commit `e86ba72` was copied to `cad-kit/` and rebranded (product, ribbon, DLL, bundle, installers, `ESTITAKEOFF`). Its 674 logic tests passed under a roll-forward runtime and the CAD-free compile check passed; the AutoCAD API build and host scripts were not run. WinUI lost the PDF and DXF Drawings page; the element link page now only clears older links. The CAD import review has three new tests (floor match, repeat file, revised drawing) and the full suite passed (712). Not exercised in the running app. Open: linking elements to CAD rows, removing the renderer and PDF dependencies with the WPF host, and the installer path for the renamed bundle (script changed, bundle not rebuilt). See [ADR 0026](decisions/0026-esti-cad-kit-drawing-input.md). |
| 2026-12-21 | Element links to Esti CAD Kit rows | `CadRowEvidence` (drawing, mark, unit, quantity, geometry and file hashes, source) links an element's length (m) or count (nr). Seven tests cover quantity matching, wrong unit, bad quantity, missing hashes, one row per element, draft note provenance and save and reopen. The link page was built and the full suite passed. Not exercised in the running app and not checked against a real kit export. Area links remain open. See [ADR 0026](decisions/0026-esti-cad-kit-drawing-input.md). |
| 2026-12-21 | Esti CAD Kit import and element link in the running app | A scratch WinUI build opened a seeded synthetic project with one building, two levels and a column. A three-row synthetic CAD CSV showed its rows and reported that floor Roof matches no project level. Creating the draft worked. Importing the same file again disabled **Create CAD takeoff draft** and said it was already imported. A copy with changed content showed the revised-drawing message and left the button enabled. On **Drawing links** the beam row linked a 5 m length (column net 0.405 to 0.675 m³), the link survived leaving and reopening the page, and a later CSV with a different geometry hash flagged the row as changed. The CSV was hand-written, not exported by the real kit, so the kit's own export is still unchecked. |
| 2026-12-21 | Esti CAD Kit area link in the running app | A scratch WinUI build opened a seeded synthetic project with a glazing panel of 3 m × 2 m and Nos 2 (12.00 m²). On **Drawing links**, a one-row synthetic m² CSV (7.25 m²) was read and linked with **Link CAD area to element**, and the element showed 14.50 m² (7.25 × 2). The link survived closing and reopening the app. A second CSV with a changed geometry hash flagged the row "geometry changed since linked", and **Clear CAD area link** returned the element to 12.00 m². The CSV was hand-written, not a real kit export. Three new domain tests cover the area and count, the unit and element-kind checks, and one row feeding two elements; all 722 tests pass. |
| 2026-12-21 | Installer lifecycle on the Esti CAD Kit build | The 1.0.2-beta.8 installer built with the SOR catalogue (139,447,196 bytes, SHA-256 `1901C560…C4A11`, unsigned) passed the release artifact check and the lifecycle test: install, startup, repair and uninstall, an SBOM of 45 components, and upgrade and rollback against 1.0.2-beta.7. The installed folder holds `Esti_SOR_CSV`. |
| 2026-12-21 | WinUI undo of unsaved edits | In a scratch build with a seeded synthetic estimate, editing a Length cell and choosing **Undo** restored the saved value and **Redo** brought the edit back. After saving, **Undo** and **Redo** stepped back and forward through the saved change. A description changed in the row editor and saved was undone and redone from the measurement book. Assembly and rate analysis saves use the same tracked save but were not exercised in the running app. |
| 2026-12-21 | Reinforcement spacing zones (proposed rule D-12) | `ReinforcementBar.ApprovedSpacingZones` derives bars per member as the rounded-up zone count plus one closing bar, and the schedule rejects a bars-per-member value that disagrees. Zones of 1.2@0.1, 1.6@0.15 and 1.2@0.1 give 36 bars. Three new tests cover the count, the mismatch rejection and saving the zones with the project. In a scratch build, a stirrup mark with blank bars per member saved as 36 per member, 72 bars for 2 members and 34.1280 kg (72 × 1.2 m × 0.395 kg/m), the zones showed in the bar detail, and a typed 35 was rejected. |
| 2026-12-21 | IS reinforcement detailing helper and IS standards list (proposed rules D-13) | `IsReinforcementDetailing` computes bar mass, development and lap lengths, bend deductions, hooks and stirrup cutting length, and `IsMaterialStandards` lists 39 BIS standards by group. 13 new tests cover the stated multiples (Fe 415 in M20 gives 47φ, Fe 500 in M25 gives 48φ, Fe 500 in M30 gives 45φ), the lap rules, a 300 × 450 mm stirrup of 1364 mm and the list filter. In a scratch build, **IS detailing rules** for a 230 × 450 mm beam with 8 mm Fe 500 bars in M25 showed 0.395 kg/m, 388 mm development length and a 1224 mm stirrup, **Use as stirrup bar mark** filled the bar editor with those values, and **Reference → IS standards** listed and filtered the standards. The rules and every standard number are unverified proposals until D-13 is resolved. |
| 2026-12-21 | Adopted standards and IS helpers in the bar editor | A project can adopt standards from the IS list (`ProjectProfile.AdoptedStandards`, optional JSON, no schema change). They are validated against the list, saved with the project and printed as "Standards adopted" on estimate report covers. Three new tests cover validation, saving and reopening, and the report cover. In a scratch build, adopting IS 269:2015 and IS 1786:2008 showed both on the page, and in the bar editor 12 mm Fe 500 bars filled 0.889 kg/m and a flexural lap of 583 mm in M25 took a 3.000 m cutting length to 3.583 m. Reopening the adoption in the app was covered by the save and reopen test, not the running app. |
| 2026-12-22 | Layered room finishes and opening reveals | `RoomFinish.Layers` adds up to 10 named specifications over the same net area, and `WallFinish.RevealDepthMetres` measures reveals from positioned openings (proposed rule D-14). Both are optional JSON with no schema change. Two new tests cover the layer lines, duplicate and blank layers, a 0.9 × 2.1 m door at 0.23 m depth (1.173 m², 1.38 m² with the sill) and depth and opening checks; all 742 tests pass. In a scratch build, a 14 m² floor with a screed layer and a wall with 1.173 m² of reveals saved, and the reviewed estimate carried the wall, its plaster, the reveals, the floor and the screed as five items. |
