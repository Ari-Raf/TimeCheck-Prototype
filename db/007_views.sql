/*
    007_views.sql

    vw_EntryDetails        every timesheet line with the names and the billing
                           value already looked up.
    vw_ExportableEntries   the lines that are allowed onto payroll and invoices.
*/

/*
    vw_EntryDetails

    A timesheet line on its own is mostly ID numbers. This view adds what a
    person needs to read it (employee name, project number, phase, task, labor
    code) and what it is worth (rate and billable amount). The screens and the
    audit rules read from here so the same joins are not written ten times.

    BillableAmount is 0 on Overhead projects, because that time is never billed.

    Example:
        SELECT ProjectNumber, SUM(Hours) AS Hours, SUM(BillableAmount) AS Amount
        FROM dbo.vw_EntryDetails
        GROUP BY ProjectNumber;
*/
CREATE VIEW dbo.vw_EntryDetails
AS
SELECT
    e.EntryId,
    e.EmployeeId,
    emp.EmployeeNumber,
    CONCAT(emp.FirstName, ' ', emp.LastName) AS EmployeeName,
    e.ProjectId,
    pr.ProjectNumber,
    pr.ProjectName,
    pr.ClientName,
    pr.ProjectManagerId,
    pr.ChargeType,
    e.PhaseId,
    ph.PhaseCode,
    ph.PhaseName,
    e.TaskId,
    t.TaskCode,
    t.TaskName,
    e.LaborCodeId,
    lc.Code        AS LaborCode,
    lc.Description AS LaborCodeDescription,
    e.WorkDate,
    e.Hours,
    e.Comment,
    e.EnteredAt,
    e.Source,
    e.SuggestedFrom,
    e.Status,
    rate.HourlyRate,
    CASE WHEN pr.ChargeType = 'Regular'
         THEN CAST(e.Hours * rate.HourlyRate AS DECIMAL(12,2))
         ELSE CAST(0 AS DECIMAL(12,2))
    END AS BillableAmount
FROM dbo.TimesheetEntries AS e
JOIN dbo.Employees  AS emp ON emp.EmployeeId = e.EmployeeId
JOIN dbo.Projects   AS pr  ON pr.ProjectId   = e.ProjectId
JOIN dbo.Phases     AS ph  ON ph.PhaseId     = e.PhaseId
JOIN dbo.Tasks      AS t   ON t.TaskId       = e.TaskId
JOIN dbo.LaborCodes AS lc  ON lc.LaborCodeId = e.LaborCodeId
CROSS APPLY (SELECT dbo.fn_BillingRate(e.LaborCodeId, e.WorkDate) AS HourlyRate) AS rate;
GO

/*
    vw_ExportableEntries

    The Export stage only uses hours that are Approved and have no open flag.
    A flag can sit on the line itself, or on the employee's whole day (a day
    with too many hours holds back everything on that day).

    Fixed and Dismissed flags do not hold hours back: a project manager has
    already dealt with them.
*/
CREATE VIEW dbo.vw_ExportableEntries
AS
SELECT d.*
FROM dbo.vw_EntryDetails AS d
WHERE d.Status = 'Approved'
  AND NOT EXISTS
      (SELECT 1
       FROM dbo.Flags AS f
       WHERE f.Status = 'Open'
         AND (f.EntryId = d.EntryId
              OR (f.EntryId IS NULL
                  AND f.EmployeeId = d.EmployeeId
                  AND f.WorkDate = d.WorkDate)));
GO
