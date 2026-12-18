# escala

The Escala web app, for Escala Condominium: a website, an API and, in time,
an MCP connector, served from one container.

It is early. What is decided and what is still open is in
[CLAUDE.md](CLAUDE.md); the Azure resources are in [docs/azure.md](docs/azure.md).

## Run it

It needs the .NET SDK named in `global.json` and Node 22 or later.

```sh
(cd src/web && npm ci && npm run build)   # the site's pages, into src/Escala/wwwroot
dotnet run --project src/Escala           # the site at /, the API under /api
dotnet test --solution Escala.slnx
```

Or as the image the deploy runs:

```sh
docker build --platform linux/amd64 -t escala .
docker run --rm -p 8080:8080 -e ASPNETCORE_ENVIRONMENT=Development escala
```

Run like this, the app keeps nothing between restarts and nobody can sign
in: sign-in needs the app's secret for the tenant, which is in the vault
([docs/azure.md](docs/azure.md)).

## Licence

[AGPL-3.0](LICENSE).
