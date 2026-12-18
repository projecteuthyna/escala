# The site's pages, built from src/web.
FROM node:22-slim AS web
WORKDIR /src
COPY src/web/package.json src/web/package-lock.json src/web/
RUN cd src/web && npm ci
COPY src/web/ src/web/
RUN cd src/web && npm run check && npm run build -- --out /web

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props ./
COPY src/Escala/Escala.csproj src/Escala/
RUN dotnet restore src/Escala/Escala.csproj -r linux-x64
COPY src/Escala/ src/Escala/
RUN dotnet publish src/Escala/Escala.csproj -c Release -r linux-x64 --self-contained false -o /app --no-restore

# Chiseled: no shell or package manager, and it runs as a non-root user.
# ASP.NET Core listens on 8080, which the Container App's ingress targets.
FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled
WORKDIR /app
COPY --from=build /app .
COPY --from=web /web wwwroot

# The commit the image was built from, reported by /healthz.
ARG VERSION=dev
ENV VERSION=$VERSION

EXPOSE 8080
ENTRYPOINT ["dotnet", "Escala.dll"]
