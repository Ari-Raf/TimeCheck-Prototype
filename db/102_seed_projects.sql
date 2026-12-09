/*
    102_seed_projects.sql

    30 invented client projects, 2 overhead projects, their phases and tasks,
    and who is assigned to what.

    To keep this file short, phases and tasks are not typed out per project.
    Each project has a Kind (CIVIL, STRUCT or REVIEW), and every project of
    the same kind gets the same list of phases and tasks from a template.

    Budgets are left empty here. 105_seed_budgets.sql fills them in once the
    timesheets exist, so each budget can be sized against the hours charged.
*/

DECLARE @SampleWeekStart DATE = dbo.fn_SampleWeekStart();
DECLARE @HistoryStart    DATE = DATEADD(WEEK, -8, @SampleWeekStart);   -- Monday of the first history week

--------------------------------------------------------------------------
-- 1. The project list
--------------------------------------------------------------------------
-- CurrentPhase   which phase the project has reached (1 = first phase).
--                Earlier phases were closed before the history starts.
-- ClosesOnDay    if filled in, the current phase closes this many days after
--                the history starts (always a Friday). Work then moves to the
--                next phase. These are the phases the ClosedPhase rule is
--                tested on.
-- ProjectCloses  1 = the whole project closes on that day, not just the phase.
CREATE TABLE #SeedProjects
(
    ProjectNumber  VARCHAR(10)   NOT NULL,
    ProjectName    NVARCHAR(120) NOT NULL,
    ClientName     NVARCHAR(120) NOT NULL,
    ManagerNumber  VARCHAR(10)   NOT NULL,
    Kind           VARCHAR(10)   NOT NULL,
    CurrentPhase   INT           NOT NULL,
    ClosesOnDay    INT           NULL,
    ProjectCloses  BIT           NOT NULL
);

INSERT INTO #SeedProjects
    (ProjectNumber, ProjectName, ClientName, ManagerNumber, Kind, CurrentPhase, ClosesOnDay, ProjectCloses)
