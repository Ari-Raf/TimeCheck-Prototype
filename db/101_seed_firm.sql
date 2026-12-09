/*
    101_seed_firm.sql

    The invented firm: 8 labor codes, their billing rates, and 25 employees.

    Labor codes are listed from most senior to least, so LaborCodeId 1 is the
    most expensive hour and 8 the least.
*/

INSERT INTO dbo.LaborCodes (Code, Description)
VALUES
    ('PRIN', 'Principal'),
    ('SENG', 'Senior Engineer'),
    ('PENG', 'Project Engineer'),
    ('EIT',  'Engineer-in-Training'),
    ('STEC', 'Senior Technologist'),
    ('TECH', 'Technologist'),
    ('FLD',  'Field Inspector'),
    ('ADMN', 'Project Administrator');

-- Two rate tables, one per year, to show that the rate depends on the work
-- date. fn_BillingRate picks the right one.
INSERT INTO dbo.BillingRates (LaborCodeId, HourlyRate, EffectiveFrom)
SELECT lc.LaborCodeId, r.HourlyRate, r.EffectiveFrom
FROM (VALUES
        ('PRIN', 215.00, '2025-01-01'), ('PRIN', 225.00, '2026-01-01'),
        ('SENG', 180.00, '2025-01-01'), ('SENG', 190.00, '2026-01-01'),
        ('PENG', 150.00, '2025-01-01'), ('PENG', 158.00, '2026-01-01'),
        ('EIT',  110.00, '2025-01-01'), ('EIT',  115.00, '2026-01-01'),
        ('STEC', 125.00, '2025-01-01'), ('STEC', 130.00, '2026-01-01'),
        ('TECH',  95.00, '2025-01-01'), ('TECH', 100.00, '2026-01-01'),
        ('FLD',  105.00, '2025-01-01'), ('FLD',  110.00, '2026-01-01'),
        ('ADMN',  70.00, '2025-01-01'), ('ADMN',  75.00, '2026-01-01')
     ) AS r (Code, HourlyRate, EffectiveFrom)
JOIN dbo.LaborCodes AS lc ON lc.Code = r.Code;

INSERT INTO dbo.Employees (EmployeeNumber, FirstName, LastName, Title, DefaultLaborCodeId)
SELECT e.EmployeeNumber, e.FirstName, e.LastName, e.Title, lc.LaborCodeId
FROM (VALUES
        ('1001', 'Margaret', 'Oduya',      'Principal',             'PRIN'),
        ('1002', 'Daniel',   'Kowalczyk',  'Principal',             'PRIN'),
        ('1003', 'Priya',    'Raman',      'Senior Engineer',       'SENG'),
        ('1004', 'Stephen',  'Whitlock',   'Senior Engineer',       'SENG'),
        ('1005', 'Hannah',   'Vandermeer', 'Senior Engineer',       'SENG'),
        ('1006', 'Marcus',   'Bellamy',    'Senior Engineer',       'SENG'),
        ('1007', 'Olivia',   'Tremblay',   'Project Engineer',      'PENG'),
        ('1008', 'Arjun',    'Sethi',      'Project Engineer',      'PENG'),
        ('1009', 'Claire',   'Donnelly',   'Project Engineer',      'PENG'),
        ('1010', 'Tomasz',   'Wieczorek',  'Project Engineer',      'PENG'),
        ('1011', 'Grace',    'Okafor',     'Project Engineer',      'PENG'),
        ('1012', 'Liam',     'Forsythe',   'Engineer-in-Training',  'EIT'),
        ('1013', 'Nadia',    'Haddad',     'Engineer-in-Training',  'EIT'),
        ('1014', 'Ethan',    'Brouwer',    'Engineer-in-Training',  'EIT'),
        ('1015', 'Mei',      'Zhao',       'Engineer-in-Training',  'EIT'),
        ('1016', 'Robert',   'Castellano', 'Senior Technologist',   'STEC'),
        ('1017', 'Sandra',   'Petrov',     'Senior Technologist',   'STEC'),
        ('1018', 'Kevin',    'Abara',      'Senior Technologist',   'STEC'),
        ('1019', 'Jenna',    'Marsh',      'Civil Technologist',    'TECH'),
        ('1020', 'Diego',    'Fuentes',    'Civil Technologist',    'TECH'),
        ('1021', 'Amara',    'Nwosu',      'Structural Technologist', 'TECH'),
        ('1022', 'Tyler',    'Lindqvist',  'CAD Technologist',      'TECH'),
        ('1023', 'Paul',     'Granger',    'Field Inspector',       'FLD'),
        ('1024', 'Fatima',   'Rahimi',     'Field Inspector',       'FLD'),
        ('1025', 'Lorraine', 'Beckett',    'Project Administrator', 'ADMN')
     ) AS e (EmployeeNumber, FirstName, LastName, Title, LaborCode)
JOIN dbo.LaborCodes AS lc ON lc.Code = e.LaborCode
ORDER BY e.EmployeeNumber;
GO
