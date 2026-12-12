FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY .editorconfig Directory.Build.props Directory.Packages.props global.json ./
COPY src/BankInfinity.Domain/BankInfinity.Domain.csproj src/BankInfinity.Domain/
COPY src/BankInfinity.Application/BankInfinity.Application.csproj src/BankInfinity.Application/
COPY src/BankInfinity.Infrastructure/BankInfinity.Infrastructure.csproj src/BankInfinity.Infrastructure/
COPY src/BankInfinity.Api/BankInfinity.Api.csproj src/BankInfinity.Api/
RUN dotnet restore src/BankInfinity.Api/BankInfinity.Api.csproj

COPY src/ src/
RUN dotnet publish src/BankInfinity.Api/BankInfinity.Api.csproj -c Release -o /app --no-restore

# Debian rather than Alpine: the lock file resolves the glibc builds of the native optional
# packages (esbuild, rollup, lightningcss) that the Angular build loads.
FROM node:22-bookworm-slim AS web
WORKDIR /web

COPY src/BankInfinity.Web/package.json src/BankInfinity.Web/package-lock.json ./
RUN npm ci

COPY src/BankInfinity.Web/ ./
RUN npm run build

FROM build AS migrator-build
RUN dotnet tool install dotnet-ef --version 10.0.15 --tool-path /tools
RUN /tools/dotnet-ef migrations bundle \
    --project src/BankInfinity.Infrastructure/BankInfinity.Infrastructure.csproj \
    --startup-project src/BankInfinity.Api/BankInfinity.Api.csproj \
    --configuration Release \
    --self-contained \
    --target-runtime linux-x64 \
    --output /migrator/efbundle

# Applies pending migrations and exits; the connection string comes from
# BANKINFINITY_DESIGN_TIME_CONNECTION, read by the design-time DbContext factory.
FROM mcr.microsoft.com/dotnet/runtime-deps:10.0 AS migrator
WORKDIR /migrator
USER $APP_UID

COPY --from=migrator-build /migrator/efbundle .

ENTRYPOINT ["./efbundle"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
USER $APP_UID

COPY --from=build /app .
COPY --from=web /web/dist/BankInfinity.Web/browser ./wwwroot

EXPOSE 8080
ENTRYPOINT ["dotnet", "BankInfinity.Api.dll"]