VALUES
    -- Civil: site plans, stormwater, subdivision servicing, roads and watermains
    ('24-118', 'Maple Ridge Subdivision Servicing',          'Birchmount Homes Ltd.',           '1003', 'CIVIL',  4, 25,   1),
    ('24-131', 'Harlow Street Reconstruction',               'Town of Carrow Mills',            '1004', 'CIVIL',  4, NULL, 0),
    ('24-142', 'Fenwick Industrial Park Stormwater Design',  'Fenwick Park Holdings Inc.',      '1005', 'CIVIL',  3, 11,   0),
    ('25-007', 'Willow Creek Estates Phase 2 Servicing',     'Redfern Developments Inc.',       '1003', 'CIVIL',  3, 18,   0),
    ('25-019', 'Dunmore Road Watermain Replacement',         'Township of Elmsford',            '1004', 'CIVIL',  3, NULL, 0),
    ('25-026', 'Kingsmill Plaza Site Plan',                  'Kingsmill Retail Group',          '1006', 'CIVIL',  2, 11,   0),
    ('25-033', 'Ashgrove Seniors Residence Site Plan',       'Ashgrove Living Corp.',           '1005', 'CIVIL',  2, NULL, 0),
    ('25-041', 'Orchard Heights Subdivision Servicing',      'Birchmount Homes Ltd.',           '1003', 'CIVIL',  2, 25,   0),
    ('25-052', 'Pinecrest Stormwater Pond Retrofit',         'Town of Carrow Mills',            '1006', 'CIVIL',  2, NULL, 0),
    ('25-058', 'Tannery Lane Sanitary Sewer Upgrade',        'Township of Elmsford',            '1004', 'CIVIL',  2, NULL, 0),
    ('26-004', 'Northgate Business Park Site Plan',          'Halden Commercial Properties',    '1005', 'CIVIL',  1, 4,    0),
    ('26-011', 'Riverbend Subdivision Draft Plan Servicing', 'Redfern Developments Inc.',       '1003', 'CIVIL',  1, NULL, 0),
    ('26-017', 'Elm Street Parking Lot Grading Plan',        'St. Bride''s Parish',             '1007', 'CIVIL',  1, NULL, 0),
    ('26-023', 'Coldwater Creek Culvert Stormwater Study',   'County of Wexmoor',               '1006', 'CIVIL',  1, NULL, 0),

    -- Structural design and rehabilitation
    ('24-125', 'Queensway Parking Structure Rehabilitation', 'Queensway Property Management',   '1002', 'STRUCT', 4, NULL, 0),
    ('24-149', 'Lockhart Bridge Deck Rehabilitation',        'County of Wexmoor',               '1002', 'STRUCT', 3, NULL, 0),
    ('25-012', 'Mercer Foods Warehouse Mezzanine Design',    'Mercer Foods Ltd.',               '1006', 'STRUCT', 3, NULL, 0),
    ('25-029', 'Hollis Avenue Retaining Wall Replacement',   'Town of Carrow Mills',            '1004', 'STRUCT', 2, 18,   0),
    ('25-037', 'Glenview Arena Roof Truss Reinforcement',    'Township of Elmsford',            '1001', 'STRUCT', 2, NULL, 0),
    ('25-046', 'Sterling Court Balcony Restoration',         'Sterling Court Condominium Corp.', '1005', 'STRUCT', 2, 32,  0),
    ('25-061', 'Carrow Mills Pumping Station Structural Design', 'Town of Carrow Mills',        '1001', 'STRUCT', 2, NULL, 0),
    ('26-006', 'Wren Lane Pedestrian Bridge',                'County of Wexmoor',               '1002', 'STRUCT', 1, NULL, 0),
    ('26-014', 'Baxter Tool & Die Crane Runway Design',      'Baxter Tool & Die Ltd.',          '1004', 'STRUCT', 1, 25,   0),
    ('26-020', 'Ironwood Lofts Timber Frame Design',         'Ironwood Lofts Inc.',             '1001', 'STRUCT', 1, NULL, 0),

    -- Structural reviews: small jobs with two phases
    ('25-048', 'Dalton Block Structural Condition Review',   'Dalton Block Holdings',           '1003', 'REVIEW', 2, 18,   1),
    ('25-055', 'Elmsford Library Roof Structural Review',    'Township of Elmsford',            '1009', 'REVIEW', 2, NULL, 0),
    ('26-002', 'Marlowe Street Heritage Facade Review',      'Marlowe Street BIA',              '1005', 'REVIEW', 1, NULL, 0),
    ('26-009', 'Harbourview Parking Garage Review',          'Harbourview Condominium Corp.',   '1006', 'REVIEW', 1, NULL, 0),
    ('26-015', 'Kingsmill Plaza Rooftop Unit Structural Review', 'Kingsmill Retail Group',      '1004', 'REVIEW', 1, NULL, 0),
    ('26-021', 'Fenwick Warehouse Racking Slab Review',      'Fenwick Park Holdings Inc.',      '1003', 'REVIEW', 1, NULL, 0);

INSERT INTO dbo.Projects (ProjectNumber, ProjectName, ClientName, ProjectManagerId, ChargeType, Status, ClosedDate)
SELECT
    sp.ProjectNumber,
    sp.ProjectName,
    sp.ClientName,
    pm.EmployeeId,
    'Regular',
    CASE WHEN sp.ProjectCloses = 1 THEN 'Closed' ELSE 'Open' END,
    CASE WHEN sp.ProjectCloses = 1 THEN DATEADD(DAY, sp.ClosesOnDay, @HistoryStart) END
FROM #SeedProjects AS sp
JOIN dbo.Employees AS pm ON pm.EmployeeNumber = sp.ManagerNumber
ORDER BY sp.ProjectNumber;

-- Overhead projects: internal time that is never billed. Everyone can charge
-- to them, so they have no project assignments.
INSERT INTO dbo.Projects (ProjectNumber, ProjectName, ClientName, ProjectManagerId, ChargeType)
SELECT o.ProjectNumber, o.ProjectName, 'Internal', pm.EmployeeId, 'Overhead'
FROM (VALUES
        ('00-001', 'General Office'),
        ('00-002', 'Time Off')
     ) AS o (ProjectNumber, ProjectName)
