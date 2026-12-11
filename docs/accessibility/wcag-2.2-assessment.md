# WCAG 2.2 Level AA Accessibility Assessment

**Product:** CI Inspections Workbench  
**Assessment date:** 2026-12-10  
**Target:** WCAG 2.2 Level AA  
**Result:** **Does not conform to WCAG 2.2 Level AA**

This assessment covers a sample of 28 browser states on an isolated local test host. It is not a claim about every page, workflow, browser, or assistive technology. WCAG conformance is all or nothing: one failing success criterion means the sampled application does not conform.

## Summary

| Result | Count |
|---|---:|
| Pass | 17 |
| Fail | 15 |
| Not applicable | 11 |
| Not tested | 12 |
| **Criteria met** (pass + not applicable) | **28 of 55 (51%)** |
| States scanned | 28 |

The 51% figure is a progress measure, not a conformance level. If every not-tested criterion passed, the progress measure would be 73%; this is not a conformance claim.

| Level | Pass | Fail | Not applicable | Not tested | Met |
|---|---:|---:|---:|---:|---:|
| A (31 criteria) | 11 | 7 | 7 | 6 | 18 of 31 (58%) |
| AA (24 criteria) | 6 | 8 | 4 | 6 | 10 of 24 (42%) |

## Scope and method

### Areas assessed

| Area | Owner | Control | Result |
|---|---|---:|---|
| Workbench web application: Razor Pages and MVC endpoints, shared layout, styles, scripts, role-specific content and controls | CI Inspections Workbench delivery team | In control | Assessed in 28 states |
| Hosted Microsoft Entra sign-in | Microsoft Entra ID service and tenant identity administrators | Outside control | Not tested |
| Externally generated BCMS HTML reports | External BCMS report producer; specific owner not identified in this repository | Outside control | Not tested |
| Generated inspection workbooks and templates | Workbook/template owner not established in this repository | Outside control | Not tested |

The browser sample covered role-specific home pages; holding search results and empty results; holding details and its email dialog; admin and BCMS pages; one invalid Add Holding submission; authorization denial; authentication errors; and an application error. The state IDs, names, routes and scan evidence are in [the scan results](./wcag-scan-results.json). The original scan configuration is not present in the current workspace.

Production systems, live identity, databases, storage, email delivery and shared records were not used. The local host used offline authentication and seeded disposable test data.

### Test method

- Automated browser scan in Microsoft Edge **158.0.4370.61** with axe-core **4.14.1**.
- 28 states opened successfully; no state-opening errors.
- Keyboard and focus sweep, reflow at 320 CSS pixels, resize-text at 200%, and text-spacing checks.
- Source review of representative Razor markup, the shared layout, styles, scripts, authentication expiry configuration and repository documentation.
- The scanner reported 53 axe WCAG rule violations, 73 failing custom checks, and 2 cross-page review items. Automated results were treated as evidence and judged against the source and criteria.
- No application fixes were made as part of this assessment.

## Failing criteria and issues

