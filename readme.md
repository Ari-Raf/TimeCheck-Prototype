# TimeCheck

Engineering consulting firms enter project hours by hand, and the mistakes that
slip in flow straight into client invoices. TimeCheck is a prototype that
pre-fills each timesheet, audits the hours before they are billed, and turns
approved hours into a payroll summary and draft invoices.

> **Prototype on synthetic data.** The firm, the people, the clients and the
> hours are all invented. TimeCheck uses the vocabulary of Deltek Vantagepoint
> (project, phase, task, labor code) but does not connect to Vantagepoint or to
> any other system.

![The Check screen: billing at risk, open flags by rule, the scorecard, and flags grouped by project manager](docs/screenshots/check.png)

*The Check screen after one click on "Load sample week".*

A 40-second overview video with sound plays on the Home page. The file is
`src/TimeCheck.Web/wwwroot/video/timecheck-overview.mp4`.

## The pipeline

| Stage | What it does |
| --- | --- |
| **1. Capture** | Pre-fills each employee's weekly timesheet from their calendar events and project assignments. Staff confirm their hours instead of typing them from memory. |
| **2. Check** | Audits every submitted hour and flags what looks wrong for the project manager, with the dollars at risk. Hours that pass are approved in one step. |
| **3. Export** | Turns approved hours with no open flag into a payroll summary per employee (Excel) and a draft invoice per project (PDF). |

Hours kept somewhere else can come in through **Import** (a CSV file) and go
through the same audit.

## Try it in two minutes

1. Open the site and click **Load sample week**. This loads the invented firm
   (25 employees, 30 client projects, eight weeks of timesheets), pre-fills this
   week's timesheets and runs the audit. Click it again at any time to reset.
2. **Capture:** pick an employee. Their week is already filled in. Tinted rows
   are suggestions, labelled *Calendar* or *Assignment*. **Add a row** adds
   hours the pre-fill missed. Click **Confirm whole week**.
3. **Check:** each flag says what looks wrong and what it would cost on an
   invoice. **Fix** sends the hours back to the employee. **Dismiss** accepts
   them. **Approve unflagged hours** approves everything that passed.
4. **Export:** download the payroll summary and a draft invoice for any project.
   Flagged hours are left off and noted on the invoice.

## How to run it locally

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and a SQL Server.

### 1. Start SQL Server

**Windows:** use SQL Server LocalDB, which installs with Visual Studio. The
default connection string in `src/TimeCheck.Web/appsettings.json` already
points at it, so there is nothing to configure.

**Mac:** LocalDB does not exist on macOS, so run SQL Server in a container.
Pick your own password where it says `<password>`.

```bash
# Start the container runtime (once per restart of the Mac).
colima start --vm-type vz --vz-rosetta

# Create the SQL Server container (first time only).
docker run -d --name timecheck-sql --platform linux/amd64 --restart unless-stopped \
  -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD='<password>' \
  -p 1433:1433 mcr.microsoft.com/mssql/server:2022-latest

# Tell TimeCheck how to reach it. The password is stored outside the repository.
dotnet user-secrets set "ConnectionStrings:TimeCheck" \
  "Server=localhost,1433;Database=TimeCheck;User Id=sa;Password=<password>;TrustServerCertificate=True" \
  --project src/TimeCheck.Web
```

### 2. Run the site

```bash
dotnet run --project src/TimeCheck.Web
```

Open http://localhost:5175 and click **Load sample week**. That creates the
`TimeCheck` database if it is missing and runs every script in `/db` in order.

The same thing from the command line, without starting the site:

```bash
dotnet run --project src/TimeCheck.Web -- setup-db
```

### 3. Run the tests

```bash
dotnet test
```

The audit rule tests build their own database, `TimeCheck_Tests`, on the same
server. They never touch the demo data.

## Data model

Eleven tables, named the way Vantagepoint users talk.

