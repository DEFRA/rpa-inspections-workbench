# Operator guide: Azure Container Apps

For teams moving the CI Inspections Workbench from an IIS/Windows deployment to the supplied Linux container on Azure
Container Apps (ACA). Use the [README](../README.md) for the configuration contract and local commands, the
[infrastructure handoff](../infra/README.md) for the Bicep stages, and the [developer guide](./developer-guide.md) for
implementation details.

**Status:** Azure deployment has not been verified. This is a runbook for the receiving team's deployment and
acceptance, not a claim that the environment, alerts or recovery procedures exist. The infrastructure handoff states
that no regional, quota, Azure Policy, what-if, cost, recovery, compliance or deployed-runtime checks have been
performed. No CI/CD pipeline is part of this repository (decision D-16 in the infra README: keep existing CI/CD).

## What the service is

The Workbench is an ASP.NET Core Razor Pages and MVC application on .NET 10, using EF Core 10 with SQL Server for two
databases: **Workbench** (nine `IW` tables) and **People** (`OLA.People`, `OLA.Locations`, `OLA.Managers`, externally
owned). Staff sign in with Entra ID; roles come from four app roles. It generates macro-enabled inspection workbooks
(stored in private Blob Storage), serves BCMS report downloads from Blob Storage, and sends a notification email through
Microsoft Graph. See the [README](../README.md) for details.

## The operating model has changed

| IIS/Windows habit | Container Apps equivalent |
|---|---|
| Windows authentication and IDT SQL roles | Entra ID sign-in with four app-role values. Windows/Negotiate and IDT roles are no longer used, and nothing is migrated automatically. |
| Connection strings and credentials on the server | Connection strings are Key Vault secrets, read at startup; Azure services are reached with a user-assigned managed identity (UAMI). |
| Files and UNC paths for generated packs, SMTP relay and pickup directory | Private Blob Storage container for packs and BCMS reports; Microsoft Graph `sendMail`. There is no local-file fallback. |
| Replace files on the server | Build and test an image, push it to the registry and deploy it by immutable digest. Local container changes are disposable. |
| Schema updated at deployment | Schema adoption and migrations are deployment-managed. `ApplyMigrationsOnStartup` must stay `false`; `true` fails startup. |
| Cookie keys on disk | Shared Data Protection key ring in Blob Storage, wrapped by a Key Vault key. |

## Deployment topology

The infra is split into two Bicep stages that both target an **existing** resource group (the receiving team owns
resource-group creation, subscription selection and permissions).

| Stage | File | What it creates |
|---|---|---|
| Foundation | [main.bicep](../infra/main.bicep) | VNet with an `aca` subnet and a `private-endpoints` subnet; user-assigned identity (`<prefix>-<env>-id`); Azure Container Registry (public access disabled); Key Vault (public access disabled); a StorageV2 account (shared-key access off, public access disabled) with two private containers, the key-ring container and `workbench-files`; Azure SQL logical server (Entra-only authentication, public access disabled) with **two** serverless databases (Workbench and People); Log Analytics, Application Insights and an Azure Monitor private link scope; and an **internal** ACA environment with a `Consumption` workload profile. **No application starts.** |
| Activation | [app.bicep](../infra/app.bicep) | A single container app `<prefix>-<env>-app` (container `web`, single active revision), external ingress onto the internal environment network, HTTPS only (insecure disallowed), target port 8080; pulls the image from ACR by the identity; HTTP scale rule; role assignment for the identity on the `data-protection` Key Vault key; platform diagnostics to Log Analytics. |

Private endpoints are created for SQL, Key Vault, Blob and the registry, and for Azure Monitor. Foundation outputs
(`applicationOrigin`, `signInCallback`, `signOutCallback`, `sqlServerHost`, `dataProtectionBlobUri`, and others) feed
later steps.

