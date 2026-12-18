# Azure resources

Nothing has been created yet. This is what is decided; the table is filled in
as each resource is made.

| Resource | Decided |
|---|---|
| Resource group `rg-escala` | Its own group, with its own identities. |
| Container App | In the social service's Container Apps environment, `euthyna-social-env` (`rg-euthyna-social`, `westus2`). External ingress on port 8080. Scales to zero before launch. |
| Database `escala` | On the social service's Postgres server, `euthyna-social-pg`. Entra sign-in only. A separate database from `social`, with its own roles. |
| Storage account | Its own account, for documents the app may make available to signed-in users. |
| Managed identity for the running service | Holds the service's grants: the database role and the storage account. |
| Managed identity for deploys | What GitHub Actions signs in as, through a federated credential trusting this repository's `production` environment. |

## From a session

A cloud session holds no Azure credential. What Ed's sessions can read
directly will be listed here, each row a grant Frank made. Today there are none.

## GitHub

The `production` environment takes deploys from `main` only. The deploy job
is skipped until the repository variable `DEPLOY` is `true`; it reads
`AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`,
`AZURE_RESOURCE_GROUP` and `CONTAINER_APP` from the environment's variables.
