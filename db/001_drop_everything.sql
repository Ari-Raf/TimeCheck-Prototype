/*
    001_drop_everything.sql

    Removes every TimeCheck object so the scripts that follow can rebuild the
    database from nothing. This is what makes "Load sample week" safe to click
    as many times as you like: the demo always starts from the same state.

    Tables are dropped children first, parents last, because SQL Server will
    not drop a table that another table still points to with a foreign key.

    Prototype only. A real system would never drop its tables on demand.
*/

-- Views and functions first, because they read the tables.
DROP VIEW IF EXISTS dbo.vw_Scorecard;
DROP VIEW IF EXISTS dbo.vw_ExportableEntries;
DROP VIEW IF EXISTS dbo.vw_EntryDetails;
DROP FUNCTION IF EXISTS dbo.fn_BillingRate;
DROP FUNCTION IF EXISTS dbo.fn_WeekStart;
DROP FUNCTION IF EXISTS dbo.fn_SampleWeekStart;
DROP FUNCTION IF EXISTS dbo.fn_SampleNumber;

DROP TABLE IF EXISTS dbo.SeededErrors;
DROP TABLE IF EXISTS dbo.Flags;
DROP TABLE IF EXISTS dbo.TimesheetEntries;
DROP TABLE IF EXISTS dbo.CalendarEvents;
DROP TABLE IF EXISTS dbo.ProjectAssignments;
DROP TABLE IF EXISTS dbo.Tasks;
DROP TABLE IF EXISTS dbo.Phases;
DROP TABLE IF EXISTS dbo.Projects;
DROP TABLE IF EXISTS dbo.BillingRates;
DROP TABLE IF EXISTS dbo.Employees;
DROP TABLE IF EXISTS dbo.LaborCodes;
GO
