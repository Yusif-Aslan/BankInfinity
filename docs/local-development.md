# Local development

How to run BankInfinity on your machine: the API and the Angular SPA run natively, PostgreSQL and
RabbitMQ run in Docker.

## Prerequisites

- .NET SDK 10 (the exact version is pinned in `global.json`)
- Node.js 22 and npm
- Docker Desktop (also required by the integration tests)
- The EF Core CLI: `dotnet tool install --global dotnet-ef`
- A trusted development certificate for the `https` profile: `dotnet dev-certs https --trust`

## 1. Start PostgreSQL and RabbitMQ

```bash
docker compose up -d postgres rabbitmq
```

Without a `.env` file the containers use the defaults from `docker-compose.yml`: database
`bankinfinity`, user `bankinfinity`, password `change-me`, Postgres on port 5432, RabbitMQ on 5672
(management UI on http://localhost:15672). `appsettings.Development.json` points the API at exactly
these values.

## 2. Apply the migrations

The API never applies migrations itself. Apply them with the EF Core CLI; the design-time factory
reads the connection string from `BANKINFINITY_DESIGN_TIME_CONNECTION`.

PowerShell:

```powershell
$env:BANKINFINITY_DESIGN_TIME_CONNECTION = "Host=localhost;Port=5432;Database=bankinfinity;Username=bankinfinity;Password=change-me"
dotnet ef database update --project src/BankInfinity.Infrastructure --startup-project src/BankInfinity.Api
```

Git Bash:

```bash
export BANKINFINITY_DESIGN_TIME_CONNECTION="Host=localhost;Port=5432;Database=bankinfinity;Username=bankinfinity;Password=change-me"
dotnet ef database update --project src/BankInfinity.Infrastructure --startup-project src/BankInfinity.Api
```

If the API is started first, it simply waits: `/health/live` is healthy at once, `/health/ready`
stays unhealthy, and the API checks for pending migrations every 10 seconds for up to 10 minutes.
Once the schema is current it creates the bootstrap administrator and the demo data, then starts
the job scheduler. After 10 minutes it logs an error and gives up until the next restart.

## 3. Configure secrets

`dotnet run` in the Development environment reads user secrets, which stay outside the
repository. Values in `.env` are used only by the `api` service of `docker compose`;
`.env.example` lists every key.

```bash
cd src/BankInfinity.Api
dotnet user-secrets set "Groq:ApiKey" "<your Groq API key>"
dotnet user-secrets set "Email:SmtpHost" "<your SMTP host>"
dotnet user-secrets set "Bootstrap:AdminEmail" "admin@bankinfinity.test"
dotnet user-secrets set "Bootstrap:AdminPassword" "<a password of your choice>"
dotnet user-secrets set "Bootstrap:AdminFullName" "Local Administrator"
dotnet user-secrets set "DemoData:Enabled" "true"
dotnet user-secrets set "DemoData:Password" "<a password of your choice>"
```

- `Groq:ApiKey` and `Email:SmtpHost` are validated on start; the API refuses to start without them.
  Without a reachable SMTP server, registration and password-reset emails are not delivered.
- Both passwords must meet the registration rules: at least 12 characters with an uppercase letter,
  a lowercase letter and a digit. A weak password stops the API on start with a validation error.
- Leave `Bootstrap:AdminEmail` unset to skip the administrator, and `DemoData:Enabled` unset or
  `false` to skip the demo data.

## 4. Run the API

```bash
dotnet run --project src/BankInfinity.Api --launch-profile https
```

The API listens on https://localhost:7271 (and http://localhost:5155). Swagger UI is at
https://localhost:7271/swagger, health at `/health/live` and `/health/ready`.

## 5. Run the SPA

```bash
cd src/BankInfinity.Web
npm ci
npm start
```

Open http://localhost:4200. The dev server proxies `/api` and `/health` to https://localhost:7271
(`proxy.conf.json`), so the SPA and the API share one origin, as in production.

## Accounts after seeding

Each account is created only if no user with its email exists yet. Restarting the API never
duplicates or changes them.

| Email                                  | Password                  | State                                                                                    |
|----------------------------------------|---------------------------|------------------------------------------------------------------------------------------|
| value of `Bootstrap:AdminEmail`        | `Bootstrap:AdminPassword` | Administrator, active                                                                    |
| `anna.kowalska@demo.bankinfinity.test` | `DemoData:Password`       | Active; Checking PLN 12 450.00, Savings PLN 30 000.00 (2%), Checking EUR 1 200.00, one virtual card, 40 ledger entries over the last 60 days |
| `piotr.nowak@demo.bankinfinity.test`   | `DemoData:Password`       | Active; Checking PLN 3 200.00, transfers with Anna                                       |
| `ewa.zielinska@demo.bankinfinity.test` | `DemoData:Password`       | Pending KYC, no accounts: sign in as the administrator to approve her                   |

The demo addresses do not exist, so the seeder sends no emails and writes no outbox messages.

## Resetting the local database

Stop the API, then remove the Postgres container and its volume and start again:

```bash
docker compose rm --stop --force postgres
docker volume rm bankinfinity_postgres-data
docker compose up -d postgres
```

Apply the migrations again (step 2) and start the API: the administrator and the demo data are
created afresh.
