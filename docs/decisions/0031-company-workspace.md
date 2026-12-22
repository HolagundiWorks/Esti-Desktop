# 0031 · A company folder holds the work

## Context

Both editions opened one project file at a time. Projects, tenders and documents could not be followed across the company.

## Decision

- ESTI and ESTI-Builder open a **company**: a folder with the company profile, clients and contractors, rate lists, numbering,
  the tender register and `company-projects.json`.
- Projects remain separate `.esti` files. Those in the company's projects folder belong to it; others are listed by path.
  Paths inside the company folder are stored relative to it. Removing a project from a company never deletes its file.
- The existing data folder is the first company, so no data moves. Its project list starts from the recent projects, and new
  projects are saved in `Documents\ESTI Projects` or `Documents\ESTI-Builder Projects` (`Data\Projects` when portable).
- The last company is remembered in `company.txt` in the data folder.
- Company pages read the project files and store no copies of their figures.

## Consequences

No workbook schema change. A company folder can be copied to back it up or move it, together with any projects kept outside it.
Company pages open every project, so very large companies may later need a cached index. A company folder is meant for one
person at a time; nothing coordinates two computers writing to it.
