# Deployment to Azure

How to host BankInfinity in Microsoft Azure. Everything lives in one resource group,
`rg-bankinfinity`, which the **Deploy** workflow creates and the **Teardown** workflow deletes.
Both workflows run only when you start them by hand from the GitHub **Actions** tab.

This guide assumes you have never done this before. Do steps 1 to 6 once, then use steps 7
and 10 whenever you want the app online or offline.

## What gets deployed

| Resource | Name | Purpose |
| --- | --- | --- |
| Container app | `bankinfinity` | One container serving the API and the Angular SPA on the same origin. External HTTPS ingress, 0.5 vCPU / 1 GiB, exactly one replica (Quartz jobs and the RabbitMQ consumers run in this process). |
| Container app | `rabbitmq` | The same RabbitMQ image as `docker-compose.yml`, reachable only inside the environment on TCP 5672. 0.25 vCPU / 0.5 GiB, one replica, no volume. |
| Container Apps job | `migrate` | Applies the EF Core migrations bundle. Started by the Deploy workflow, never on a schedule. |
| Container Apps environment | `cae-bi-<suffix>` | Consumption plan that hosts the apps and the job. |
| Log Analytics workspace | `log-bi-<suffix>` | Receives the console output of the apps and the job. |
| PostgreSQL Flexible Server | `psql-bi-<suffix>` | Burstable B1MS, 32 GB, PostgreSQL 17, SSL required, database `bankinfinity`. Public access limited to Azure services. |
| Container Registry | `crbi<suffix>` | Basic tier. Holds the app and migrator images, tagged with the commit SHA. |
| Managed identity | `id-bi-<suffix>` | Pulls the images (AcrPull). No registry password exists anywhere. |

`<suffix>` is derived from the resource group id, so it stays the same on every deployment.
The infrastructure is defined in `infra/main.bicep` and the modules in `infra/modules/`.

## 1. Prerequisites

- **An Azure subscription.** This project uses a pay-as-you-go subscription (an Azure plan with
  12 months of free services). Some resources may fall under the free services for the first 12
  months, but everything that runs beyond those limits is billed. Read step 9 before your
  first deployment.
- **Owner** (or User Access Administrator) on that subscription for the one-time setup in
  step 4, because it creates role assignments. The account that created the subscription is
  its Owner.
- **A GitHub account with admin rights on this repository**, to add secrets and variables.
- **Git for Windows** (it includes Git Bash and `openssl`).

## 2. Install the Azure CLI on Windows

1. Open PowerShell and run:

   ```powershell
   winget install --exact --id Microsoft.AzureCLI
   ```

   Without winget, download the MSI from
   https://learn.microsoft.com/cli/azure/install-azure-cli-windows and run it.
2. Close every terminal and open a new one, so `az` is on the `PATH`.
3. Check the installation and sign in (a browser window opens):

   ```bash
   az version
   az login
   ```

4. If you have more than one subscription, select the one you want to deploy to:

   ```bash
   az account list --output table
   az account set --subscription "<subscription name or id>"
   ```

The commands in this guide are written for **Git Bash**. Git Bash rewrites arguments that start
with `/` into Windows paths, which breaks the `--scope /subscriptions/...` arguments below.
Run this once in every Git Bash window before you use them:

```bash
export MSYS_NO_PATHCONV=1
```

## 3. Choose the region

Every resource is created in the region stored in the repository variable `AZURE_LOCATION`. The
Deploy workflow fails at its first step if the variable is empty. This project uses
`polandcentral`.

### Check which regions you may use

A subscription can carry a policy that limits the regions you may deploy to:

1. In the Azure portal, search for **Policy** and open it.
2. Open **Assignments**.
3. Look for an assignment named **Allowed resource deployment regions** (it can also be called
   "Allowed locations"). Open it and select **View assignment** → **Parameters** to see the list.
4. If there is no such assignment, every public region is allowed.

Pick a region from that list. Use its programmatic name (`polandcentral`, not "Poland Central"):

```bash
az account list-locations --query "[].{name:name, displayName:displayName}" --output table
```

### Check that PostgreSQL B1MS is offered in that region

```bash
az postgres flexible-server list-skus --location polandcentral --output json > skus.json
grep -c "Standard_B1ms" skus.json
```

A count of 0 means the Burstable B1MS tier is not offered there. Another way to check is the
portal: start creating an **Azure Database for PostgreSQL flexible server**, choose the region,
open **Configure server** and see whether **Burstable → Standard_B1ms** is listed. Close the form
without creating anything.

