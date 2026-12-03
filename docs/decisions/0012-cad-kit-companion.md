# 0012 CAD takeoff companion

Date 2026-12-03. Owner ESTI project maintainers. Accepted for the draft takeoff pilot.

Keep CAD commands and versioned takeoff records in TOQ-CAD-KIT and bundle host-specific archives alongside ESTI. Loading the host assemblies into ESTI or writing directly to workbooks would couple the two release and storage lifecycles.

The drawing owns floor, type and occurrence marks and their geometry evidence. CSV exports carry draft quantities with explicit measurement bases. Geometry changes require review before export. The pilot measures gross concrete, masonry with full opening deductions, plan-projected room finishes and steel from supplied bar schedule inputs. Decision D-05 governs adoption of authority-specific rules.

Verify through the CAD kit logic, compile and synthetic host checks. ESTI packages the original host archive with its licence files and records its hash in its SBOM. No workbook migration is needed. See the [implementation plan](../cad-kit-takeoff-plan.md).
