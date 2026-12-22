# ADR 0029: Carbon icons and pictograms as generated path data

Status: accepted (the owner asked for Carbon icons and pictograms and approved the download).

## Context

ESTI follows Carbon visual foundations in native WinUI 3. It had a few hand-transcribed icon geometries. Carbon publishes its artwork as SVG files in the npm packages `@carbon/icons` and `@carbon/pictograms`.

## Decision

- Use `@carbon/icons` 11.94.0 and `@carbon/pictograms` 12.90.0 (Apache-2.0). Their SHA-512 checksums matched the npm registry when downloaded.
- Do not add a Node toolchain or a runtime dependency. `scripts/Import-CarbonIcons.ps1` converts only the named drawings into `src/Esti.WinUI/CarbonIcons.g.cs`. To add one, list its name in the script and rerun it against the extracted packages.
- Ship the Carbon licence in `licenses/` and name the packages in the third-party notices.