If B1MS is not offered, or the first deployment fails with a message that the location is
restricted for provisioning flexible servers:

- choose another allowed region where B1MS is offered and change `AZURE_LOCATION` (step 6), or
- ask for access in the portal: **Help + support** → **Create a support request** → issue type
  **Service and subscription limits (quotas)** → quota type **Azure Database for PostgreSQL
  Flexible Server** → request access to the region.

Change `AZURE_LOCATION` only while the resource group does not exist. Run Teardown first if it
does: a resource group cannot move to another region.

## 4. One-time Azure setup: an identity for GitHub Actions

GitHub Actions signs in to Azure with OpenID Connect: GitHub issues a short-lived token for each
run, and Azure trusts it through a *federated credential*. No Azure password or client secret is
stored anywhere.

The identity gets two roles on the subscription:

- **Contributor**: creates and deletes the resource group and everything in it, and pushes images
  to the registry.
- **Role Based Access Control Administrator**, with a condition that allows it to assign and
  remove only the **AcrPull** role. Contributor cannot create role assignments, and the deployment
  has to give the managed identity AcrPull on the registry. The condition keeps the identity from
  granting itself or anyone else any other role.

Run these commands in Git Bash. Replace `<owner>/<repository>` with this repository's GitHub
path, for example `octocat/BankInfinity`:

```bash
export MSYS_NO_PATHCONV=1

GITHUB_REPOSITORY="<owner>/<repository>"
SUBSCRIPTION_ID=$(az account show --query id --output tsv)
TENANT_ID=$(az account show --query tenantId --output tsv)

# The app registration and its service principal.
APP_ID=$(az ad app create --display-name "bankinfinity-github-deploy" --query appId --output tsv)
SP_OBJECT_ID=$(az ad sp create --id "$APP_ID" --query id --output tsv)

# Trust GitHub Actions runs on this repository's master branch, and nothing else.
az ad app federated-credential create --id "$APP_ID" --parameters "{
  \"name\": \"github-master\",
  \"issuer\": \"https://token.actions.githubusercontent.com\",
  \"subject\": \"repo:${GITHUB_REPOSITORY}:ref:refs/heads/master\",
  \"audiences\": [\"api://AzureADTokenExchange\"]
}"

az role assignment create \
  --assignee-object-id "$SP_OBJECT_ID" \
  --assignee-principal-type ServicePrincipal \
  --role "Contributor" \
  --scope "/subscriptions/$SUBSCRIPTION_ID"

# 7f951dda-4ed3-4680-a7ca-43fe172d538d is the built-in AcrPull role.
ACR_PULL_ONLY='((!(ActionMatches{'"'"'Microsoft.Authorization/roleAssignments/write'"'"'})) OR (@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {7f951dda-4ed3-4680-a7ca-43fe172d538d})) AND ((!(ActionMatches{'"'"'Microsoft.Authorization/roleAssignments/delete'"'"'})) OR (@Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {7f951dda-4ed3-4680-a7ca-43fe172d538d}))'

az role assignment create \
  --assignee-object-id "$SP_OBJECT_ID" \
  --assignee-principal-type ServicePrincipal \
  --role "Role Based Access Control Administrator" \
  --scope "/subscriptions/$SUBSCRIPTION_ID" \
  --condition "$ACR_PULL_ONLY" \
  --condition-version "2.0"

# The values for the three GitHub secrets in step 5.
echo "AZURE_CLIENT_ID=$APP_ID"
echo "AZURE_TENANT_ID=$TENANT_ID"
echo "AZURE_SUBSCRIPTION_ID=$SUBSCRIPTION_ID"
```

Check both role assignments:

```bash
az role assignment list --assignee "$SP_OBJECT_ID" --all --output table
```

A new subscription may not have the resource providers registered yet. Register them once (each
command returns immediately; registration finishes within a few minutes):

```bash
for namespace in Microsoft.App Microsoft.OperationalInsights Microsoft.ContainerRegistry \
                 Microsoft.DBforPostgreSQL Microsoft.ManagedIdentity; do
  az provider register --namespace "$namespace"
done
```

Because the federated credential names the `master` branch, the Deploy and Teardown workflows can
sign in to Azure only when you start them on `master`.

## 5. GitHub secrets