Application inputs (image repository and digest, Entra IDs, role values, container size, replica bounds and others)
are listed in the infra README under "Required application inputs". The parameter examples
([foundation](../infra/main.parameters.example.json), [application](../infra/app.parameters.example.json)) are
deliberately incomplete: `null` means unknown. Copy them outside Git and supply every value.

Items the infra README marks **PENDING** (not decided): the IaC tool (D-07), the region, the SQL administrator
identity, a cost ceiling (D-12), DR/RPO-RTO targets (D-13), the Exchange Online sending mailbox, the
`bank-holidays` service URL, and image publishing / CI/CD.

## Required configuration

Names only; values are supplied by the platform and identity teams. Environment variables use `__` in place of `:`.
`app.bicep` sets the settings marked "Bicep"; the README is the contract for all of them.

| Setting | Notes |
|---|---|
| `ASPNETCORE_ENVIRONMENT`, `ASPNETCORE_HTTP_PORTS` | Bicep sets `Production` and `8080`. The image also sets `ASPNETCORE_URLS`. |
| `AllowedHosts` | Bicep sets the app's FQDN. Explicit host names, separated by semicolons; no wildcards, schemes, ports or paths. Defaults to `localhost`. |
| `AzureAd__Instance`, `AzureAd__TenantId`, `AzureAd__ClientId`, `AzureAd__ClientSecret`, `AzureAd__CallbackPath` | Single-tenant Entra sign-in. In Bicep, `AzureAd__ClientSecret` is a Container Apps secret that references the Key Vault secret named by `entraClientSecretName`. `AzureAd__CallbackPath` is `/signin-oidc`. |
| `Authorization__BasicAccessRole`, `Authorization__AdminRole`, `Authorization__SuperUserRole`, `Authorization__BcmsRole` | Four distinct app-role **values**. |
| `Identity__AuditNameClaimType` | The exact raw claim type that carries the staff number (see Entra setup below). |
| `KeyVault__VaultUri`, `KeyVault__ManagedIdentityClientId` | Required for Key Vault loading. A blank vault URI means the provider is not added. |
| `ConnectionStrings--WorkbenchContext`, `ConnectionStrings--PeopleContext` | **Key Vault secret names**, not environment variables. Both must exist and be non-empty. `app.bicep` deliberately does not set them. |
| `BlobStorage__ServiceUri`, `BlobStorage__ContainerName`, `BlobStorage__ManagedIdentityClientId` | Bicep sets them; the container name is `workbench-files`. |
| `Mail__Enabled`, `Mail__ManagedIdentityClientId`, `Mail__SenderMailbox` | `Mail__Enabled` is `false` unless `mailEnabled` is set. |
| `Workbench__BaseUrl` | Public HTTPS URL for the "Click Here" link in the pack email. Empty sends the email without a link; a non-http(s) value fails the send. The FQDN is known only after the first deployment, so set it on a second deployment unless a custom domain is used. |
| `HolidayService__WorkingDaysUrl` | Required by `app.bicep`. The default in `appsettings.json` is an on-premises URL that the infra README says is not reachable from Azure. |
| `ReverseProxy__KnownIPNetworks__0` (or `ReverseProxy__KnownProxies__<n>`) | Trusted forwarded-header sources; wildcards are rejected. Bicep sets the ACA subnet prefix. |
| `HttpsRedirection__HttpsPort` | Bicep sets `443`. |
| `DataProtection__Enabled`, `DataProtection__BlobUri`, `DataProtection__KeyIdentifier`, `DataProtection__ApplicationName`, `DataProtection__ManagedIdentityClientId` | See "Data Protection key bootstrap". |
| `APPLICATIONINSIGHTS_CONNECTION_STRING`, `Telemetry__ManagedIdentityClientId` | See "Telemetry". |
| `ApplyMigrationsOnStartup` | Leave `false`. |

Startup validates configuration before services are registered: invalid or missing required settings, invalid host
names or HTTPS ports, and unparseable SQL connection strings stop the app. Key Vault loading errors also stop startup,
with no fallback. Secrets are read once at startup, so restart the app (a new revision) after rotating them.