JOIN dbo.Employees AS pm ON pm.EmployeeNumber = '1001'
ORDER BY o.ProjectNumber;

--------------------------------------------------------------------------
-- 2. Phases, from a template per kind of project
--------------------------------------------------------------------------
CREATE TABLE #PhaseTemplate
(
    Kind       VARCHAR(10)   NOT NULL,
    PhaseOrder INT           NOT NULL,   -- 1 = first phase of the project
    PhaseCode  VARCHAR(10)   NOT NULL,
    PhaseName  NVARCHAR(120) NOT NULL
);

INSERT INTO #PhaseTemplate (Kind, PhaseOrder, PhaseCode, PhaseName)
VALUES
    ('CIVIL',  1, '01', 'Preliminary Design'),
    ('CIVIL',  2, '02', 'Detailed Design'),
    ('CIVIL',  3, '03', 'Approvals and Permitting'),
    ('CIVIL',  4, '04', 'Tender and Construction Administration'),
    ('STRUCT', 1, '01', 'Site Review and Assessment'),
    ('STRUCT', 2, '02', 'Analysis and Design'),
    ('STRUCT', 3, '03', 'Drawings and Specifications'),
    ('STRUCT', 4, '04', 'Construction Review'),
    ('REVIEW', 1, '01', 'Review and Assessment'),
    ('REVIEW', 2, '02', 'Report and Recommendations');

INSERT INTO dbo.Phases (ProjectId, PhaseCode, PhaseName, Status, ClosedDate)
SELECT
    pr.ProjectId,
    pt.PhaseCode,
    pt.PhaseName,
    CASE WHEN pt.PhaseOrder < sp.CurrentPhase THEN 'Closed'
         WHEN pt.PhaseOrder = sp.CurrentPhase AND sp.ClosesOnDay IS NOT NULL THEN 'Closed'
         ELSE 'Open'
    END,
    CASE
        -- Earlier phases closed one to several months before the history starts.
        WHEN pt.PhaseOrder < sp.CurrentPhase
            THEN DATEADD(DAY,
                         -(30 + 45 * (sp.CurrentPhase - pt.PhaseOrder - 1)
                           + dbo.fn_SampleNumber(CONCAT('closed|', sp.ProjectNumber, '|', pt.PhaseCode), 20)),
                         @HistoryStart)
        -- The current phase closes part-way through the history.
        WHEN pt.PhaseOrder = sp.CurrentPhase AND sp.ClosesOnDay IS NOT NULL
            THEN DATEADD(DAY, sp.ClosesOnDay, @HistoryStart)
    END
FROM #SeedProjects AS sp
JOIN dbo.Projects AS pr ON pr.ProjectNumber = sp.ProjectNumber
JOIN #PhaseTemplate AS pt ON pt.Kind = sp.Kind
ORDER BY sp.ProjectNumber, pt.PhaseOrder;

INSERT INTO dbo.Phases (ProjectId, PhaseCode, PhaseName)
SELECT pr.ProjectId, '01', CASE pr.ProjectNumber WHEN '00-001' THEN 'General' ELSE 'Leave' END
FROM dbo.Projects AS pr
WHERE pr.ChargeType = 'Overhead'
ORDER BY pr.ProjectNumber;

--------------------------------------------------------------------------
-- 3. Tasks, four per phase, from a template
--------------------------------------------------------------------------
-- Task 090 is "Project Management and Meetings" in every client phase. The
-- Capture stage relies on that: time suggested from a calendar event goes to
-- task 090.
CREATE TABLE #TaskTemplate
(
    Kind      VARCHAR(10)   NOT NULL,
    PhaseCode VARCHAR(10)   NOT NULL,
    TaskCode  VARCHAR(10)   NOT NULL,
    TaskName  NVARCHAR(120) NOT NULL
);

