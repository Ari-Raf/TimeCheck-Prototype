# Deploying TimeCheck to Azure

> **Status: deployed once, on December 7, 2026,** to an Azure free-trial
> subscription, using the steps below. Every screen, the Excel and PDF
> downloads and the video were checked on the live site. What had to change
> along the way is in "What happened on the first deployment".

## What gets created

| Azure resource | What it is for |
| --- | --- |
| Resource group | One folder for everything below, so it can all be deleted in one step |
| Azure SQL server and database | The `TimeCheck` database. Same T-SQL as local SQL Server |
| App Service plan and web app | Runs the ASP.NET Core site |

## What the site needs from Azure

Only one setting: a connection string named `TimeCheck`. Locally it comes from
`appsettings.json` (Windows) or user secrets (Mac). On App Service it is set in
the portal or with the CLI, and ASP.NET Core picks it up under the same name.
No code changes.

The published site carries the `/db` scripts with it in a `db` folder (see the
last `ItemGroup` in `src/TimeCheck.Web/TimeCheck.Web.csproj`). That is what
lets the **Load sample week** button build the tables and sample data on a
fresh Azure SQL database. This part has been checked locally: publishing and
then running `setup-db` from the published folder works.

## Steps

Replace everything in `<angle brackets>`. Server and app names must be unique
across Azure.

```bash
az login

# 0. A brand-new subscription has to switch these two services on once.
az provider register --namespace Microsoft.Sql --wait
az provider register --namespace Microsoft.Web --wait

# 1. A resource group. Its region is only where the folder itself is kept.
az group create --name timecheck-rg --location canadacentral

# 2. The SQL server and an inexpensive database.
#    A free-trial subscription is refused in many regions, Canada Central
#    included. Canada East accepted it. Use the same region for the web app.
az sql server create --name <sql-server-name> --resource-group timecheck-rg \
  --location canadaeast --admin-user <admin-name> --admin-password '<password>'

az sql db create --resource-group timecheck-rg --server <sql-server-name> \
  --name TimeCheck --service-objective Basic

# 3. Let the web app reach the database. 0.0.0.0 is Azure's way of saying
#    "services inside Azure", not "the whole internet".
az sql server firewall-rule create --resource-group timecheck-rg --server <sql-server-name> \
  --name AllowAzureServices --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0

# 4. The web app. Check the exact runtime name first with:
#      az webapp list-runtimes --os linux
az appservice plan create --name timecheck-plan --resource-group timecheck-rg \
  --location canadaeast --sku B1 --is-linux

az webapp create --name <app-name> --resource-group timecheck-rg \
  --plan timecheck-plan --runtime "DOTNETCORE:10.0"

# 5. The connection string. The name must be TimeCheck.
az webapp config connection-string set --name <app-name> --resource-group timecheck-rg \
  --connection-string-type SQLAzure \
  --settings TimeCheck='Server=tcp:<sql-server-name>.database.windows.net,1433;Database=TimeCheck;User ID=<admin-name>;Password=<password>;Encrypt=True;'

#    Optional: keep the site from going to sleep.
az webapp config set --name <app-name> --resource-group timecheck-rg --always-on true

# 6. Publish the site and upload it.
dotnet publish src/TimeCheck.Web -c Release -o publish
cd publish && zip -r ../timecheck.zip . && cd ..
az webapp deploy --name <app-name> --resource-group timecheck-rg --src-path timecheck.zip --type zip
```

Then open `https://<app-name>.azurewebsites.net` and click **Load sample week**.

## What happened on the first deployment

- **Region.** Canada Central would not create a SQL server for a free-trial
  subscription ("not accepting creation of new servers"). The failed attempt
  also reserved the server name, so the second try needed a new name. To see
  which regions will accept one before creating anything:
  `az rest --method get --url "/subscriptions/<id>/providers/Microsoft.Sql/locations/<region>/capabilities?api-version=2021-11-01" --query status`
- **One code change was needed.** The script runner checked whether the
  database existed with `DB_ID()`. On Azure SQL that function, asked from
  `master`, does not see other databases, so the runner tried to create a
  database that was already there. It now reads `sys.databases`
  (`Data/DbScriptRunner.cs`), which works on both.
- **Load sample week took 72 seconds** on the Basic database tier, against
  about five seconds on a laptop. It finished inside the time allowed.
- **Home and Export are slow on the Basic tier:** 15 to 25 seconds a page,
  against under a second locally. Capture and Check take one to five seconds.
  The Basic tier has very little processor time, and those two pages add up
  every timesheet line several times. A larger database tier is the fix.
- **The PDF works on Linux App Service.** The draft invoice came out the same
  as on macOS, fonts included.
- **The video plays and seeks** on the live site.
- **Before the data is loaded,** Capture, Check and Export show the error page,
  because the tables do not exist yet. Click **Load sample week** on Home first.
- **Not checked:** an imported CSV row with no EnteredAt column takes the web
  server's clock, which is UTC on Azure.
- **A free trial ends after 30 days.** Azure then switches the resources off
  unless the subscription is upgraded.

## Before sharing the link

- **There is no sign-in.** Anyone with the link can click every button,
  including **Load sample week**, which resets the data. Keep it to synthetic
  data only and share the link only with the people reviewing it.
- **It costs money while it exists.** The database and the App Service plan
  are billed for as long as they exist, whether or not anyone opens the site.
  Check the current prices in the Azure pricing calculator. When the review is over:

```bash
az group delete --name timecheck-rg
```
