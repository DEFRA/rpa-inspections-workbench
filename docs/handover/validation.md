# Validation

Evidence collected in the current Windows development environment. The repository has an uncommitted worktree, so these results do not identify a delivered commit.

## Environment

| Item | Value |
|---|---|
| Machine | Windows developer workstation; OS build not recorded |
| Tools | .NET SDK 11.0.101; Docker CLI 29.7.2; Azure CLI 2.94.1; Bicep CLI 0.46.1 |
| Database or other backing service | No live database or cloud services. Unit tests use seeded in-memory fixtures and mocks; the local host used offline placeholder configuration. |
| Source | Branch `02-cloud-readiness`; worktree contains uncommitted changes. The delivered version is the commit at the tip of the agreed branch. |

## Build and unit tests (criteria 2 and 3)

| Check | Command | Result |
|---|---|---|
| SDK | `dotnet --version` | `11.0.101` |
| Release build | `dotnet build .\RPA.Inspections.Workbench.sln -c Release` | Succeeded, 0 errors, 4 warnings. NU1903 reports a high-severity advisory for transitive `Microsoft.Bcl.Cryptography` 10.0.2 (GHSA-jhxf-6qff-p2jg); see L4. |
| Full Release tests | `dotnet test .\RPA.Inspections.Workbench.sln -c Release --no-build --logger "console;verbosity=normal"` | 287 total: 284 passed, 0 failed, 3 skipped. |
| Focused functional tests | `dotnet test .\RPA.Inspections.Workbench.Tests\RPA.Inspections.Workbench.Tests.csproj -c Release --no-build --filter "FullyQualifiedName~FileServiceTests|FullyQualifiedName~AuthenticationHostTests" --logger "console;verbosity=normal"` | 28 passed, 0 failed, 0 skipped. File-service coverage exercises macro-enabled workbook generation and upload ordering with mocked Blob storage; authentication tests exercise the ASP.NET Core host and authorization pipeline offline. |
| Production container image | `docker build` was attempted with `BUILD_VERSION`, `VCS_REF` and `BUILD_DATE` arguments. | Not built: Docker CLI could not connect to the Docker Desktop Linux engine/daemon. Docker CLI version: 29.7.2. The Dockerfile now declares and stamps the required version, commit and date arguments into OCI labels; see L3. |

Skipped tests: the two SQL Server schema acceptance tests require connection environment variables and a SQL Server target that were not configured. One legacy mail test is skipped because its recipient is redacted and the method is no longer used. These were not runnable safely in this offline environment; downstream SQL acceptance remains open as L2. The full test result and targeted run above are separate runs.

For a future image build, the intended command shape is:

```powershell
docker build `
  --build-arg BUILD_VERSION=<version> `
  --build-arg VCS_REF=<commit> `
  --build-arg BUILD_DATE=<UTC timestamp> `
  --tag rpa-inspections-workbench:<version> .
```

This is a proposed command only, not a successful build command. Do not treat it as version-stamped until the Dockerfile consumes those arguments and emits the corresponding OCI labels, and the image is built from the agreed commit.

## Smoke tests (criteria 4 and 5)

| # | Check | Result | Evidence and limits |
|---|---|---|---|
| S1 | Start the ASP.NET Core application and request its liveness endpoint. | Passed | The built application was started from its project directory with offline placeholder configuration. `GET /health/live` returned HTTP 200. This verifies local startup and liveness only; it does not verify database readiness, sign-in or cloud connectivity. |
| S2 | Exercise the primary workbook-generation function and relevant authorization behavior. | Passed in focused automated tests | The exact focused test command above passed 28/28. Workbook generation preserves the macro-enabled workbook and uploads before marking completion; test storage is mocked and there was no live SQL, Blob Storage or notification. This is functional evidence, not an end-to-end live-service smoke test. |

The local application liveness check did not exercise the production identity provider, database readiness endpoint, external mail, holiday service, Blob Storage, or user-facing workflows against a deployed environment.

## Findings during validation

- The Release build emitted the NU1903 dependency advisory described in L4. No dependency changes were made as part of this handover.
- The production image could not be built because the local Docker engine was unavailable. The Dockerfile now declares version-identifying build metadata, but the image still needs to be built and inspected from the delivered commit. See L3.

## Not run here

- Live Entra authentication, Workbench/People SQL acceptance, Key Vault access, Blob Storage, Microsoft Graph mail, holiday-service connectivity and Application Insights ingestion; see [integrations](./integrations.md) and L2.
- Docker image build or container startup because the Docker Desktop Linux engine was unavailable; see L3.
- `infra\Test-Templates.ps1` and `infra\Test-KeyBootstrap.ps1`: PowerShell 7 (`pwsh`) was unavailable in this environment. The Azure template compilation checks did run; see L5.
- Azure deployment, `what-if`, subscription permissions, private networking, DNS, role assignment propagation, and deployed readiness; these require an approved downstream environment and are not represented by local Bicep compilation.
- Additional browser/assistive-technology accessibility testing beyond the evidence in [the WCAG assessment](../accessibility/wcag-2.2-assessment.md); see L1.

Both `az bicep build --file .\infra\main.bicep --outdir <temporary-directory>` and `az bicep build --file .\infra\app.bicep --outdir <temporary-directory>` succeeded with zero errors and zero warnings. Azure CLI was 2.94.1 and Bicep CLI was 0.46.1. No Azure resource was deployed.

The [WCAG assessment](../accessibility/wcag-2.2-assessment.md) records 28 sampled states and a report-verifier pass: no axe violations at 1280px or 320px, no horizontal overflow in the report, a working skip link, and successful printing. These results validate the assessment report artifact, not WCAG conformance of the application.