INSERT INTO #TaskTemplate (Kind, PhaseCode, TaskCode, TaskName)
VALUES
    ('CIVIL',  '01', '010', 'Background Review and Site Visit'),
    ('CIVIL',  '01', '020', 'Preliminary Grading and Servicing'),
    ('CIVIL',  '01', '030', 'Stormwater Management Concept'),
    ('CIVIL',  '02', '010', 'Grading and Drainage Design'),
    ('CIVIL',  '02', '020', 'Servicing Design'),
    ('CIVIL',  '02', '030', 'Drawings and Specifications'),
    ('CIVIL',  '03', '010', 'Agency Submissions'),
    ('CIVIL',  '03', '020', 'Response to Review Comments'),
    ('CIVIL',  '03', '030', 'Permit Applications'),
    ('CIVIL',  '04', '010', 'Tender Support'),
    ('CIVIL',  '04', '020', 'Site Inspections'),
    ('CIVIL',  '04', '030', 'Contract Administration'),
    ('STRUCT', '01', '010', 'Document Review'),
    ('STRUCT', '01', '020', 'Field Review'),
    ('STRUCT', '01', '030', 'Condition Assessment'),
    ('STRUCT', '02', '010', 'Structural Analysis'),
    ('STRUCT', '02', '020', 'Member and Connection Design'),
    ('STRUCT', '02', '030', 'Design Calculation Check'),
    ('STRUCT', '03', '010', 'Structural Drawings'),
    ('STRUCT', '03', '020', 'Specifications'),
    ('STRUCT', '03', '030', 'Drawing Review and Coordination'),
    ('STRUCT', '04', '010', 'Shop Drawing Review'),
    ('STRUCT', '04', '020', 'Site Reviews'),
    ('STRUCT', '04', '030', 'Field Reports'),
    ('REVIEW', '01', '010', 'Document Review'),
    ('REVIEW', '01', '020', 'Site Review'),
    ('REVIEW', '01', '030', 'Structural Assessment'),
    ('REVIEW', '02', '010', 'Report Preparation'),
    ('REVIEW', '02', '020', 'Repair Recommendations'),
    ('REVIEW', '02', '030', 'Report Review and Issue');

INSERT INTO dbo.Tasks (PhaseId, TaskCode, TaskName)
SELECT ph.PhaseId, tt.TaskCode, tt.TaskName
FROM #SeedProjects AS sp
JOIN dbo.Projects AS pr ON pr.ProjectNumber = sp.ProjectNumber
JOIN dbo.Phases   AS ph ON ph.ProjectId = pr.ProjectId
JOIN #TaskTemplate AS tt ON tt.Kind = sp.Kind AND tt.PhaseCode = ph.PhaseCode
ORDER BY sp.ProjectNumber, ph.PhaseCode, tt.TaskCode;

INSERT INTO dbo.Tasks (PhaseId, TaskCode, TaskName)
SELECT ph.PhaseId, '090', 'Project Management and Meetings'
FROM dbo.Phases AS ph
JOIN dbo.Projects AS pr ON pr.ProjectId = ph.ProjectId
WHERE pr.ChargeType = 'Regular'
ORDER BY pr.ProjectNumber, ph.PhaseCode;

INSERT INTO dbo.Tasks (PhaseId, TaskCode, TaskName)
SELECT ph.PhaseId, t.TaskCode, t.TaskName
FROM (VALUES
        ('00-001', '010', 'Staff Meetings'),
        ('00-001', '020', 'Training and Professional Development'),
        ('00-001', '030', 'Proposals and Business Development'),
        ('00-001', '040', 'General Administration'),
        ('00-002', '010', 'Vacation'),
        ('00-002', '020', 'Sick Leave'),
        ('00-002', '030', 'Statutory Holiday')
     ) AS t (ProjectNumber, TaskCode, TaskName)
JOIN dbo.Projects AS pr ON pr.ProjectNumber = t.ProjectNumber
JOIN dbo.Phases   AS ph ON ph.ProjectId = pr.ProjectId
ORDER BY t.ProjectNumber, t.TaskCode;