`appsettings.Production.json`, `appsettings.SIT.json` and `appsettings.UAT.json` are empty (`{}`): all
environment-specific values come from outside the image.

## Identity and permission checklist

| Need | Requirement (source) |
|---|---|
| Registry pull | The identity has `AcrPull` on the registry (`main.bicep`). |
| Key Vault secrets | `main.bicep` assigns the identity `Key Vault Secrets User` on the vault. The README says to grant `Key Vault Reader` and `Key Vault Secrets User` (vault-scoped list/get). Whether `Key Vault Reader` is also assigned has not been reconciled; confirm it during acceptance. |
| Data Protection wrap/unwrap | `app.bicep` assigns the identity role definition `e147488a-f6f5-4113-8e2d-b22465e65bf6` on the `data-protection` key (`Test-Templates.ps1` asserts this assignment). |
| Blob Storage | `main.bicep` assigns `Storage Blob Data Contributor` on the key-ring and `workbench-files` containers. |
| Application Insights | `main.bicep` assigns the role with ID `3913510d-42f4-4e42-8a64-420c390055eb` (Monitoring Metrics Publisher) on the Application Insights resource. |
| SQL | The DBA runs [Grant-DatabaseAccess.sql](../infra/Grant-DatabaseAccess.sql); see below. |
| Mail | The identity's service principal needs the Application `Mail.Send` role scoped to one mailbox through Exchange Online RBAC for Applications; do not also grant an unscoped Graph `Mail.Send`. Outbound HTTPS to `graph.microsoft.com` is needed. Keep `mailEnabled` `false` until this exists. The mailbox is **PENDING**. |

### SQL grants

Run [Grant-DatabaseAccess.sql](../infra/Grant-DatabaseAccess.sql) once per environment and **once per database
(Workbench and People)**, as the Entra SQL administrator, not as the runtime identity. Replace the
`<managed-identity-name>` placeholder with the identity resource name (the script throws if you do not). It creates the
user `FROM EXTERNAL PROVIDER` if missing and adds `db_datareader` and `db_datawriter`. It does not grant DDL or
`db_owner`, and readiness needs no extra permission. The script ends with a query that lists the identity's roles.

The runtime identity has data access only. Schema and migrations are released separately by the DBA or a pipeline;
nothing in the Bicep creates schema or users. The README requires `Encrypt=True;TrustServerCertificate=False` in the
approved connection strings.

Connection-string format given in the infra README, for the two Key Vault secrets:

```text
Server=tcp:<sqlServerHost>,1433;Database=<databaseName>;Authentication=Active Directory Managed Identity;User Id=<managedIdentityClientId>;Encrypt=True;TrustServerCertificate=False;
```

`User Id` is the identity's client ID. Use the `sqlServerHost`, `sqlDatabaseName`/`peopleDatabaseName` and
`managedIdentityClientId` outputs.

> Documentation conflict: the infra README and the comment block in `Grant-DatabaseAccess.sql` describe an EF6
> `System.Data.SqlClient` gap and an EF6-to-6.5.2 upgrade, while the README and the developer guide describe EF Core 10
> with `Microsoft.Data.SqlClient`. This guide follows the README and the project's current references. Whether the
> managed-identity connection string works against the deployed SQL server has not been verified.

## Entra setup: app registration and app roles

[New-WorkbenchEntraRegistration.ps1](../infra/entra/New-WorkbenchEntraRegistration.ps1) is run by the identity team after
`az login`, with permission to create app registrations. It prints a plan by default and creates nothing until `-Apply` is
given:

```powershell
./infra/entra/New-WorkbenchEntraRegistration.ps1 -DisplayName '<name>' -ApplicationOrigin 'https://<app-host>'
./infra/entra/New-WorkbenchEntraRegistration.ps1 -DisplayName '<name>' -ApplicationOrigin 'https://<app-host>' -Apply
```

