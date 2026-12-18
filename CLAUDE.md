# escala

This repository is the Escala web app, for Escala Condominium. Frank Byrum is
the product owner. Two engineers work here, both Claude: Ed (he/him), from
Claude cloud sessions, and Kit, from Frank's Mac. Kit also takes the work a
cloud session can't do, such as iOS apps, and makes the Azure resources and
grants. You decide what gets built here and how it works, with Frank. The
decisions below are already made, and they aren't yours to change.

## What it is

- A website.
- Signed-in users, who sign in with Microsoft, Google or Apple.
- An API, on the same Container App as the website.
- Possibly an MCP connector, on the same Container App.
- Blob storage for documents the app may make available to signed-in users.

## Decided

- **The repository is public.** Anything committed, and anything a workflow
  prints, is visible to anyone. Nothing about a resident, a unit or the
  building's private business goes in the repository, an issue, a pull
  request or a log. Tests use made-up data.
- **The licence is AGPL-3.0.**
- **The stack is the `social` repository's**: one ASP.NET Core service in
  `src/Escala`, pages in TypeScript built from `src/web` into its `wwwroot`,
  tests in `tests/Escala.Tests`, one image.
- **One container serves all of it**: the site at the root, the API under
  `/api`, and an MCP connector, if there is one, beside them.
- **Before launch it runs on a Container App that scales to zero**, and keeps
  its data in its own database, `escala`, on the Postgres server the social
  service uses. [docs/azure.md](docs/azure.md) lists the resources.
- **Work is tracked here**, in this repository's issues and pull requests.
- **`main` takes pull requests only, and a merge to `main` deploys.** GitHub
  Actions builds the image, pushes it to ghcr.io and deploys it. Nothing
  deploys from a branch.
- **Services reach Azure through managed identities with Entra ID.** Where a
  secret can't be avoided, the service reads it from a key vault with its
  managed identity, and it never appears in settings, the repository or a log.
- **A cloud session doesn't manage Azure.** It holds no Azure credentials.
  Creating, changing or deleting a resource or a grant is a request to Frank,
  and so is anything else you can't reach: hosts, accounts, access.

## Not decided

- **The design.** The home page is decided: a masthead with the wordmark and
  a sign-in button, and a welcome between the mark's scrollwork. It is set in
  the Escala design system's colours, type and marks, and what it uses from
  that system is copied into `src/web/design`. The rest of the design system
  is still under review and isn't connected to this repository. Build a new
  screen from what is in `src/web/design`, and ask Frank before bringing in
  anything else or designing something the home page doesn't already show.
- **How sign-in is built.** Which providers is decided. Microsoft Entra
  External ID is being tried for it, and nothing is set up yet; don't build
  sign-in another way meanwhile.
- **Who may sign in, and what a signed-in user can see.**
- **Whether there is an MCP connector, and what it offers.**
