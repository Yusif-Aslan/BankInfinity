FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props global.json ./
COPY src/BankInfinity.Domain/BankInfinity.Domain.csproj src/BankInfinity.Domain/
COPY src/BankInfinity.Application/BankInfinity.Application.csproj src/BankInfinity.Application/
COPY src/BankInfinity.Infrastructure/BankInfinity.Infrastructure.csproj src/BankInfinity.Infrastructure/
COPY src/BankInfinity.Api/BankInfinity.Api.csproj src/BankInfinity.Api/
RUN dotnet restore src/BankInfinity.Api/BankInfinity.Api.csproj

COPY src/ src/
RUN dotnet publish src/BankInfinity.Api/BankInfinity.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
RUN adduser --disabled-password --home /app --gecos "" appuser && chown -R appuser /app
USER appuser

COPY --from=build /app .

EXPOSE 8080
ENTRYPOINT ["dotnet", "BankInfinity.Api.dll"]
