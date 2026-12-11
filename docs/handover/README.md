# Handover package: CI Inspections Workbench

This package records the current evidence and remaining work for downstream testing. Statuses use the agreed Definition of Done vocabulary: `Met`, `Met, with open items`, and `Not met`. Criteria are graded against the supplied wording, including its qualifiers.

| # | Criterion | Status | Evidence and notes | Open items |
|---|---|---|---|---|
| 1 | Code modernization | Met | The modernized ASP.NET Core/.NET 10 source is available in this repository on the current `02-cloud-readiness` branch. The root [README](../../README.md) describes the EF Core mappings, Razor Pages, identity, storage and deployment changes. The worktree currently has uncommitted changes; see criterion 10. | None |
| 2 | Build validation | Met, with open items | `dotnet build .\RPA.Inspections.Workbench.sln -c Release` succeeded with 0 errors. It emitted four warnings, including NU1903 for transitive `Microsoft.Bcl.Cryptography` 10.0.2; the production image was not built because the Docker engine was unavailable. See [validation](./validation.md). | L3 (image build), L4 (dependency advisory) |
| 3 | Unit testing | Met | `dotnet test .\RPA.Inspections.Workbench.sln -c Release --no-build --logger "console;verbosity=normal"`: 284 passed, 0 failed, 3 skipped (287 total). The two opt-in SQL acceptance tests need configured SQL Server connections; the legacy mail test is skipped because its recipient is redacted and the method is no longer used. | L2 (SQL acceptance) |
| 4 | Functional validation | Met, with open items | Targeted file-service and application-host tests passed 28/28. They exercise macro-enabled workbook generation and authentication/page flows using seeded test data and a storage stand-in. This relies on the DoD qualifier **“where technically feasible”**; it does not prove live SQL or Azure integration. See [validation](./validation.md). | L2 (live integrations) |
| 5 | System validation | Met, with open items | The Release application started locally with offline placeholder configuration; `GET /health/live` returned HTTP 200. This is **“preliminary execution”** only: no SQL database or cloud credentials were configured. See [validation](./validation.md). | L2 (live services) |
| 6 | Dependencies and integrations | Met, with open items | The integration inventory records configuration, local evidence and downstream checks. Both Bicep entry points compile locally. This relies on **“where feasible”**; live external connectivity and Azure deployment were not performed. See [integrations](./integrations.md). | I1-I11 (integration checks), L2 (live systems), L5 (infra scripts) |
| 7 | Accessibility | Met, with open items | The 28-state WCAG 2.2 AA assessment, scan results, verdicts, summary and verified HTML report are in [docs/accessibility](../accessibility/wcag-2.2-assessment.md). The 51% figure is a progress measure (28/55 pass or not applicable), not a conformance claim; the assessment finds 15 failing criteria. Independent testing remains with Defra/Atos. | WCAG-001–WCAG-013, L1 |
| 8 | Defect handling | Met, with open items | The 15 accessibility findings are fully inventoried and consolidated into WCAG-001 through WCAG-013, with impact and proposed disposition in [known limitations](./known-limitations.md). No modernization-attributable defect is left undocumented; issue origin is explicitly recorded as unknown rather than inferred. Independent defect-disposition decisions remain downstream. | L1 (WCAG-001-WCAG-013) |
| 9 | Handover package | Met | This folder contains the validation record, dependency inventory and limitations. Application configuration/run guidance is in the [root README](../../README.md); infrastructure and deployment guidance is in [infra/README.md](../../infra/README.md). | None |
| 10 | Version identification | Not met | Current branch: `02-cloud-readiness`; the worktree is not clean and no delivered commit exists for this package. The production Dockerfile now accepts `BUILD_VERSION`, `VCS_REF` and `BUILD_DATE` and stamps the three OCI labels, but the image is not yet built and labeled because the Docker daemon is unavailable. The build command and required arguments are in [validation](./validation.md). | L3 |

## How to use this package

1. Review this status table and the [validation evidence](./validation.md).
2. Use the [integration matrix](./integrations.md) to plan downstream acceptance.
3. Assign owners and dispositions for open findings in [known limitations](./known-limitations.md).
4. Read the root README and [infrastructure handoff](../../infra/README.md) before configuring or deploying.

## Definition of Done qualifiers

Rows 4, 5 and 6 rely on “where technically feasible”, “preliminary execution” and “where feasible”, respectively. Their evidence is limited to the local seeded test environment and local template compilation; missing live-environment validation is listed as open work. Row 7 provides available accessibility evidence and explicitly leaves independent testing with Defra/Atos.

## Developer-only actions

Before delivery, a developer must resolve the intended delivery branch, commit the intended source changes, build and identify the production image on an available Docker host, then rerun the checker with `-RequireClean`. The developer provides the delivered commit SHA in the handover message; it must not be stored in this package.
