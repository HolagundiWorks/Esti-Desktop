# UI and UX audit

The audit covered the WinUI preview, using screenshots of each main page with synthetic demo data at 1140 × 760 on a dark theme. The design system is [Desktop UX](../desktop-ux.md): Carbon tokens, IBM Plex Sans and square corners.

## Resolved

| Issue | Resolution |
| --- | --- |
| Large estimates unusable, then crash (ER-01) | Summaries with rows on demand; one scroller |
| Status text lingered across pages (ER-05) | Cleared on navigation |
| Typing lag on large estimates (ER-04) | Per-item update; debounced pricing |
| Tool windows used a different type scale | Shared shell type ramp, spacing and font (`ToolWindows`) |
| Clipped buttons and centred form fields (earlier in this cycle) | Natural-width button rows; left-aligned form column |
| Menu bar and sidebar structure (earlier in this cycle) | Sidebar groups with icons; RateCard categories in place |

## Open

| Issue | Priority | Note |
| --- | --- | --- |
| Pricing and issue lines use raw decimals (ER-12) | P3 | Tables and reports use Indian digit grouping |
| RA bill abstract needs horizontal scroll at 1140 px | P3 | Fits when maximised |
| SOR parent text quirk (ER-13) | P2 | Data issue |
| No undo or redo in the measurement book | P2 | Unsaved edits are protected by discard prompts |
| Spreadsheet-style keyboard entry (arrow-key cell movement, paste of ranges) is in the WPF baseline but not in the WinUI measurement book | P2 | Tab order works; add grid navigation before WinUI replaces WPF |

## Accessibility

Controls carry automation names, including table inputs, icon buttons and tool windows. Focus moves to the edited item, and status changes are announced through a live region. See the [accessibility audit](../accessibility-audit.md) for the WCAG review.

## Not covered

- High-contrast theme
- Light theme screenshots of the new pages
- 150–200 % scaling
- A full keyboard-only walkthrough
- Screen-reader testing