```mermaid
erDiagram
    LaborCodes ||--o{ BillingRates : "is billed at"
    LaborCodes ||--o{ Employees : "is the default for"
    Employees ||--o{ Projects : "manages"
    Projects ||--|{ Phases : "is split into"
    Phases ||--|{ Tasks : "is split into"
    Projects ||--o{ ProjectAssignments : "is staffed by"
    Employees ||--o{ ProjectAssignments : "is assigned through"
    LaborCodes ||--o{ ProjectAssignments : "sets the rate for"
    Employees ||--o{ CalendarEvents : "attends"
    Projects |o--o{ CalendarEvents : "may be about"
    Employees ||--o{ TimesheetEntries : "enters"
    Tasks ||--o{ TimesheetEntries : "is charged on"
    LaborCodes ||--o{ TimesheetEntries : "sets the rate for"
    TimesheetEntries ||--o{ Flags : "is flagged by"
    TimesheetEntries ||--o{ SeededErrors : "has planted in it"
```

| Table | Holds |
| --- | --- |
| Employees | The people who fill in timesheets |
| LaborCodes | The kind of work being billed; decides the billing rate |
| BillingRates | Hourly rate per labor code, with the date it took effect |
| Projects | One row per job, with its project manager and status |
| Phases | Stages of a project; carry the budget and can be closed |
| Tasks | Pieces of work inside a phase |
| ProjectAssignments | Who works on which project, and under which labor code |
| CalendarEvents | Meetings and site visits used to suggest timesheet lines |
| TimesheetEntries | Hours per employee, day, project, phase, task and labor code |
| Flags | What the audit rules found, with severity and dollars at risk |
| SeededErrors | The mistakes planted in the sample data, used to score the rules |

A timesheet line moves through three statuses: **Draft** (suggested or being
edited), **Submitted** (confirmed by the employee, now audited) and
**Approved**. Only approved lines with no open flag are exported.

## The audit rules

Each rule is one stored procedure in `/db`, with a header that says in plain
English what it checks and why it matters to an invoice.

| # | Rule | What it flags | Severity |
| --- | --- | --- | --- |
| 1 | ClosedPhase | Hours dated after the phase, or the whole project, was closed. | High |
| 2 | OverBudget | Hours that take a phase past its budgeted hours. | Medium |
| 3 | ImpossibleDay | More than 16 hours recorded by one employee on one day. | High |
| 4 | MissingTime | A working day on which an employee has no hours at all. | Medium |
| 5 | Duplicate | The same employee, project, phase, task, date and hours entered twice. | High |
| 6 | LateEntry | A line entered more than 7 days after the work was done. | Medium |
| 7 | RateMismatch | A line charged under a different labor code than the employee is assigned under on that project. | High |
| 8 | OutOfPattern | An employee billing time to a client project they are not assigned to. | Medium |
| 9 | BlankComment | Billable hours with no comment saying what was done. | Medium |

All nine are written. Seven flag a single timesheet line. ImpossibleDay and
MissingTime flag an employee's whole day, because the problem is the day's
total or a day with no lines at all.

`usp_RunAllRules` runs all nine. To add a tenth rule, write its procedure and
add one line there. The screens need no change.

## Scorecard

The sample data has 207 known mistakes planted in it, each recorded in the
`SeededErrors` table. After every audit, the `vw_Scorecard` view compares what
the rules flagged against what was planted. The Check screen shows this table live.

| Rule | Planted | Caught | Missed | False positives |
| --- | ---: | ---: | ---: | ---: |
| ClosedPhase | 25 | 25 | 0 | 0 |
| OverBudget | 27 | 27 | 0 | 0 |
| ImpossibleDay | 15 | 15 | 0 | 0 |
| MissingTime | 25 | 25 | 0 | 0 |
| Duplicate | 30 | 30 | 0 | 0 |
| LateEntry | 25 | 25 | 0 | 0 |
| RateMismatch | 20 | 20 | 0 | 0 |
| OutOfPattern | 20 | 20 | 0 | 0 |
| BlankComment | 20 | 20 | 0 | 0 |
| **All rules** | **207** | **207** | **0** | **0** |

