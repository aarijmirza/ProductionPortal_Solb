/*
    HSE Performance Dashboard (EHSS) - Production_Solb
    Creates two new tables only. Nothing existing is changed or deleted.
    Safe to run more than once.
*/
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.HsePerformanceMonthly', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HsePerformanceMonthly
    (
        ID                    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_HsePerformanceMonthly PRIMARY KEY,
        PeriodYear            INT           NOT NULL,
        PeriodMonth           TINYINT       NOT NULL,
        -- Workforce and hours
        Manpower              DECIMAL(18,2) NULL,
        TotalManhours         DECIMAL(18,2) NULL,
        SafeManhours          DECIMAL(18,2) NULL,
        NcrOpen               DECIMAL(18,2) NULL,
        LastLtiDate           DATE          NULL,
        DaysWithoutLti        DECIMAL(18,2) NULL,
        -- Injuries
        LostTimeInjuries      DECIMAL(18,2) NULL,
        RecordableInjuries    DECIMAL(18,2) NULL,
        FirstAidCases         DECIMAL(18,2) NULL,
        UnsafeConditions      DECIMAL(18,2) NULL,
        -- Safety activities
        SafetyCampaigns       DECIMAL(18,2) NULL,
        ToolboxTalks          DECIMAL(18,2) NULL,
        ToolboxTalksPlanned   DECIMAL(18,2) NULL,
        SafetyInspections     DECIMAL(18,2) NULL,
        SafetyInspectionsPlanned DECIMAL(18,2) NULL,
        SafetyObservations    DECIMAL(18,2) NULL,
        NearMisses            DECIMAL(18,2) NULL,
        SafetyWalkthroughs    DECIMAL(18,2) NULL,
        CapaRaised            DECIMAL(18,2) NULL,
        CapaClosed            DECIMAL(18,2) NULL,
        IncidentsReported     DECIMAL(18,2) NULL,
        InvestigationsClosed  DECIMAL(18,2) NULL,
        ScoreInspection       NVARCHAR(50)  NULL,
        -- EHSS performance
        PpeCompliance         DECIMAL(18,2) NULL,
        TrainingCompliance    DECIMAL(18,2) NULL,
        EmergencyDrills       DECIMAL(18,2) NULL,
        MedicalExams          DECIMAL(18,2) NULL,
        SafetyViolations      DECIMAL(18,2) NULL,
        AuditFindings         DECIMAL(18,2) NULL,
        AuditFindingsClosed   DECIMAL(18,2) NULL,
        Remarks               NVARCHAR(MAX) NULL,
        CreatedBy             NVARCHAR(100) NULL,
        CreatedDate           DATETIME      NOT NULL CONSTRAINT DF_HsePerformanceMonthly_Created DEFAULT (GETDATE()),
        UpdatedBy             NVARCHAR(100) NULL,
        UpdatedDate           DATETIME      NULL,
        CONSTRAINT UQ_HsePerformanceMonthly_Period UNIQUE (PeriodYear, PeriodMonth),
        CONSTRAINT CK_HsePerformanceMonthly_Month CHECK (PeriodMonth BETWEEN 1 AND 12)
    );
END;

-- Columns added later (for a table created by an earlier run of this script).
IF COL_LENGTH(N'dbo.HsePerformanceMonthly', N'FirstAidCases') IS NULL
    ALTER TABLE dbo.HsePerformanceMonthly ADD FirstAidCases DECIMAL(18,2) NULL;
IF COL_LENGTH(N'dbo.HsePerformanceMonthly', N'UnsafeConditions') IS NULL
    ALTER TABLE dbo.HsePerformanceMonthly ADD UnsafeConditions DECIMAL(18,2) NULL;
IF COL_LENGTH(N'dbo.HsePerformanceMonthly', N'ToolboxTalksPlanned') IS NULL
    ALTER TABLE dbo.HsePerformanceMonthly ADD ToolboxTalksPlanned DECIMAL(18,2) NULL;
IF COL_LENGTH(N'dbo.HsePerformanceMonthly', N'SafetyInspectionsPlanned') IS NULL
    ALTER TABLE dbo.HsePerformanceMonthly ADD SafetyInspectionsPlanned DECIMAL(18,2) NULL;

IF OBJECT_ID(N'dbo.HsePerformanceTarget', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HsePerformanceTarget
    (
        PeriodYear            INT           NOT NULL CONSTRAINT PK_HsePerformanceTarget PRIMARY KEY,
        RateBaseHours         DECIMAL(18,2) NULL,   -- LTIFR / TRIFR per this many man-hours
        LtifrTarget           DECIMAL(18,2) NULL,
        TrifrTarget           DECIMAL(18,2) NULL,
        PpeTarget             DECIMAL(18,2) NULL,
        TrainingTarget        DECIMAL(18,2) NULL,
        CapaTarget            DECIMAL(18,2) NULL,
        InvestigationTarget   DECIMAL(18,2) NULL,
        MedicalTarget         DECIMAL(18,2) NULL,
        Commitment            NVARCHAR(200) NULL,
        UpdatedBy             NVARCHAR(100) NULL,
        UpdatedDate           DATETIME      NULL
    );
END;

-- Default targets (only added when the year has none yet; edit them on the input page).
INSERT dbo.HsePerformanceTarget (PeriodYear, RateBaseHours, LtifrTarget, TrifrTarget, PpeTarget, TrainingTarget, CapaTarget, InvestigationTarget, MedicalTarget, Commitment)
SELECT v.PeriodYear, 1000000, 0.60, NULL, 95, 95, 90, 90, 500, N'ZERO HARM - EVERYONE''S RESPONSIBILITY'
FROM (VALUES (2026), (2027)) v(PeriodYear)
WHERE NOT EXISTS (SELECT 1 FROM dbo.HsePerformanceTarget t WHERE t.PeriodYear = v.PeriodYear);

COMMIT TRANSACTION;

SELECT (SELECT COUNT(*) FROM dbo.HsePerformanceMonthly) AS MonthRows,
       (SELECT COUNT(*) FROM dbo.HsePerformanceTarget) AS TargetYears;
