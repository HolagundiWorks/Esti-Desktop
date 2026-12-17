# ADR 0022 BYLO project files

Accepted for the BYLO Calc desktop companion.

BYLO stores miscellaneous site assessments as local `.bylo` JSON files. Version 1 contains the report cover details, the selected authority ID, and separate keyed input drafts for each authority. The format reuses ESTI's zoning draft values and invariant numeric formatting. A temp file in the destination directory is flushed and then moved over the saved file. Readers reject oversized files and unsupported format versions.

Calculations are regenerated from restored inputs. PDFs capture the latest project cover information together with the last calculation for the selected authority. This keeps portable site assessments independent of ESTI project workbooks and avoids reusing calculation results across rule changes.
