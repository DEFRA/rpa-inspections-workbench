# Developer guide

For developers maintaining the CI Inspections Workbench. This guide describes the checked-in implementation; it is not proof of production readiness.

Start with the [README](../README.md) for configuration, build, test and local-run details. See the [infrastructure handoff](../infra/README.md) for deployment prerequisites, and the [handover package](./handover/README.md) for the latest validation evidence and open items.

## What changed

| Area | Current approach | What this means for maintenance |
|---|---|---|
| Web application and data | ASP.NET Core Razor Pages and MVC, targeting .NET 10; EF Core 10 with SQL Server for Workbench and People data | Keep both context configurations and their existing schemas aligned. Database schema changes are deployment-managed, not applied by application startup. |
| Authentication and authorization | Single-tenant Entra ID sign-in using Microsoft.Identity.Web, secure cookies and explicit app-role policies | Configure four distinct role values and the staff-number audit claim as documented in the [README](../README.md). There is no automatic IDT-role translation or Windows/Negotiate authentication. |
| Inspection workbooks | A shared file-storage abstraction writes generated macro-enabled workbooks to private Azure Blob Storage | Keep generated files off local disk. Upload must complete before a pack is recorded as generated or its notification is sent. The source workbook template is read-only. |
| BCMS reports | The application streams private report blobs referenced by database records; report generation is external | Coordinate changes with the external report producer and preserve its storage/reference contract. |
| Notifications | Microsoft Graph `sendMail` using managed identity | Do not restore SMTP or pickup-directory behavior. Test mail paths with test doubles; verify delivery only in an approved non-production environment. |
| Health and hosting | Container-oriented HTTP health endpoints and trusted forwarded-header handling | `/health/live` checks process liveness; `/health/ready` includes readiness checks such as SQL. Test ingress, TLS termination and trusted proxy settings in the deployment environment. |
| Data Protection | ASP.NET Core keys are persisted to Blob Storage and protected with Azure Key Vault in the configured deployment | Preserve shared key-ring access across replicas and restarts; coordinate key bootstrap and permissions with infrastructure operators. |

## Build and test

Use the .NET SDK capable of targeting `net10.0`. From the repository root:

```powershell
dotnet restore .\RPA.Inspections.Workbench.sln
dotnet build .\RPA.Inspections.Workbench.sln -c Release
dotnet test .\RPA.Inspections.Workbench.sln -c Release --no-build
```

The test project uses NUnit and includes SQLite/in-memory fixtures, mocks and host-level tests. SQL Server schema acceptance tests require explicitly configured test connections; do not point them at production. Some legacy mail coverage is skipped. See [handover validation](./handover/validation.md) for recorded results and skip reasons.

To run the application locally after supplying the required non-production configuration:

```powershell
dotnet run --project .\RPA.Inspections.Workbench\RPA.Inspections.Workbench.csproj
```

The app validates required identity, authorization, SQL connection-string, host and storage settings during startup. A successful build alone does not mean the app can start without configuration or reach its external dependencies. Follow the [README configuration contract](../README.md); never put credentials or real connection strings in source control or command history.

## Code map

| Concern | Main implementation |
|---|---|
| Startup, middleware and health routes | [`Program.cs`](../RPA.Inspections.Workbench/Program.cs) |
| Service registration, configuration checks and authorization | [`ApplicationServices.cs`](../RPA.Inspections.Workbench/Services/ApplicationServices.cs) |
| Workbench and People persistence | [`WorkbenchContext.cs`](../RPA.Inspections.Workbench/DAL/WorkbenchContext.cs), [`PeopleContext.cs`](../RPA.Inspections.Workbench/DAL/PeopleContext.cs) |
| Pack generation and file flow | [`FileService.cs`](../RPA.Inspections.Workbench/Services/FileService.cs), [`BlobFileStorage.cs`](../RPA.Inspections.Workbench/Services/BlobFileStorage.cs) |
| Graph mail and working-day lookups | [`SendService.cs`](../RPA.Inspections.Workbench/Services/SendService.cs), [`HolidayService.cs`](../RPA.Inspections.Workbench/Services/HolidayService.cs) |
| Automated tests | [`RPA.Inspections.Workbench.Tests`](../RPA.Inspections.Workbench.Tests/) |

## Maintenance rules

- Keep database migrations and schema adoption as reviewed deployment operations. `ApplyMigrationsOnStartup` must remain `false`; enabling it intentionally fails startup.
- Keep secrets external. In deployed environments, use managed identity and the least-privilege permissions described in the [README](../README.md) and [infrastructure handoff](../infra/README.md).
- Preserve the configured staff-number claim and explicit app-role policy contracts. Do not infer role hierarchy or use email/UPN as the audit staff number.
- Keep Blob names request-scoped and private. Do not introduce local-file fallbacks, public blob URLs, or delete/retention behavior without an approved rollout and recovery plan.
- Make changes to workbook generation, storage and notifications with tests that cover ordering and failure behavior. Use mocks or disposable fixtures in automated tests; live side effects need an approved test environment.
- When changing external configuration or deployment behavior, update the [README](../README.md), [infrastructure documentation](../infra/README.md), and relevant [handover integration records](./handover/integrations.md).

## Before handing off a change

Run the Release build and relevant tests, then review the [handover package](./handover/README.md) for current system, integration, accessibility and version-identification gaps. The WCAG evidence is in the [accessibility assessment](./accessibility/wcag-2.2-assessment.md); its findings are not a conformance claim, and the assessment's local scan host/configuration are not included in the current workspace.
