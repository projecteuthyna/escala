# escala

The Escala web app, for Escala Condominium: a website, an API and, in time,
an MCP connector.

It is two services, run as two containers side by side. The site's server
(`src/web`, Next.js) is the one a browser reaches: it draws the pages, and
hands on what is for the API and for sign-in. The .NET service (`src/Escala`)
answers those, keeps the data, and listens on localhost only.

It is early. What is decided and what is still open is in
[CLAUDE.md](CLAUDE.md); the Azure resources are in [docs/azure.md](docs/azure.md).

## Run it

It needs the .NET SDK named in `global.json` and Node 22 or later. Start
each in a terminal of its own:

```sh
dotnet run --project src/Escala --urls http://127.0.0.1:8081   # the API, and sign-in
(cd src/web && npm ci && npm run dev)                           # the site, at http://localhost:5081
```

And the checks:

```sh
dotnet test --solution Escala.slnx
(cd src/web && npm run check && npm test)
```

Or as the images the deploy runs, sharing one network as the containers of
a replica do:

```sh
docker build --platform linux/amd64 --target web -t escala-web .
docker build --platform linux/amd64 --target api -t escala-api .
docker run --rm -d --name escala-web -p 5081:8080 escala-web
docker run --rm -d --network container:escala-web -e ASPNETCORE_ENVIRONMENT=Development escala-api
```

Run like this, the app keeps nothing between restarts and nobody can sign
in: sign-in needs the app's secret for the tenant, which is in the vault
([docs/azure.md](docs/azure.md)).

## The iPhone app

It is in `ios`, with [a README of its own](ios/README.md).

## The Android app

It is in `android`, with [a README of its own](android/README.md).

## Licence

[AGPL-3.0](LICENSE).
