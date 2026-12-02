# Using the current app

ESTI opens editors and workspaces inside its main window. Choose **Back** or press Alt+Left to return to the previous workspace. Windows still provides file pickers and confirmation prompts.

## Create and open a project

1. Select **New project** or press Ctrl+N. Enter a name and any optional project number, location and client.
2. Select **Save project** or press Ctrl+S. Choose a new `.esti` file. ESTI refuses to replace an existing file when creating a project.
3. Use **Open project** or Ctrl+O to reopen a workbook. An older schema 1 workbook is backed up in the same folder before conversion. Keep the resulting `.estibak` file if you need the earlier version.
4. Open **Project details** from the sidebar and choose **Edit project details**. Save or cancel to return to the read-only view. If another copy was saved first, reopen the workbook before applying your changes again.
5. Choose **Projects → Close project** or press Ctrl+W to return to Home. If project details have unsaved changes, choose **No** to keep editing or **Yes** to discard them.

## Inspect a workbook read-only

Choose **Projects → Open as read-only** to inspect project details and estimates or make a backup. Windows files marked read-only open in this mode automatically. The sidebar displays **Read-only**. You can inspect older schema 1 projects this way before upgrading them. To edit a restored copy, open the writable copy normally.

If another save holds the workbook lock, retry when it finishes. If ESTI reports that a record changed, reopen the workbook and review the current values before reapplying your changes.

## Recent projects and Save As

On Home, select a recent entry and choose **Open or locate…**. If the workbook has moved, choose its new location. ESTI checks its project ID. **Archive from list** removes the entry from this computer. Turning off **Remember recent projects** clears the list and disables future recording until enabled again.

In a saved project, choose **Projects → Save project as…** or press **Ctrl+Shift+S** to create and open an independent copy. The copy includes current project details and saved estimates. Choose a new destination filename.

## Work with estimates

Open **Office** to maintain company settings, clients, or contractors. Company settings opens read-only. Choose **Edit company settings** and enter one preparing engineer per line. In **New project**, select the Client and Contractor from their dropdowns to fill their saved directory details. The workbook keeps the details at the time of selection. Enter the project-specific client requisition reference separately. The office directories and preparing engineers are local to the installed or portable copy.

Under **Project details**, expand **Work scope**, **Client details**, **Preparing engineers**, or **Sanction and rates** to enter the profile. Save the project before opening pricing. Estimate exports include the saved profile and measurement detail. Approved reports use the profile recorded when the revision was approved. Client contact details stay in the project profile.

Save the project first. In **Estimates**, choose **New estimate** and enter the name, type and optional purpose. Select the estimate and choose **Open estimate** to work in its item register. **Edit estimate** changes the estimate details. Estimate records save directly to the workbook.

### Measure a work item

1. Expand **Add work item**. Enter package and chapter labels, then choose a custom description, an existing project pin, or **Choose from SOR**. In the SOR picker, search by item code and choose **Use selected work**. ESTI saves that catalogue version as a project pin and returns to the item form. Confirm the compatible quantity template and choose **Add item**.
2. Choose **Add row**. Enter count, dimensions and notes. The column heading shows the default unit. To enter another compatible unit, include a suffix such as `230 mm` or `10 ft`. Select **Deduct** for openings and other deductions.
3. Choose **Save rows**. Review the signed row quantities, diagnostics and net quantity. An incomplete or invalid row suppresses the total. A negative net is flagged for review.
4. Enter an optional formula using `N`, `A`, `B` and `C` for count and the visible input columns in their original template order. Copy a row's **Reference** value to refer to its signed quantity. For example, `ROUND(A*B*C*N, 4)` calculates a masonry volume. Sorting only changes the grid order.
5. Select a starting cell and use **Preview paste** or Ctrl+V for tab-separated data. Apply the preview to save the range as one action. For **Fill down** or Ctrl+D, select at least two cells in one editable column. Use Ctrl+Z or Ctrl+Y on the grid to undo or redo saved changes during the session.

## Back up and restore

1. Save pending project details.
2. Choose **Projects → Create backup** and select a new `.estibak` destination.
3. To recover a snapshot, choose **Projects → Restore backup** and name a new `.esti` file.
4. Open the restored file from the Projects menu. Compare it with your original before deciding which copy to use.

Backups contain committed data. Restoring creates a separate workbook and preserves the original backup. See [workbook compatibility](workbook-format.md) for schema details.

## Publish and pin work definitions

