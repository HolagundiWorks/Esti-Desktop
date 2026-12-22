# Practitioner workflows: research, redesign and features

December 2026. For ESTI (engineer's office) and ESTI-Builder (contractor).

## How far to trust this

- Forum evidence is thin. Reddit cannot be searched from here, and the threads found (Civil4M, ContractorTalk, Eng-Tips) are
  mostly several years old.
- Much of the India material is from software vendors. Their percentages and delay figures are not used to size anything here.
- Nothing studies estimators with 16 years' experience directly. The section on how they work is **judgement**, supported in
  places. Test it with three to five such people before large changes.

## What people struggle with

| Area | Finding | Source |
| --- | --- | --- |
| Estimating | Estimators keep spreadsheets because the working is visible and adjustable; a tool that hides it is a black box. A silently missed row is the counter-case. | [Eng-Tips](https://www.eng-tips.com/threads/spreadsheets-vs-software.480313/), [ContractorTalk](https://www.contractortalk.com/threads/estimating-software.64202/) |
| Rate analysis | The published schedule is an anchor. Market material and labour differences, cost index and overheads are adjusted on top. | [CPWD DSR guide](https://bidindia.co.in/blog/cpwd-dsr-analysis-of-rates-pricing), [DSR and market rates](https://sitesetu.app/learn/rate-analysis-boq/cpwd-dsr-vs-market-rates) |
| Billing | Bills stall on unsanctioned extra items, quantities not in the measurement book and deviations noticed too late. | [CPWD Works Manual SOP](https://www.ndmc.gov.in/departments/Departments/Finance/nodal_cell/SOP%20to%20CPWD%20Works%20Manual%202019.pdf), [RA bill guide](https://khanals.in/guides/ra-bill-from-measurement-book/) |
| Interiors | Changes agreed verbally or on chat, and low allowances, lose margin and cause disputes. | [Overrun case](https://flutebyte.com/why-interior-projects-go-over-budget-even-after-boq-approval/), [Budget guide](https://www.studiomatrx.org/guides/interior-design-budget-guide-india) |
| Detailing | The bar bending schedule is what both sides check for steel tonnage; issued steel is compared with it. | [Civil4M](https://civil4m.com/threads/bar-bending-schedule-for-a-slab.5010/), [BBS guide](https://sitesetu.app/blog/bar-bending-schedule-bbs-construction-india) |
| Tendering | Missed addenda, quotes that leave out scope, and unwritten assumptions. Time pressure makes each worse. | [Addenda](https://www.skoper.io/blog/handling-addenda-before-bid-day), [Submission review](https://www.uniccm.com/estimate-review-risk-and-tender-submission) |
| Contract terms | Escalation is often barred, GST treatment differs between tenders, and a low bid can require extra security. | [NBCC conditions](https://www.nbccindia.in/pdfData/Tenders/GCC_2026/01_GCC%20contracting%20EPC%20works%202026.pdf), [IIM Lucknow tender](https://iiml.ac.in/sites/default/files/upload/tender/955446870BOUNDARYWALLFINALDRAFT03082026.pdf) |
| Scheduling | Plans decay unless progress is updated on a set rhythm; teams drop back to spreadsheets and short lookaheads. | Weak: vendor and training material only |
| Past jobs | Early and check estimates lean on cost per square metre from earlier, adjusted projects. | [RICS benchmarking](https://www.rics.org/content/dam/ricsglobal/documents/standards/Cost-analysis-and-benchmarking_2nd-edition.pdf) |

## How a seasoned professional works (judgement)

1. **Checks before trusting.** They want any figure opened down to its measurement and rate. ([transparency](https://www.eng-tips.com/threads/spreadsheets-vs-software.480313/))
2. **Starts from a past job**, not a blank form.
3. **Works out of order.** A rate arrives before the drawing; a bill is raised while the scope is still changing.
4. **Manages exceptions.** They already know the process. They need to see what is late, over, unpriced or unsigned.
5. **Finds guidance tiresome.** Help that suits a beginner can slow an expert ([expertise reversal](https://en.wikipedia.org/wiki/Expertise_reversal_effect), evidence from learning research, not from this trade).
6. **Is answerable.** Their name is on the estimate and the bill, so revisions, reasons and approvals matter.
7. **Delegates and reviews.** Much of their time goes on checking someone else's work.
8. **Is interrupted.** Work must resume where it stopped.

## Redesigned workflow

Six rules: exceptions first; any order; never type twice; every figure traceable; change is recorded, not overwritten; the
keyboard and the spreadsheet are first-class.

**ESTI:** Today (what needs me) → new job from a similar job → take-off in any order → price with visible rate working →
review flags and approve → call for tender → compare like with like and award → agreement → deviations as they happen → bill.

**ESTI-Builder:** Today → open tender → bid or no-bid → price from own rates and quotes → record assumptions and exclusions →
submit → won: agreement, programme and material plan from the bid → daily issues and progress → measure once → bill, with
deductions → close out against the bid.

The change from today: the dashboard becomes a work queue, the stage list becomes a guide rather than the way in, and the
record of **change** (deviations, extra items, variations) sits between agreement and bill.

## Already in the apps

Company folder with project, tender and schedule lists; next step per project and **Continue**; winning bid to draft agreement;
pasting measurement rows from a spreadsheet; rate build-up from resources with named mark-ups; frozen, versioned estimates,
rates and agreements; bid remarks and proposed changes; RA bills from the agreement; schedule, purchase orders and stock in
ESTI-Builder.

## Features to add

Effort: S is one focused piece of work, M several, L a module.

| Order | Feature | Edition | Why | Effort |
| --- | --- | --- | --- | --- |
| 1 | **Deviation and extra items**: executed against agreed quantity, warning near the limit, extra items with rate analysis and approval, deviation statement | Both | The main cause of stuck bills | L |
| 2 | **Bill deductions**: retention, TDS, GST, advance recovery, other; net payable and payment received, with ageing | Both | A bill today stops at the work amount | M |
| 3 | **Needs attention**: unpriced items, bids due, late tasks, deviations near limit, bills unpaid, stock to reorder | Both | Exceptions first | M |
| 4 | **Start from a past job**: copy scope, items, specifications and rates from any project; show cost per m² beside earlier jobs | Both | Reuse and sanity check | M |
| 5 | **Where did this come from**: from any amount open its quantity rows, rate build-up, rate version and approver | Both | Trust | M |
| 6 | **Grid editing everywhere**: paste from a spreadsheet into estimate items, rates, order lines and tasks | Both | Speed for experts | M |
| 7 | **Bid sheet**: bid or no-bid note, assumptions and exclusions printed with the bid, addenda acknowledged, margin and what-if | Builder | Tender mistakes | M |
| 8 | **Quote comparison** for materials and subcontractors, with left-out scope marked | Builder | Like-with-like buying | M |
| 9 | **Material plan and reconciliation**: need from the BOQ, ordered, received, issued, theoretical use and wastage; steel against bar schedule | Builder | Leakage | L |
| 10 | **Site variation log**: who asked, when, cost and time, client sign-off, into the next bill | Both | Interiors margin | M |
| 11 | **Interior packages**: room-wise BOQ, allowances and client selections, shop-drawing and approval status | Both | Fit-out work | L |
| 12 | **Lookahead and progress**: three-week view, weekly progress entry, baseline against actual | Builder | Plans that stay current | M |
| 13 | **Review and sign-off**: preparer and checker marks, comment on any line, changes since last revision | ESTI | Delegated work | M |

Start with 1 to 3: they share one source of truth, executed quantity against agreed quantity, and address getting paid.

## To confirm with practitioners

- Do they mostly work item-rate (CPWD or state PWD), lump sum or percentage-rate contracts?
- Which deductions appear on their bills, in what order?
- Is interior fit-out a large enough share to justify item 11?
- Which spreadsheet would they refuse to give up, and why?