| Issue | Criterion(s) | Finding and recommended fix | Owner decision |
|---|---|---|---|
| WCAG-001 | 1.3.1, 4.1.2 | **Form relationships and accessible names:** 82 label/ARIA reference failures across 14 states, plus axe label, select-name and dialog button-name violations. Associate each visible label and error with a unique control; provide names for icon-only controls; correct table semantics and group labels. | No |
| WCAG-002 | 2.4.1 | **Bypass repeated content:** the shared layout has no skip link or main landmark. Add a first-focusable skip link and a main landmark around page content. | No |
| WCAG-003 | 1.4.11 | **Focus and control-boundary contrast:** examples include `#101010` on `#222222` at 1.2:1, `#ffbf47` on white at 1.64:1, and `#bfc1c3` on white at 1.81:1. Select focus-ring and field-boundary colors that meet 3:1 against adjacent colors and remeasure all states. Candidate colors and ratios are recorded in the HTML report. | Yes—visual changes |
| WCAG-004 | 1.4.3 | **Error-text contrast:** `#ff0000` on white measured 3.99:1, below the 4.5:1 minimum. Use an error color that meets the minimum on every background; the HTML report includes a measured candidate. | Yes—color change |
| WCAG-005 | 1.4.4 | **Text zoom:** the shared viewport metadata sets `maximum-scale=1`. Remove the zoom restriction and verify content at 200%. | No |
| WCAG-006 | 1.4.10 | **Reflow:** the holding-details email-dialog state has 378px horizontal overflow at 320 CSS pixels. Replace the fixed-width details layout with responsive content and constrain the dialog to the viewport. Other table-only overflow findings were treated as review items. | No |
| WCAG-007 | 1.1.1 | **Home image alternative:** the cattle image has no `alt` text in all three role-specific home states. Confirm its purpose; provide concise alternative text if informative, or empty alternative text if decorative. | Yes—confirm image purpose |
| WCAG-008 | 2.4.2, 3.1.1 | **Page titles and error documents:** 19 pages share the generic title “CI Inspections Workbench”; two error routes have empty titles. Access-denied, authentication-failed and authorization-denied states lack a language-marked HTML document. Add task-specific titles and proper HTML error documents with `lang="en"`. | Yes—title/error wording |
| WCAG-009 | 2.2.1 | **Authentication timeout:** a 30-minute sliding authentication expiry is configured without a warning, extension path or established draft-preservation mechanism. Warn users before expiry and allow extension, or preserve unfinished work. | Yes—security policy |
| WCAG-010 | 1.3.5 | **Input purpose:** the current-user email field in the holding-details dialog lacks `autocomplete="email"`. Add the appropriate token. | No |
| WCAG-011 | 2.4.11 | **Focus obscured:** nine focused elements were recorded obscured or outside the viewport across Add Holding, its validation state, edit holding and BCMS. Ensure datepicker overlays do not hide focus; retest forward and reverse keyboard navigation. | No |
| WCAG-012 | 2.5.8 | **Target size:** three BCMS “Open Report” links are approximately 80×16 CSS pixels. Increase them to at least 24×24px or provide sufficient spacing. | No |
| WCAG-013 | 3.3.4 | **Inspector deletion:** the Delete action removes and saves a record without confirmation or undo. Add a confirmation identifying the record or provide a reliable undo path. | Yes—interaction change |

Issue details, impacted states, user impacts, effort estimates and proposed fixes are also included in the [HTML report](./wcag-2.2-report.html).

## Criterion results

### Perceivable

| Criterion | Name | Result |
|---|---|---|
| 1.1.1 | Non-text Content | Fail — WCAG-007 |
| 1.2.1 | Audio-only and Video-only (Prerecorded) | Not applicable |
| 1.2.2 | Captions (Prerecorded) | Not applicable |
| 1.2.3 | Audio Description or Media Alternative (Prerecorded) | Not applicable |
| 1.2.4 | Captions (Live) | Not applicable |
| 1.2.5 | Audio Description (Prerecorded) | Not applicable |
| 1.3.1 | Info and Relationships | Fail — WCAG-001 |
| 1.3.2 | Meaningful Sequence | Not tested |
| 1.3.3 | Sensory Characteristics | Not tested |
| 1.3.4 | Orientation | Pass |
| 1.3.5 | Identify Input Purpose | Fail — WCAG-010 |
| 1.4.1 | Use of Color | Pass |
| 1.4.2 | Audio Control | Not applicable |
| 1.4.3 | Contrast (Minimum) | Fail — WCAG-004 |
| 1.4.4 | Resize Text | Fail — WCAG-005 |
| 1.4.5 | Images of Text | Pass |
| 1.4.10 | Reflow | Fail — WCAG-006 |
| 1.4.11 | Non-text Contrast | Fail — WCAG-003 |
| 1.4.12 | Text Spacing | Pass |
| 1.4.13 | Content on Hover or Focus | Not tested |

### Operable