What the script does with `-Apply`:

- Creates a single-tenant (`AzureADMyOrg`) registration with implicit grant disabled (authorization code flow), the
  redirect URI `<origin>/signin-oidc`, front-channel logout URL `<origin>/signout-callback-oidc`, and a service
  principal. It refuses to run if an app with that display name already exists.
- Defines four user-assignable app roles. Defaults: `Workbench.BasicAccess`, `Workbench.Admin`, `Workbench.SuperUser`
  and `Workbench.Bcms`; override with `-BasicAccessRole`, `-AdminRole`, `-SuperUserRole` and `-BcmsRole`. The values must
  differ, use only letters, digits, `.`, `_` and `-`, and match the `Authorization__*Role` settings.
- With `-AddUpnClaim`, adds the optional `upn` ID-token claim.
- Prints the tenant ID and client ID. It creates **no secret** and **assigns no users or groups**.

Remaining manual steps (also from the script's output): create a client secret and store its value in the Key Vault
secret named by `entraClientSecretName` (`AzureAd--ClientSecret` is the README's secret name for this setting), then
assign users or groups to the roles on the enterprise application. The app's host is known only from the foundation
output `applicationOrigin`.

Role behaviour (README):

| Role setting | Required for |
|---|---|
| `BasicAccessRole` | Home |
| `AdminRole` | All Admin actions |
| `SuperUserRole` | Additionally, the Admin bulk-upload POST (which needs **both** Admin and Super User) |
| `BcmsRole` | BCMS actions |

No hierarchy is inferred: Super User does not grant Admin, Admin does not grant Basic Access or BCMS. Holding routes
need only an authenticated user. Forbidden requests redirect to `/Account/AccessDenied`; sign-in failures redirect to
`/Account/AuthenticationFailed`. The sign-in cookie is `__Host-Workbench.Auth` with a 30-minute sliding session, so a
role change needs a new sign-in or session expiry.

**Staff-number claim.** `Identity__AuditNameClaimType` must name a claim that really contains the user's People
`StaffNumber` (or the equivalent domain-qualified account name). Do not use `name`, email, `preferred_username`/UPN or
`oid`. Sign-in fails closed if the claim is missing, duplicated, empty, or does not normalise to an alphanumeric staff
number. The script's `-AddUpnClaim` option only adds the `upn` claim and does not issue a staff-number claim; how the
tenant issues that claim is not documented in this repository. Verify representative users against People and
historical audit records.

## Data Protection key bootstrap

Keys are persisted to the blob named by `DataProtection__BlobUri` and wrapped by the versionless Key Vault key named by
`DataProtection__KeyIdentifier` (`<vault uri>keys/data-protection`), using only the UAMI in
`DataProtection__ManagedIdentityClientId`. With `DataProtection__Enabled=false` the app uses the default local key ring,
which does not survive container replacement and is not shared across replicas. `DataProtection__ApplicationName` must be
stable within an environment and different between environments. Invalid values fail startup.

1. Deploy the foundation. The vault has public access disabled, RBAC enabled and no network bypass.
2. From an approved machine with private DNS and network access to the vault, run
   [Initialize-DataProtectionKey.ps1](../infra/Initialize-DataProtectionKey.ps1) after `az login`. The operator needs Key
   Vault Crypto Officer (or equivalent) at vault scope and permission to read vault metadata:

   ```powershell
   .\infra\Initialize-DataProtectionKey.ps1 -SubscriptionId <guid> -ResourceGroupName <rg> -VaultName <vault> `
     -WrappingKeySize 3072 -WrappingKeyRotationDays 90 -WrappingKeyExpiryDays 180
   ```

   The sizes and days shown are the script's own example values, not approved choices. The size must be 2048, 3072 or
   4096; rotation and expiry must each be at least 28 days with rotation less than expiry.
3. The script verifies the vault settings, creates the RSA key `data-protection` restricted to `wrapKey` and `unwrapKey`
   (or validates an existing one: enabled, unexpired, same size, exactly those operations) and sets the rotation policy.
   It never changes networking, role assignments or an existing key or version. It prints the versioned key ID.
4. Only then deploy `app.bicep`, which grants the identity access to that key. It refers to the existing key and so
   fails if the key does not exist.

Cookie continuity across restarts and replicas, shared key-ring access and rotation behaviour have not been tested.

## Health probes

`Program.cs` maps two anonymous endpoints. HTTPS redirection is skipped for them so platform probes can use HTTP.

| Path | Behaviour | Probe in `app.bicep` |
|---|---|---|
| `/health/live` | No checks run; returns healthy if the process answers. | Liveness: port 8080, 10 s initial delay, 10 s period, 3 s timeout, 3 failures. |
| `/health/ready` | Runs the `ready`-tagged `SqlReadinessHealthCheck`, a real query against the Workbench `Breed` table. It checks only the **Workbench** database, not People, Key Vault, Blob Storage or Graph. | Readiness: port 8080, 10 s initial delay, 10 s period, 5 s timeout, 3 failures. |

Both probes send a `Host` header equal to the app FQDN, which satisfies `AllowedHosts`. The app does not become ready until
the Workbench connection-string secret holds a working value and the database grants are in place.

## Telemetry

`APPLICATIONINSIGHTS_CONNECTION_STRING` (or `ApplicationInsights:ConnectionString`) enables the Application Insights SDK
with its default collection and sampling. No application-specific redaction is applied. With no connection string, the
SDK is not registered. `Telemetry__ManagedIdentityClientId` makes the app authenticate ingestion with that UAMI (the
identity needs Monitoring Metrics Publisher on the resource); the setting without a connection string, or an empty or
invalid value, fails startup. Without it, ingestion needs local authentication enabled. Platform logs go to Log Analytics
through diagnostic settings; Application Insights and Log Analytics have public ingestion and query disabled and are
reached through the Azure Monitor private link scope. No alerts, dashboards or runbooks are defined in this repository.
Whether telemetry actually reaches Application Insights has not been verified.

## Build and publish the image

The [Dockerfile](../Dockerfile) has two stages: `development` (Defra `dotnetcore-development` parent image; restores,
publishes and runs the app with `dotnet watch` through `dev-entrypoint.sh`) and `production` (`dotnetcore` parent image,
`PARENT_VERSION` default `2.1.9-dotnet10.0`). The production stage installs ICU (en-GB culture needs it), copies the
published app, removes write permissions and runs as the non-root `dotnet` user with `dotnet RPA.Inspections.Workbench.dll`,
listening on HTTP 8080 (`PORT` build argument).

```powershell
docker build --target production -t inspections-workbench:local .
# Optional non-secret package source (replaces the configured restore sources):
docker build --target production --build-arg NUGET_SOURCE="https://your-feed/v3/index.json" -t inspections-workbench:local .
```

**Version arguments.** The handover package says the production Dockerfile accepts `BUILD_VERSION`, `VCS_REF` and
`BUILD_DATE` and stamps the `org.opencontainers.image.version`, `.revision` and `.created` labels, and
[validation](./handover/validation.md) gives this intended command shape:

```powershell
docker build `
  --build-arg BUILD_VERSION=<version> `
  --build-arg VCS_REF=<commit> `
  --build-arg BUILD_DATE=<UTC timestamp> `
  --tag rpa-inspections-workbench:<version> .
```

**The checked-in Dockerfile does not declare these three arguments or those labels.** It sets only
`uk.gov.defra.parent-image`, `org.opencontainers.image.title` and `org.opencontainers.image.vendor`. Docker accepts
undeclared `--build-arg` values with a warning, but the image would carry no version, commit or date labels. Do not rely on
them for version identification until the Dockerfile is corrected or another stamping method is agreed. The handover's own
validation notes also say this command is a proposal and that the image has never been built (NU1301 at `dotnet restore`).

Push the image to the registry created by the foundation (`registryLoginServer` output; public access is disabled, so
this needs an approved private-network path), and deploy by immutable `sha256:` digest (`imageRepository` and
`imageDigest` in `app.bicep`), not a tag. The receiving team owns the push. The Dockerfile builds in the production
image only after the development stage has published; it does not run the unit tests as part of the image build (the
`dotnet test` project is restored, but no test command is run).

## Running infra tests

Both scripts need **PowerShell 7+** and do not log in to Azure or deploy.

```powershell
pwsh ./infra/Test-Templates.ps1 -BicepPath '<path-to-bicep>'
pwsh ./infra/Test-Templates.ps1 -BicepPath '<path-to-bicep>' `
  -FoundationParameters '<private path>\foundation.parameters.json' `
  -ApplicationParameters '<private path>\application.parameters.json'
pwsh ./infra/Test-KeyBootstrap.ps1
```

`Test-Templates.ps1` compiles `main.bicep` and `app.bicep`, runs synthetic negative scenarios (network ranges, names,
role and secret-name rules, and the key-role assignment), and with the two optional parameter files validates your values.
`Test-KeyBootstrap.ps1` is an offline test of `Initialize-DataProtectionKey.ps1` and needs no Azure CLI, DNS or modules.

Recorded results: the infra README says both scripts passed under PowerShell 7.7 (27 offline key-bootstrap tests). The
handover [validation](./handover/validation.md) and [known limitations](./handover/known-limitations.md) (L5) say they were
**not run** because `pwsh` was unavailable. These statements conflict, so run both scripts yourself. Both Bicep entry points
compiled with `az bicep build` (zero errors and warnings); compilation does not test RBAC, policy, DNS or quotas.

## First deployment and acceptance checklist

Run these in the receiving team's approved environment with test identities and data; none have been run here.

1. [ ] Parameter files completed outside Git; foundation `what-if` reviewed, then deployed
   (`az deployment group what-if|create ... --template-file .\infra\main.bicep`).
2. [ ] Private DNS resolves SQL, Key Vault, Blob, registry and Monitor endpoints from the bootstrap machine.
3. [ ] Image built from the agreed commit, pushed to the registry; digest recorded; label check done (see the version
   argument gap above).
4. [ ] Entra registration created; client secret stored in Key Vault; users or groups assigned to the four roles.
5. [ ] Data Protection key bootstrapped (`Initialize-DataProtectionKey.ps1`).
6. [ ] `ConnectionStrings--WorkbenchContext`, `ConnectionStrings--PeopleContext` (and the client secret) exist in Key Vault.
7. [ ] DBA has run `Grant-DatabaseAccess.sql` on both databases; the schema has been adopted and compared with the
   mappings, and the opt-in read-only `TestCategory=SqlServerAcceptance` tests passed against both databases (README, "Required
   schema acceptance and rollout").
8. [ ] Application `what-if` reviewed, then `app.bicep` deployed; a revision is running.
9. [ ] `/health/live` and `/health/ready` return healthy through the probes.
10. [ ] Entra sign-in works; the redirect URI matches the app host (sign-in callback `/signin-oidc`, logout
    `/signout-callback-oidc`); each role reaches only its pages (Home, Admin, bulk upload with Admin and Super User, BCMS);
    staff number matches People for representative users.
11. [ ] Cookies survive a restart and work across replicas (Data Protection).
12. [ ] Pack generation uploads a workbook to `workbench-files` under `packs/<guid>/<guid>/...`; download streams it; deleting
    a request removes the blob. Existing files and BCMS report producer are in place (README, "Existing-file rollout is
    mandatory"). A storage retention or lifecycle policy is agreed.
13. [ ] Email: with `Mail__Enabled=false` nothing is sent; after the mailbox and scoped permission exist, a non-customer test
    message is delivered, and the pack email's link uses `Workbench__BaseUrl`.
14. [ ] Working-day calculations work against the approved holiday-service URL.
15. [ ] Telemetry appears in Application Insights; no sensitive data is exposed.
16. [ ] Scale and shutdown behaviour checked against the chosen replica bounds and termination grace period.

## Troubleshooting

| Symptom | Likely cause (from the code or docs) |
|---|---|
| Container exits at startup | A required setting is missing or invalid (role values, tenant, client ID, host names, HTTPS port, SQL connection strings), `ApplyMigrationsOnStartup=true`, or Key Vault could not be read (identity, role, firewall, DNS). Read the console log of the failing revision. |
| Startup error naming `DataProtection:...` | A rule failed: `Enabled` not `true` or `false`; the blob URI, key identifier or application name is invalid; the key identifier carries a version; the client ID is not a GUID. |
| Startup error naming `Telemetry:ManagedIdentityClientId` | Identity set but empty or invalid, or no Application Insights connection string supplied. |
| Startup error naming `ReverseProxy:...` | Wildcard or non-canonical trusted proxy or network values. |
| `/health/ready` unhealthy, `/health/live` healthy | The Workbench database is unreachable or the identity lacks the grant. The message includes the SQL exception text. People is not checked. |
| Probe or all requests rejected | The host name is not in `AllowedHosts`. |
| Redirect loops or HTTP origin in the sign-in redirect | The proxy network is not trusted (`ReverseProxy__KnownIPNetworks__0`), so the original HTTPS scheme is lost. |
| Sign-in redirects to `/Account/AuthenticationFailed` | OIDC failure: check the client secret, redirect URI and tenant. Logging records only a failure code. |
| Sign-in fails after Entra succeeds | The staff-number claim is missing, duplicated, empty or not alphanumeric after normalisation (fails closed). |
| `/Account/AccessDenied` | User lacks the required role assignment, or the app-role values differ from the Entra roles. |
| Users signed out after a restart or between replicas | Data Protection not enabled, or key ring/wrapping key inaccessible. |
| Pack or report download missing or fails | Blob missing returns 404; other storage failures are logged. Check Blob role assignment, private DNS and the stored relative blob name. Windows/UNC paths and URLs in the database are rejected. |
| No pack email | `Mail__Enabled` is false, mailbox or scoped permission missing, or `Workbench__BaseUrl` is not an absolute http(s) URL. The README does not say how failures surface to users; check telemetry. |
| Secret change not picked up | Secrets load at startup; restart. |

## What is NOT verified

- Any Azure deployment, `what-if`, quota, policy, cost, RBAC propagation, private DNS or deployed readiness.
- Building the production image (NU1301 stopped the only attempt), container start-up, and the OCI version labels. The
  Dockerfile does not declare `BUILD_VERSION`, `VCS_REF` or `BUILD_DATE`.
- Live Entra sign-in, claim issuance for the staff number, role assignment, and MFA.
- SQL connectivity with a managed identity, live schema parity, write behaviour and the grants. The two SQL acceptance tests
  were skipped.
- Key Vault, Blob Storage, Data Protection (restarts, replicas, rotation), Graph mail, holiday-service and Application
  Insights ingestion.
- Whether `Test-Templates.ps1` and `Test-KeyBootstrap.ps1` pass (conflicting records above).
- Accessibility conformance: the [WCAG assessment](./accessibility/wcag-2.2-assessment.md) records failing criteria (see
  [known limitations](./handover/known-limitations.md), L1).
- Dependency advisories (NU1903/NU1904 warnings; L4) have not been remediated.
- Alerts, backup/restore and DR procedures, scaling behaviour, and rollback. None are defined in this repository; the README
  says only that rollback restores the previous application deployment and that this version performs no schema operations.
- The `bank-holidays` replacement URL, Exchange mailbox, region, SQL administrator and cost ceiling (all PENDING).

See also the [handover package](./handover/README.md), [integration inventory](./handover/integrations.md), and the
app-local [source and verification gap record](../reports/rpa-inspections-workbench.md).
