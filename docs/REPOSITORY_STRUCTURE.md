# Repository structure and restructuring record

The recoverable baseline is commit `f57f342`, tagged `v0.1.0-beta.1`. The branch started from a clean working tree with 270 tracked files. The WPF production entry point is `src/Esti.Desktop/App.xaml.cs`. The side-by-side WinUI entry point is `src/Esti.WinUI/App.xaml.cs`. Baseline locked restore and Release compilation passed with zero warnings, and all 122 tests passed.

## Inventory and relocation plan

| Baseline path | Ownership and consumers | Destination |
| --- | --- | --- |
| `src/` | Domain, application contracts, persistence, reports, desktop hosts and WPF design resources. MSBuild and both installers consume these projects. | Retain project boundaries and names. Update the WinUI help filename map with its bundled documents. |
| `tests/`, `tools/`, `samples/` | xUnit unit and integration coverage, developer benchmarks and synthetic SOR import data. | Retain. Installer and UI smoke checks move with their packaging scripts. |
| `cad-kit/` | ARTO CAD Kit, the AutoCAD, BricsCAD and ZWCAD plug-in that is ARTO's only drawing input. Forked from TOQ-CAD-KIT (MIT). It has its own `Directory.Build.props`, builds separately from `Esti.slnx` and ships as a bundle through `-CadKitBundle`. | Retain. See [ADR 0026](decisions/0026-esti-cad-kit-drawing-input.md). |
| `installer/` | NSIS, publish, SBOM, checksum and smoke tooling used by maintainers and CI. | `packaging/` |
| `ESTi-brand-kit/` | Original, exported and reference brand resources used by the WPF and WinUI hosts, installer and browser mockup. | `assets/brand/` |
| `Esti_SOR_CSV/` | Local RateCard input for both hosts, tests and browser mockup generation. | Retain input contract. Catalogue redistribution remains an explicit release gate. |
| `prototype/` | Browser workflow reference requested during design. Its generated RateCard data is ignored. | Retain outside production packaging. |
| `docs/` | Maintained architecture, workflow guides, ADRs, release evidence and original references. | `docs/user/` for help, `docs/release/` for release guidance, `docs/design/` for branding and `docs/architecture/` for catalogues. The established documentation index remains `docs/README.md`. |
| Repository root and `.github/` | Licence and provenance, contributor entry points, SDK pin, central package versions, MSBuild properties, solution, templates and automation. | Root `SUPPORT.md` owns support policy. `scripts/` owns repository checks invoked by CI. |

## Removal register

The tracked changes comprise relocations, reference updates and new repository checks. There were no verified disposal candidates. The identical WinUI lockfiles are retained because normal restore and installer restore select different paths. The two desktop implementations serve separate distribution roles under ADR 0009. The prototype remains a workflow reference. Existing local build outputs, application data and generated prototype data remain local. The tracked tree contains no installer, ZIP, binary DLL or workbook output.

## Validation record

- A fresh local clone of `ff46f6a` passed locked restore, Release solution and benchmark builds with zero warnings, and all 122 tests. The benchmark harness compiled. The browser mockup generator produced its ignored RateCard data.
- The WinUI portable smoke test exercised app startup, Quick start, About, Company settings, branded catalogue selection, RateCard, Notes and appearance. The archive contained all 13 help topics and the expected logo and font assets.
- Both catalogue-free installers passed checksum, install, startup, repair, uninstall and synthetic file preservation checks. Their SBOMs list 31 WPF components and 33 WinUI components and both passed the declared-licence check.
- Local Markdown path and casing checks passed. A scoped credential-pattern scan found no matches in the tracked tree or reachable Git history. The NuGet advisories query returned no vulnerable packages from its configured source.
- Source catalogue and native redistribution terms, publisher signing and hosted workflow execution remain release gates. The NSIS builds use the existing product version metadata and emit the pre-existing warning for missing legal copyright metadata.