| Criterion | Name | Result |
|---|---|---|
| 2.1.1 | Keyboard | Pass |
| 2.1.2 | No Keyboard Trap | Pass |
| 2.1.4 | Character Key Shortcuts | Pass |
| 2.2.1 | Timing Adjustable | Fail — WCAG-009 |
| 2.2.2 | Pause, Stop, Hide | Not applicable |
| 2.3.1 | Three Flashes or Below Threshold | Pass |
| 2.4.1 | Bypass Blocks | Fail — WCAG-002 |
| 2.4.2 | Page Titled | Fail — WCAG-008 |
| 2.4.3 | Focus Order | Not tested |
| 2.4.4 | Link Purpose (In Context) | Pass |
| 2.4.5 | Multiple Ways | Not tested |
| 2.4.6 | Headings and Labels | Pass |
| 2.4.7 | Focus Visible | Pass |
| 2.4.11 | Focus Not Obscured (Minimum) | Fail — WCAG-011 |
| 2.5.1 | Pointer Gestures | Not applicable |
| 2.5.2 | Pointer Cancellation | Pass |
| 2.5.3 | Label in Name | Not tested |
| 2.5.4 | Motion Actuation | Not applicable |
| 2.5.7 | Dragging Movements | Not applicable |
| 2.5.8 | Target Size (Minimum) | Fail — WCAG-012 |

### Understandable

| Criterion | Name | Result |
|---|---|---|
| 3.1.1 | Language of Page | Fail — WCAG-008 |
| 3.1.2 | Language of Parts | Not tested |
| 3.2.1 | On Focus | Pass |
| 3.2.2 | On Input | Pass |
| 3.2.3 | Consistent Navigation | Pass |
| 3.2.4 | Consistent Identification | Not tested |
| 3.2.6 | Consistent Help | Pass |
| 3.3.1 | Error Identification | Not tested |
| 3.3.2 | Labels or Instructions | Pass |
| 3.3.3 | Error Suggestion | Not tested |
| 3.3.4 | Error Prevention (Legal, Financial, Data) | Fail — WCAG-013 |
| 3.3.7 | Redundant Entry | Not tested |
| 3.3.8 | Accessible Authentication (Minimum) | Not applicable to the Workbench UI; hosted identity is separately not tested |

### Robust

| Criterion | Name | Result |
|---|---|---|
| 4.1.2 | Name, Role, Value | Fail — WCAG-001 |
| 4.1.3 | Status Messages | Not tested |

## Areas outside the team’s control

These areas were not opened, generated, or inspected. All 55 criteria in each area remain not tested; they are not evidence of conformance.

| Area | Owner | What is needed |
|---|---|---|
| Microsoft Entra sign-in | Microsoft Entra ID service and tenant identity administrators | Assess hosted sign-in, MFA, recovery and error flows using an authorized test tenant/account; provide the applicable accessibility conformance documentation if available. |
| BCMS HTML reports | External BCMS report producer; specific owner not identified | Provide a representative report and assess its HTML structure, headings, tables, language, title and alternatives. |
| Excel inspection workbooks and templates | Owner not established in this repository | Provide a representative generated workbook and inspect sheet names, headers, reading order, macro prompts and accessibility. |

## Not tested and limitations

- NVDA, Windows Narrator, voice control and other assistive technologies were not used.
- Only Microsoft Edge was used. Firefox, Chrome, Safari, mobile/touch-only use and magnification tools were not tested.
- Success states, unsaved-change and delete/undo flows, modal close/return-focus behavior, and every form rejection path were not sampled. The invalid Add Holding state is one representative validation state.
- No live Entra sign-in, BCMS report, Excel workbook, email, production service or real customer record was accessed.
- Scanner review findings remain for focus-style combinations, data-table reflow and possible duplicate IDs. These were not silently treated as failures or passes; the criterion results and evidence are recorded in the verdict file.

## Assessment artifacts

- [HTML accessibility report](./wcag-2.2-report.html)
- [Summary JSON](./wcag-2.2-summary.json)
- [Detailed verdicts and issue records](./wcag-assessment.json)
- [Scan results](./wcag-scan-results.json)
- The scan configuration and offline local test-host source are not present in the current workspace. The recorded [scan results](./wcag-scan-results.json) document the sampled states and outcomes.

## Re-running the assessment

The recorded scan results and report are available, but this workspace does not contain the local test host or scan configuration needed to repeat the browser scan. Re-running requires a reviewed offline test host and scan configuration, plus the browser dependencies and WCAG assessment scripts listed by the installed skill. Do not treat the existing report-verifier result as a rerun of the application assessment.

The recorded scan reported 28 states, axe-core 4.14.1 and Microsoft Edge 158.0.4370.61. The report verifier passed: no axe violations at 1280px or 320px, no horizontal overflow in the report, a working skip link, and successful printing.