Every rule catches every mistake planted for it and flags nothing that was not
planted. The 207 open flags put $77,796 of billing at risk until a project
manager has dealt with them.

These figures are from a load on December 7, 2026. The sample dates are set
relative to the day the data is loaded, so the counts can shift slightly.

## Limitations

- **Synthetic data.** Everything is invented, and the planted mistakes are the
  kinds the rules were designed to find. The scorecard shows the rules work as
  specified. It does not show how they would perform on a real firm's timesheets.
- **No live Vantagepoint connection.** Nothing is read from or written to
  Vantagepoint. The table and column names follow its vocabulary, but statuses
  and codes in a real installation will differ.
- **No sign-in.** Anyone who can open the site can pick any employee or project
  manager and click any button. That is fine for a demo and wrong for real data.
- **The limits are fixed in the rules.** 16 hours in a day and 7 days late are
  written into the procedures. A firm would want to set its own.
- **Whole-day flags are not tied to a project.** ImpossibleDay and MissingTime
  flags show on Check only when the project manager filter is set to all.
- **The draft invoice is a draft.** One rate per labor code, a flat 13% HST, no
  expenses, no fee types other than hourly, no invoice numbering.
- **An added row does not need a comment.** Capture lets an employee add a row
  with no comment. If it is billable, the audit flags it once it is confirmed.
- **Calendar matching is simple.** An event is linked to a project only when
  its subject contains a project number such as 25-019.
- **Tested on macOS** with SQL Server in a container, and deployed once to
  Azure (see `docs/azure-deployment.md`). The Windows LocalDB setup uses the
  default connection string and has not been run yet.

## Next steps

- **Vantagepoint REST API.** Timesheet lines already arrive through one small
  interface, `ITimesheetSource`, and a CSV file is the only source today. A
  source that reads from the Vantagepoint REST API would be a second class
  behind that interface. This is future work: no Vantagepoint API code exists
  in this repository.
- **Microsoft Graph calendar.** Replace the .ics upload with events read from
  Outlook through Microsoft Graph, so Capture needs no upload at all. Also
  future work.
- Sign-in, so employees see their own timesheet and project managers their own projects.
- Make the Home and Export pages faster on a small Azure database. See [docs/azure-deployment.md](docs/azure-deployment.md).

## What is in the repository

```
TimeCheck.slnx            the solution: one web project, one test project
db/                       every table, function, sample-data script and audit rule, as plain .sql
docs/                     Azure deployment notes and the screenshot
src/TimeCheck.Web/        ASP.NET Core Razor Pages site
  Data/                   database connection and the /db script runner
  Capture/                stage 1: the weekly grid and the .ics calendar reader
  Check/                  stage 2: flags, summary figures and the scorecard
  Export/                 stage 3: the Excel payroll summary and the PDF draft invoice
  Import/                 CSV import behind the ITimesheetSource interface
  Pages/                  one .cshtml page per screen
  Pages/Shared/           the page frame shared by every screen
  wwwroot/                stylesheet, three small JavaScript files, Bootstrap, Chart.js and the overview video
tests/TimeCheck.Tests/    xUnit tests for all nine rules, the script runner and the CSV reader
```

Scripts in `/db` run in file-name order. The first digit says what a script is for:

| Numbers | Purpose |
| --- | --- |
| 0xx | Schema: tables, functions and views |
| 1xx | Sample data and the planted mistakes |
| 2xx | Audit rules (one stored procedure per rule), `usp_RunAllRules` and the scorecard |
| 3xx | Procedures behind the Capture and Check buttons |
| 900 | Runs after a load: pre-fills the sample week and runs the audit |

## Built with

ASP.NET Core Razor Pages on .NET 10, C#, SQL Server with T-SQL stored
procedures, Dapper (with the Microsoft.Data.SqlClient driver), Bootstrap 5,
Chart.js, plain JavaScript, ClosedXML for Excel, QuestPDF for PDF, and xUnit.
There is no Entity Framework and no JavaScript build step.
