# Repository structure and restructuring record

The recoverable baseline is commit `f57f342`, tagged `v0.1.0-beta.1`. The branch started from a clean working tree. The WPF production entry point is `Esti.Desktop/App.xaml.cs`. The side-by-side WinUI entry point is `Esti.WinUI/App.xaml.cs`.

## Inventory and relocation plan

| Baseline path | Ownership and consumers | Destination |
| --- | --- | --- |
| `src/` | Domain, application contracts, persistence, reports, desktop hosts and WPF design resources. MSBuild and both installers consume these projects. | Retain project boundaries, project names, and runtime resource names. |
| `tests/`, `tools/`, `samples/` | xUnit unit and integration coverage, developer benchmarks and synthetic SOR import data. | Retain. Installer and UI smoke checks move with their packaging scripts. |
| `installer/` | NSIS, publish, SBOM, checksum and smoke tooling used by maintainers and CI. | `packaging/` |
| `ESTi-brand-kit/` | Original, exported and reference brand resources used by the WPF and WinUI hosts, installer and browser mockup. | `assets/brand/` |
| `Esti_SOR_CSV/` | Local RateCard input for both hosts, tests and browser mockup generation. | Retain input contract. Catalogue redistribution remains an explicit release gate. |
| `prototype/` | Browser workflow reference requested during design. Its generated RateCard data is ignored. | Retain outside production packaging. |
| `docs/` | Maintained architecture, workflow guides, ADRs, release evidence and original references. | Group help under `docs/user/` and active release guidance under `docs/release/`. Preserve original specifications and historical hardening evidence. |
| Repository root and `.github/` | Licence and provenance, contributor entry points, SDK pin, central package versions, MSBuild properties, solution, templates and automation. | Retain. Add repository editor and text conventions. |

## Removal register

No tracked file is approved for deletion in the baseline plan. Retain brand variants with a design or provenance purpose, the two desktop implementations under ADR 0009, licence texts, and historical evidence. Existing local build outputs, application data, and generated prototype data are excluded from Git and remain available locally. Source catalogue rights require a separate maintainer decision before public distribution.
