/*
    SMP delay list - daily time availability (Production_Solb)
    Available Net Time = Schedule Time (1440 min) - Planned Delay - Unplanned Delay
    Creates one new table only. Nothing existing is changed or deleted. Safe to run more than once.
*/
USE Production_Solb;
IF OBJECT_ID(N'dbo.SMPDailyAvailability', N'U') IS NULL
CREATE TABLE dbo.SMPDailyAvailability
(
    ReportDate        DATE          NOT NULL CONSTRAINT PK_SMPDailyAvailability PRIMARY KEY,
    PlannedDelayMin   DECIMAL(9,2)  NULL,
    UnplannedDelayMin DECIMAL(9,2)  NULL,
    CreatedBy         NVARCHAR(100) NULL,
    CreatedDate       DATETIME      NOT NULL CONSTRAINT DF_SMPDailyAvailability_Created DEFAULT (GETDATE()),
    UpdatedBy         NVARCHAR(100) NULL,
    UpdatedDate       DATETIME      NULL
);
SELECT COUNT(*) AS SMPDailyAvailabilityRows FROM dbo.SMPDailyAvailability;
