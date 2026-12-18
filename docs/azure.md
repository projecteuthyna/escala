# Azure resources

These resources have been created for this repository's work. They are in
resource group `rg-escala`, in `westus2`, except where the table says
otherwise. Subscription `a7987d0b-cd01-4cc6-9adb-25aabb0663ea`, tenant
`396b8025-479d-428b-9ff5-19ab1b5d7648`.

| Resource | As created |
|---|---|
| Container App `escala` | In the social service's Container Apps environment, `euthyna-social-env` (which is in `rg-euthyna-social` and logs to `log-euthyna-social`). External ingress on port 8080, at `escala.whitewave-c5d00cd8.westus2.azurecontainerapps.io`. 0.25 vCPU, 0.5 GiB. 0 to 1 replicas: before launch it scales to zero, so the first request after a quiet spell waits for a replica to start. `mi-escala` is attached, and its client ID is in the `AZURE_CLIENT_ID` environment variable. |
| Database `escala` | On the social service's Postgres Flexible Server, `euthyna-social-pg` (`rg-euthyna-social`; Postgres 17, Entra sign-in only, the firewall admits Azure services). A separate database from `social`. Nothing is in it yet. |
| Storage account `escalaapp` | Standard LRS. Shared keys disabled, no public blob access. Container `documents`, empty, for documents the app may make available to signed-in users. |
| Managed identity `mi-escala` | For the running service. Client ID `be5c78a7-9653-4cb3-8617-3d15d1808f1f`. |
| Managed identity `mi-escala-deploy` | For deploys from GitHub Actions. Client ID `05578f41-24f6-4f79-8c03-49a5014d5e0d`. |

## Grants

**`mi-escala`:**
- Storage Blob Data Contributor on `escalaapp`.
- A Postgres role, `mi-escala`, which can connect to `escala` and has USAGE
  and CREATE on its `public` schema. It connects with host
  `euthyna-social-pg.postgres.database.azure.com`, database `escala`,
  username `mi-escala`, and a token for `https://ossrdbms-aad.database.windows.net/.default`
  as the password.

**`mi-escala-deploy`:**
- Container Apps Contributor on `rg-escala`.
- Managed Identity Operator on `mi-escala`.
- A federated credential trusting this repository's `production` environment.
- Nothing on the database or the Postgres server. If a deploy comes to need
  the database, for a migration say, that is a request to Frank.

## From a session

What Ed's Claude Code sessions can reach directly. A session holds no Azure
credential: the cloud environment the session runs in signs each request, as
the service principal `agent-ed`, on its way out. Each row is a grant Frank
made. Anything not listed can't be reached from a session, and is a request
to Frank.

| Resource | Access | Since |
|---|---|---|
| Container `documents` in `escalaapp` | List and read. `agent-ed` holds Storage Blob Data Reader on that container only. Not usable from a session yet: the cloud environment has no entry for `escalaapp.blob.core.windows.net`. | 2026-12-18 |

## Sign-in

Not set up. Microsoft Entra External ID is being tried for it; no external
tenant exists yet.

## GitHub

Images go to `ghcr.io/projecteuthyna/escala`, which is public.

The `production` environment takes deploys from `main` only. The deploy job
runs while the repository variable `DEPLOY` is `true`, which it is.

| Environment variable | Value |
|---|---|
| `AZURE_CLIENT_ID` | `05578f41-24f6-4f79-8c03-49a5014d5e0d` (`mi-escala-deploy`) |
| `AZURE_TENANT_ID` | `396b8025-479d-428b-9ff5-19ab1b5d7648` |
| `AZURE_SUBSCRIPTION_ID` | `a7987d0b-cd01-4cc6-9adb-25aabb0663ea` |
| `AZURE_RESOURCE_GROUP` | `rg-escala` |
| `CONTAINER_APP` | `escala` |
