# Two images come from this file, one for each container in the Container App:
#
#   --target web   the site's server (Next.js), which the ingress reaches on 8080
#   --target api   the .NET service beside it, reached only on localhost:8081

# ---- web: the site's pages, built from src/web ------------------------------
FROM node:24-slim AS web-build
WORKDIR /src/web
ENV NEXT_TELEMETRY_DISABLED=1
COPY src/web/package.json src/web/package-lock.json ./
RUN npm ci
COPY src/web/ ./
# The surveys the site asks: the pages' tests take the first of them.
COPY data/surveys/ /data/surveys/
RUN npm run check && npm test && npm run build

# The standalone server carries only the modules it uses. It runs as the
# image's own unprivileged user.
FROM node:24-slim AS web
WORKDIR /app
ENV NODE_ENV=production NEXT_TELEMETRY_DISABLED=1 HOSTNAME=0.0.0.0 PORT=8080
COPY --from=web-build --chown=node:node /src/web/.next/standalone ./
COPY --from=web-build --chown=node:node /src/web/.next/static ./.next/static
COPY --from=web-build --chown=node:node /src/web/public ./public

# The commit the image was built from, reported by /healthz.
ARG VERSION=dev
ENV VERSION=$VERSION

USER node
EXPOSE 8080
ENTRYPOINT ["node", "server.js"]

# ---- api: the .NET service ---------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS api-build
WORKDIR /src
COPY global.json Directory.Build.props ./
COPY src/Escala/Escala.csproj src/Escala/
RUN dotnet restore src/Escala/Escala.csproj -r linux-x64
COPY src/Escala/ src/Escala/
RUN dotnet publish src/Escala/Escala.csproj -c Release -r linux-x64 --self-contained false -o /app --no-restore

# Chiseled: no shell or package manager, and it runs as a non-root user. Extra:
# with the time zones, which say what hour it is in Seattle.
# It listens on localhost only: the containers of a replica share one network,
# so the site's server reaches it there and nothing else can.
FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled-extra AS api
WORKDIR /app
COPY --from=api-build /app .
ENV ASPNETCORE_URLS=http://127.0.0.1:8081

# The commit the image was built from, reported by /healthz.
ARG VERSION=dev
ENV VERSION=$VERSION

ENTRYPOINT ["dotnet", "Escala.dll"]