--------------------------------------------------------------------------
-- 4. Project assignments
--------------------------------------------------------------------------
-- Staff are dealt out to projects in turn, like dealing cards, so everyone
-- ends up with a similar number of projects. "Seq" is the project's position
-- in the list (1 to 30) and "Slot" is the employee's position within their
-- own group (0, 1, 2, ...). Project 7 gets the project engineer in slot
-- 7 % 5 = 2, the EIT in slot 7 % 4 = 3, and so on.
WITH ClientProjects AS
(
    SELECT pr.ProjectId, pr.ProjectNumber, pr.ProjectManagerId,
           ROW_NUMBER() OVER (ORDER BY pr.ProjectNumber) AS Seq
    FROM dbo.Projects AS pr
    WHERE pr.ChargeType = 'Regular'
),
Staff AS
(
    SELECT e.EmployeeId, lc.Code AS RoleCode,
           ROW_NUMBER() OVER (PARTITION BY lc.Code ORDER BY e.EmployeeNumber) - 1 AS Slot,
           COUNT(*)     OVER (PARTITION BY lc.Code) AS GroupSize
    FROM dbo.Employees AS e
    JOIN dbo.LaborCodes AS lc ON lc.LaborCodeId = e.DefaultLaborCodeId
),
Team AS
(
    -- The project manager is always on their own project.
    SELECT p.ProjectId, p.ProjectManagerId AS EmployeeId
    FROM ClientProjects AS p

    UNION   -- UNION (not UNION ALL) so nobody is listed twice on one project

    -- Every project: one project engineer, one EIT, one technologist.
    SELECT p.ProjectId, s.EmployeeId
    FROM ClientProjects AS p
    JOIN Staff AS s ON s.RoleCode IN ('PENG', 'EIT', 'TECH')
                   AND s.Slot = p.Seq % s.GroupSize

    UNION

    -- Even-numbered projects: a senior technologist.
    SELECT p.ProjectId, s.EmployeeId
    FROM ClientProjects AS p
    JOIN Staff AS s ON s.RoleCode = 'STEC'
                   AND p.Seq % 2 = 0
                   AND s.Slot = (p.Seq / 2) % s.GroupSize

    UNION

    -- Odd-numbered projects: a field inspector.
    SELECT p.ProjectId, s.EmployeeId
    FROM ClientProjects AS p
    JOIN Staff AS s ON s.RoleCode = 'FLD'
                   AND p.Seq % 2 = 1
                   AND s.Slot = (p.Seq / 2) % s.GroupSize

    UNION

    -- Every third project: the project administrator.
    SELECT p.ProjectId, s.EmployeeId
    FROM ClientProjects AS p
    JOIN Staff AS s ON s.RoleCode = 'ADMN'
                   AND p.Seq % 3 = 1
)
INSERT INTO dbo.ProjectAssignments (ProjectId, EmployeeId, LaborCodeId)
SELECT
    t.ProjectId,
    t.EmployeeId,
    -- Most people charge under their usual labor code. About one assignment
    -- in eight is different on purpose (a project engineer leading the job
    -- bills as a senior engineer; a senior technologist on a fixed-rate job
    -- bills as a technologist). That is why the RateMismatch rule has to
    -- compare against the assignment and not against the employee's usual code.
    CASE
        WHEN dbo.fn_SampleNumber(CONCAT('assign|', e.EmployeeNumber, '|', pr.ProjectNumber), 8) = 0
             AND lc.Code = 'PENG'
            THEN (SELECT LaborCodeId FROM dbo.LaborCodes WHERE Code = 'SENG')
        WHEN dbo.fn_SampleNumber(CONCAT('assign|', e.EmployeeNumber, '|', pr.ProjectNumber), 8) = 0
             AND lc.Code = 'STEC'
            THEN (SELECT LaborCodeId FROM dbo.LaborCodes WHERE Code = 'TECH')
        ELSE e.DefaultLaborCodeId
    END
FROM Team AS t
JOIN dbo.Employees  AS e  ON e.EmployeeId = t.EmployeeId
JOIN dbo.Projects   AS pr ON pr.ProjectId = t.ProjectId
JOIN dbo.LaborCodes AS lc ON lc.LaborCodeId = e.DefaultLaborCodeId
ORDER BY pr.ProjectNumber, e.EmployeeNumber;

DROP TABLE #SeedProjects;
DROP TABLE #PhaseTemplate;
DROP TABLE #TaskTemplate;
GO