In GitHub, open the repository → **Settings** → **Secrets and variables** → **Actions** →
**Secrets** tab → **New repository secret**, and add each secret below. The values exist only in
GitHub; the workflow hands them to Azure as Container Apps secrets. Never commit them.

Random values: use Git Bash (`openssl`) or PowerShell. The PowerShell lines work in Windows
PowerShell 5.1 and PowerShell 7. Copy the output without the trailing line break.

A random 32-byte key in base64 (exactly what the card keys require):

```bash
openssl rand -base64 32
```

```powershell
$b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)
```

A random 32-character password made of letters and digits:

```bash
openssl rand -base64 48 | tr -dc 'A-Za-z0-9' | head -c 32; echo
```

```powershell
$b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); ([Convert]::ToBase64String($b) -replace '[^A-Za-z0-9]', '').Substring(0, 32)
```

| Secret | Value |
| --- | --- |
| `AZURE_CLIENT_ID` | `AZURE_CLIENT_ID` printed at the end of step 4. |
| `AZURE_TENANT_ID` | `AZURE_TENANT_ID` printed at the end of step 4. |
| `AZURE_SUBSCRIPTION_ID` | `AZURE_SUBSCRIPTION_ID` printed at the end of step 4. |
| `POSTGRES_ADMIN_PASSWORD` | A random 32-character password (letters and digits). Azure requires 8–128 characters from at least three of: uppercase, lowercase, digits, symbols. Avoid `;`, `'` and `"`: the password goes into a connection string. |
| `JWT_SIGNING_KEY` | `openssl rand -base64 48` (at least 32 characters). |
| `RABBITMQ_PASSWORD` | A random 32-character password (letters and digits). |
| `GROQ_API_KEY` | An API key from https://console.groq.com → **API Keys** → **Create API Key**. Used only by the chat assistant. |
| `SMTP_USERNAME` | The Gmail address that sends the verification and password-reset emails. It is also the sender address. |
| `SMTP_PASSWORD` | A Gmail **app password** for that account (see below), 16 letters without spaces. |
| `CARDS_PAN_ENCRYPTION_KEY` | A random 32-byte key in base64. |
| `CARDS_PAN_HASH_KEY` | Another random 32-byte key in base64. |
| `CARDS_CVV_KEY` | A third random 32-byte key in base64. |
| `BOOTSTRAP_ADMIN_EMAIL` | The email address of the administrator account created on first start. |
| `BOOTSTRAP_ADMIN_PASSWORD` | Its password: at least 12 characters with an uppercase letter, a lowercase letter and a digit. For example `echo "Bi$(openssl rand -hex 12)Z9"`. |
| `DEMO_DATA_PASSWORD` | The password of the three demo customers, same rules as the administrator password. |

Keep the three card keys unchanged for as long as the resource group exists: cards issued under
one key cannot be read with another. After a Teardown the database is gone, so new keys are fine.

### Gmail app password

The app sends email through `smtp.gmail.com` on port 587 with STARTTLS (already configured in
Bicep). Gmail accepts this only with an app password, not with the account password:

1. Use a separate Gmail account for the app, not your personal one.
2. Open https://myaccount.google.com → **Security** → turn on **2-Step Verification**. App
   passwords are not offered without it.
3. Open https://myaccount.google.com/apppasswords, enter a name such as `BankInfinity` and select
   **Create**.
4. Copy the 16-letter password without the spaces into `SMTP_PASSWORD`. Put the Gmail address in
   `SMTP_USERNAME`.

## 6. GitHub variable

Same page, **Variables** tab → **New repository variable**:

| Variable | Value |
| --- | --- |
| `AZURE_LOCATION` | The region from step 3, for example `polandcentral`. |

## 7. Deploy

1. In GitHub, open **Actions** → **Deploy** → **Run workflow**, keep the branch `master`, and
   select **Run workflow**.
2. The run takes about 15–25 minutes the first time (the PostgreSQL server alone takes several
   minutes) and less afterwards. Its steps:
   1. checks that `AZURE_LOCATION` is set and signs in to Azure;
   2. creates `rg-bankinfinity` if it does not exist;
   3. deploys the container registry, then builds and pushes the app and migrator images tagged
      with the commit SHA;
   4. **phase 1**: deploys everything except the `bankinfinity` app, including the `migrate` job
      with the new migrator image. An app that is already running keeps serving;
   5. runs the `migrate` job and waits for it. The run fails if the migrations fail;
   6. **phase 2**: deploys the `bankinfinity` app on the up-to-date schema;
   7. waits until `https://<app>/health/ready` returns 200 (up to 10 minutes) and writes the URL
      to the run summary.