Open **Resources → RateCard** for the local `2026-Q1` catalogue. **Works** expands to **Work items**, **Notes**, and a work category selector. Sub-items show the parent specification and a bold sub-item line. You can pin a work item from a main rate version to a writable project for use in estimates.

Each RateCard category uses its own table columns. Select a column heading to sort and select it again to reverse the order. Numeric rates sort by value and unpriced entries follow the priced entries. Scroll sideways for additional columns, including the wage zones and source references. Column headings stay visible when scrolling the current page vertically.

Choose **Export rates to CSV** from a main version. Edit the rate columns, preserve the headers and all rows, and save as UTF-8 CSV. In **Rate creator wizard**, enter a new year and quarter such as `2026-Q2` and review the changes before creating it. The format accepts Q1 through Q4.

From a saved project, open **Agreement** in the sidebar. Select a contractor and a quarterly base version, add works, and enter rate overrides. Freezing publishes a version such as `2026-Q1-C01-A`, where `C01` is the contractor's code within the project. In WinUI, choose **Start contractor rate revision** to copy those rates into a new draft. The next freeze yields `2026-Q1-C01-B`. Both versions remain available in RateCard while the project is open. Carry the custom base RateCard in the app data directory for the full derived catalogue and CSV export.

Open **RateCard → Work definition library…**. Choose **New definition**, enter the name, unit, catalogue, source and rights, and optionally an edition. Choose **Publish version**. To revise a definition, select its latest published version, edit the fields and publish again.

With a writable project open, select the published version you want and choose **Pin selected version**. The project's **Resources** tab lists its saved snapshots, including their source and rights. Pinning a later version keeps both versions available. A read-only project displays its existing pins.

## Import priced SOR items

Choose **Import SOR CSV…** in the resource library, map the columns, review the preview and import. Search by code prefix and pin an item to the active project. See [CSV format and walkthrough](sor-csv.md).

## Price and issue an estimate

1. From the estimate register, select an item and choose **Review pricing and issue**. ESTI saves pending measurement cells and opens pricing at that item. **Back** returns to the same work item. You can also open **Pricing and issue** directly from the Estimates list. Review amounts or diagnostics for pinned work rates.
2. Select a line to enter a manual rate and reason, or add pinned material, labour and machinery consumption. Enter the unit for a rate with an unspecified billing basis. Set the analysis output basis and add nested rates and markups in order. Choose **Save pricing**.
3. Review the **Abstract** and **Resource statement**. Enter the local approver's name and choose **Approve**. Use **Start next revision** to continue editing. Select an earlier approved revision to see or export its frozen totals.
4. Choose **Export priced** or **Export unpriced**, then select Excel, PDF, CSV or JSON. Draft and approved outputs carry their revision status. Unpriced exports omit rate and amount fields.

## Link measurements from drawings

1. Open **Measurements**, select an item and choose **Drawings and takeoff**. Enter a drawing number and title and import a PDF or ASCII DXF. Importing the same number creates a new embedded version.
2. For DXF, confirm the unit and select a layer or vector entity. For PDF, select a page, enter a known distance in metres, choose **Calibrate 2 points** and click both ends of that distance. Select an extracted vector path or trace along the page image.
3. Choose **Length**, **Area** or **Count**, then **Preview** and **Link to item**. Use a matching measurement template. Select a linked row and reopen the drawing window to review its stored evidence. To update a superseded link, measure the new version and confirm replacement.

## Work with assemblies

In **Measurements**, select an area or volume item and choose **Assembly**. The wall template provides a starting graph. Edit the input values and dependencies, select an output node and preview the result. The **Dependency view** shows each node's unit and value. Select a node to focus its form row. The node tooltips describe the connection shortcuts. **Apply assembly** produces one measurement row and keeps its ID when the graph changes. Undo or redo the change in Measurements. Use **Export template** and **Import template** to share a versioned assembly.

## Review issues and exchange projects

Open **Pricing and issue → Review revisions and tenders** to view approval history, compare two frozen issues or import tender rates. Tender CSV starts with `ItemId,Rate`. Copy item IDs from the approved BOQ, use the issue currency and pricing unit, and enter plain decimal rates. The review flags missing and unmatched entries. **Export review** saves the result as JSON.

Use **Projects → Export project package** to share a saved workbook with embedded drawings, pins and approvals in a single `.estipkg` file. Choose **Restore project package** to validate it and save a new `.esti` file. Use **Export pinned resources** and **Import pinned resources** to exchange only resource definitions and their provenance.