3. Open the URL from the run summary.

Every later deployment follows the same phases, so the application never starts on a schema
older than its code. On first start the app creates the administrator from
`BOOTSTRAP_ADMIN_EMAIL` and `BOOTSTRAP_ADMIN_PASSWORD`, and three demo customers who sign in with
`DEMO_DATA_PASSWORD`:

- `anna.kowalska@demo.bankinfinity.test`
- `piotr.nowak@demo.bankinfinity.test`
- `ewa.zielinska@demo.bankinfinity.test`

## 8. Read the logs

**Live output of the app**: in the Azure portal open **Resource groups** → `rg-bankinfinity` →
`bankinfinity` → **Monitoring** → **Log stream**. Or from a terminal:

```bash
az containerapp logs show --name bankinfinity --resource-group rg-bankinfinity --follow
```

**Past output**: `bankinfinity` → **Monitoring** → **Logs**, close the query gallery, and run:

```kusto
ContainerAppConsoleLogs_CL
| where ContainerAppName_s == "bankinfinity"
| project TimeGenerated, Log_s
| order by TimeGenerated desc
| take 200
```

Logs reach the workspace a few minutes after they are written. Use `rabbitmq` instead of
`bankinfinity` for the broker. Revision events (image pull failures, failing probes) are in the
`ContainerAppSystemLogs_CL` table.

**The migrate job**: open `migrate` → **Execution history**, select an execution, and open its
**Console logs** link.

## 9. Costs

While `rg-bankinfinity` exists, these run around the clock and are billed:

- the `bankinfinity` app (0.5 vCPU / 1 GiB) and the `rabbitmq` app (0.25 vCPU / 0.5 GiB): both keep
  one replica running at all times, so they never scale to zero;
- the PostgreSQL B1MS server and its 32 GB of storage;
- the Basic container registry, billed per day, plus the storage of the pushed images;
- the Log Analytics workspace, billed by the volume of logs it receives.

Some of this may be covered by the 12-month free services of the subscription, but not all of it.
Check the actual figures in the portal under **Cost Management** → **Cost analysis**, scoped to
the resource group.

**Teardown is the main cost control.** Deleting the resource group stops every charge above. Run
it whenever you do not need the app online, and deploy again when you do.

### Set a budget alert

A budget does not stop anything; it emails you when spending crosses a threshold. Create one so
you notice a forgotten deployment:

1. In the portal, search for **Cost Management** and open it.
2. Select **Budgets** → **Add**. Make sure the scope shown at the top is your subscription.
3. Name the budget, keep **Reset period: Monthly**, and enter an amount you are comfortable
   spending in a month.
4. Under **Alert conditions** add, for example, **Actual** at 50 % and 100 %, and **Forecasted**
   at 100 %.
5. Enter your email address under **Alert recipients** and select **Create**.

## 10. Teardown

1. In GitHub, open **Actions** → **Teardown** → **Run workflow** on `master`.
2. In the **confirm** box type exactly `rg-bankinfinity`. Anything else fails the run without
   deleting anything.
3. The run deletes the resource group and everything in it, which takes about 5–15 minutes.

Everything is gone afterwards, the database included. The next Deploy starts from an empty
database: migrations, administrator and demo data are created again. Check that nothing is left:

```bash
az group exists --name rg-bankinfinity
```

## Troubleshooting

| Symptom | Cause and fix |
| --- | --- |
| `AZURE_LOCATION is not set` | Add the variable (step 6). |
| `azure/login` fails with `AADSTS70021` or "no matching federated identity record" | The run was started on a branch other than `master`, or the repository path in the federated credential subject is wrong. Check it with `az ad app federated-credential list --id <AZURE_CLIENT_ID>`. |
| `AuthorizationFailed` on `Microsoft.Authorization/roleAssignments/write` | The Role Based Access Control Administrator assignment from step 4 is missing, or its condition names another role. |
| `MissingSubscriptionRegistration` | Register the resource providers (end of step 4). |
| PostgreSQL: the location is restricted for provisioning | See step 3: choose another region or request access. |
| `Migrations failed` | Read the console logs of the `migrate` execution (step 8). |
| `Application not ready` | Read the app logs (step 8). Every failing readiness check is logged with its name: `postgres`, `rabbitmq` or `database-initialization` (administrator and demo data). |
