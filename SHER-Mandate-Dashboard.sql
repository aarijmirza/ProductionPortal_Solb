/* =====================================================================
   SHER Mandate Dashboard 2026 - database objects for the Production Portal
   Database : Production_Solb
   - Creates 6 NEW tables (only if they do not exist yet).
   - Loads the 2026 data from SHER_Mandate_Dashboard_2026.xlsx
     (only if no 2026 KPI exists yet).
   - Does NOT change, drop or delete any existing table or data.
   Run once in SSMS (F5).
   ===================================================================== */
USE Production_Solb;
GO
SET NOCOUNT ON;
GO

IF OBJECT_ID('dbo.SherKpi', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.SherKpi
    (
        KpiID               INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SherKpi PRIMARY KEY,
        KpiYear             INT            NOT NULL,
        SortNo              INT            NOT NULL CONSTRAINT DF_SherKpi_SortNo DEFAULT (0),
        CorporateObjective  NVARCHAR(500)  NULL,
        CeoObjective        NVARCHAR(500)  NULL,
        MandateObjective    NVARCHAR(500)  NULL,
        KpiName             NVARCHAR(500)  NOT NULL,
        KpiDefinition       NVARCHAR(MAX)  NULL,
        UOM                 NVARCHAR(50)   NULL,
        KpiType             NVARCHAR(10)   NOT NULL CONSTRAINT DF_SherKpi_KpiType DEFAULT (N'Higher'),   -- Higher / Lower (is better)
        Aggregation         NVARCHAR(10)   NOT NULL CONSTRAINT DF_SherKpi_Aggregation DEFAULT (N'SUM'), -- SUM / AVG / LAST (per quarter)
        PrevYear2Actual     DECIMAL(18,4)  NULL,
        PrevYearActual      DECIMAL(18,4)  NULL,
        AnnualTarget        DECIMAL(18,4)  NULL,
        IsMandateKpi        BIT            NOT NULL CONSTRAINT DF_SherKpi_IsMandate DEFAULT (1),
        InScorecard         BIT            NOT NULL CONSTRAINT DF_SherKpi_InScorecard DEFAULT (1),
        Initiatives         NVARCHAR(MAX)  NULL,
        Remarks             NVARCHAR(MAX)  NULL,
        ActualRemarks       NVARCHAR(MAX)  NULL,
        StatusID            INT            NOT NULL CONSTRAINT DF_SherKpi_StatusID DEFAULT (1),
        CreatedBy           NVARCHAR(100)  NULL,
        CreatedDate         DATETIME       NOT NULL CONSTRAINT DF_SherKpi_CreatedDate DEFAULT (GETDATE()),
        UpdatedBy           NVARCHAR(100)  NULL,
        UpdatedDate         DATETIME       NULL
    );
    CREATE INDEX IX_SherKpi_Year ON dbo.SherKpi (KpiYear, StatusID, SortNo);
END
GO

IF OBJECT_ID('dbo.SherKpiMonthly', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.SherKpiMonthly
    (
        KpiID        INT            NOT NULL,
        MonthNo      TINYINT        NOT NULL,
        TargetValue  DECIMAL(18,4)  NULL,
        ActualValue  DECIMAL(18,4)  NULL,
        UpdatedBy    NVARCHAR(100)  NULL,
        UpdatedDate  DATETIME       NULL,
        CONSTRAINT PK_SherKpiMonthly PRIMARY KEY (KpiID, MonthNo),
        CONSTRAINT FK_SherKpiMonthly_Kpi FOREIGN KEY (KpiID) REFERENCES dbo.SherKpi (KpiID),
        CONSTRAINT CK_SherKpiMonthly_Month CHECK (MonthNo BETWEEN 1 AND 12)
    );
END
GO

IF OBJECT_ID('dbo.SherInitiative', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.SherInitiative
    (
        InitiativeID          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SherInitiative PRIMARY KEY,
        KpiYear               INT            NOT NULL,
        SortNo                INT            NOT NULL CONSTRAINT DF_SherInitiative_SortNo DEFAULT (0),
        InitiativeName        NVARCHAR(500)  NOT NULL,
        Description           NVARCHAR(MAX)  NULL,
        ExpectedImpact        NVARCHAR(MAX)  NULL,
        InitiativeOwner       NVARCHAR(200)  NULL,
        StartDate             DATE           NULL,
        DueDate               DATE           NULL,
        ProgressSinceLast     NVARCHAR(MAX)  NULL,
        ActualCompletionDate  DATE           NULL,
        Budget                NVARCHAR(200)  NULL,
        CurrentYearPlan       NVARCHAR(MAX)  NULL,
        CommittedPayments     NVARCHAR(200)  NULL,
        ActualPayments        NVARCHAR(200)  NULL,
        OverallAssessment     NVARCHAR(MAX)  NULL,
        StatusID              INT            NOT NULL CONSTRAINT DF_SherInitiative_StatusID DEFAULT (1),
        CreatedBy             NVARCHAR(100)  NULL,
        CreatedDate           DATETIME       NOT NULL CONSTRAINT DF_SherInitiative_CreatedDate DEFAULT (GETDATE()),
        UpdatedBy             NVARCHAR(100)  NULL,
        UpdatedDate           DATETIME       NULL
    );
END
GO

IF OBJECT_ID('dbo.SherInitiativeTask', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.SherInitiativeTask
    (
        TaskID         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SherInitiativeTask PRIMARY KEY,
        InitiativeID   INT            NOT NULL,
        SortNo         INT            NOT NULL CONSTRAINT DF_SherInitiativeTask_SortNo DEFAULT (0),
        TaskName       NVARCHAR(1000) NOT NULL,
        Responsible    NVARCHAR(300)  NULL,
        StartDate      DATE           NULL,
        DueDate        DATE           NULL,
        EndDate        DATE           NULL,
        Progress       DECIMAL(9,4)   NULL,   -- 0 to 1 (1 = 100 %)
        Justification  NVARCHAR(MAX)  NULL,
        StatusID       INT            NOT NULL CONSTRAINT DF_SherInitiativeTask_StatusID DEFAULT (1),
        CONSTRAINT FK_SherInitiativeTask_Initiative FOREIGN KEY (InitiativeID) REFERENCES dbo.SherInitiative (InitiativeID)
    );
END
GO

IF OBJECT_ID('dbo.SherActionLog', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.SherActionLog
    (
        ActionID        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SherActionLog PRIMARY KEY,
        KpiYear         INT            NOT NULL,
        ActionName      NVARCHAR(500)  NOT NULL,
        Description     NVARCHAR(MAX)  NULL,
        ActionBy        NVARCHAR(200)  NULL,
        ReviewDate      DATE           NULL,
        Deadline        DATE           NULL,
        CompletionDate  DATE           NULL,
        Remarks         NVARCHAR(MAX)  NULL,
        StatusID        INT            NOT NULL CONSTRAINT DF_SherActionLog_StatusID DEFAULT (1),
        CreatedBy       NVARCHAR(100)  NULL,
        CreatedDate     DATETIME       NOT NULL CONSTRAINT DF_SherActionLog_CreatedDate DEFAULT (GETDATE()),
        UpdatedBy       NVARCHAR(100)  NULL,
        UpdatedDate     DATETIME       NULL
    );
END
GO

IF OBJECT_ID('dbo.SherQuarterAssessment', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.SherQuarterAssessment
    (
        KpiYear      INT            NOT NULL,
        QuarterNo    TINYINT        NOT NULL,   -- 1..4 (4 = Q4 and YTD)
        Assessment   NVARCHAR(MAX)  NULL,
        UpdatedBy    NVARCHAR(100)  NULL,
        UpdatedDate  DATETIME       NULL,
        CONSTRAINT PK_SherQuarterAssessment PRIMARY KEY (KpiYear, QuarterNo)
    );
END
GO

/* ---------------------------------------------------------------------
   2026 data from the Excel file (loaded only once)
   --------------------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM dbo.SherKpi WHERE KpiYear = 2026)
BEGIN
    BEGIN TRANSACTION;
    DECLARE @K INT, @I INT;


    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 1, N'Achieve Zero Harm', N'To achieve zero harm', N'Zero injuries & zero fatalities', N'Total Recordable Injury Frequency Rate (TRIFR)', N'TRIFR = (No. of Total Recordable Injuries x 1,000,000 man-hours) / Actual man-hours
Note: 1) TRIFR is 12 months moving average rating
2) TRIFR will be reported for both SOLB Steel Employees & Contractors separately, and combined', N'Number', N'Lower', N'LAST',
            0, 1.21, 0, 1, 1, NULL, NULL, N'Monthly target is zero', N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 1, 1.92, 1.93191, N'Excel import', GETDATE()),
        (@K, 2, 1.74, 1.754268, N'Excel import', GETDATE()),
        (@K, 3, 1, 1.061613, N'Excel import', GETDATE()),
        (@K, 4, 0, 0, N'Excel import', GETDATE()),
        (@K, 5, 0, 0, N'Excel import', GETDATE()),
        (@K, 6, 0, NULL, N'Excel import', GETDATE()),
        (@K, 7, 0, NULL, N'Excel import', GETDATE()),
        (@K, 8, 0, NULL, N'Excel import', GETDATE()),
        (@K, 9, 0, NULL, N'Excel import', GETDATE()),
        (@K, 10, 0, NULL, N'Excel import', GETDATE()),
        (@K, 11, 0, NULL, N'Excel import', GETDATE()),
        (@K, 12, 0, NULL, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 2, N'Achieve Zero Harm', N'To achieve zero harm', N'Zero injuries & zero fatalities', N'Loss -Time Injury Frequency Rate (LTIFR)', N'LTIFR = (No. of LTAs x 1,000,000 man-hours) / Actual man-hours
Note: 1) LTIFR is 12 months moving average rating
2) LTIFR will be reported for both SOLB Steel Employees & Contractors separately, and combined', N'Number', N'Lower', N'LAST',
            1.42, 0.6, 0, 1, 1, NULL, NULL, N'Monthly target is zero', N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 1, 0.55, 0.55844, N'Excel import', GETDATE()),
        (@K, 2, 0.53, 0.543525, N'Excel import', GETDATE()),
        (@K, 3, 0.52, 0.530807, N'Excel import', GETDATE()),
        (@K, 4, 0, 0, N'Excel import', GETDATE()),
        (@K, 5, 0, 0, N'Excel import', GETDATE()),
        (@K, 6, 0, NULL, N'Excel import', GETDATE()),
        (@K, 7, 0, NULL, N'Excel import', GETDATE()),
        (@K, 8, 0, NULL, N'Excel import', GETDATE()),
        (@K, 9, 0, NULL, N'Excel import', GETDATE()),
        (@K, 10, 0, NULL, N'Excel import', GETDATE()),
        (@K, 11, 0, NULL, N'Excel import', GETDATE()),
        (@K, 12, 0, NULL, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 3, N'Achieve Zero Harm', N'To achieve zero harm', N'Zero injuries & zero fatalities', N'Lost Time Accident Severity', N'Lost Time Accident Severity = Number of Days Lost x 1000000 / Number of work hours', N'Number', N'Lower', N'LAST',
            NULL, 28.43, 0, 1, 1, NULL, NULL, N'Monthly target is zero', N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 1, 26, 26.246675, N'Excel import', GETDATE()),
        (@K, 2, 25, 25.545658, N'Excel import', GETDATE()),
        (@K, 3, 24, 24.947915, N'Excel import', GETDATE()),
        (@K, 4, 0, 0, N'Excel import', GETDATE()),
        (@K, 5, 0, 0, N'Excel import', GETDATE()),
        (@K, 6, 0, NULL, N'Excel import', GETDATE()),
        (@K, 7, 0, NULL, N'Excel import', GETDATE()),
        (@K, 8, 0, NULL, N'Excel import', GETDATE()),
        (@K, 9, 0, NULL, N'Excel import', GETDATE()),
        (@K, 10, 0, NULL, N'Excel import', GETDATE()),
        (@K, 11, 0, NULL, N'Excel import', GETDATE()),
        (@K, 12, 0, NULL, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 4, N'Achieve Zero Harm', N'To achieve zero harm', N'Zero injuries & zero fatalities', N'Emergency Preparedness Exercises /Drills', N'Number of Exercises on Emergency Preparedness 
Note: Exercises, Molten steel leakage, CO leakage, confined space, chemical spillage, electrical fire etc. will be reported separately', N'Number', N'Higher', N'SUM',
            4, 19, 24, 0, 1, NULL, NULL, NULL, N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 1, 2, 2, N'Excel import', GETDATE()),
        (@K, 2, 2, 2, N'Excel import', GETDATE()),
        (@K, 3, 2, 2, N'Excel import', GETDATE()),
        (@K, 4, 2, 2, N'Excel import', GETDATE()),
        (@K, 5, 2, 2, N'Excel import', GETDATE()),
        (@K, 6, 2, NULL, N'Excel import', GETDATE()),
        (@K, 7, 2, NULL, N'Excel import', GETDATE()),
        (@K, 8, 2, NULL, N'Excel import', GETDATE()),
        (@K, 9, 2, NULL, N'Excel import', GETDATE()),
        (@K, 10, 2, NULL, N'Excel import', GETDATE()),
        (@K, 11, 2, NULL, N'Excel import', GETDATE()),
        (@K, 12, 2, NULL, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 5, N'To establish a cohesive, robust, and adaptable governance framework.', N'To establish a cohesive, robust, and adaptable governance framework.', N'Visible felt leadership', N'Safety Walks Compliance', N'No. of resources attending ÷ No. of resources required, in % against planned schedule', N'%', N'Higher', N'AVG',
            0.5, 1.083333, 1, 1, 1, NULL, NULL, NULL, N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 1, 1, 1, N'Excel import', GETDATE()),
        (@K, 2, 1, 1, N'Excel import', GETDATE()),
        (@K, 3, 1, 1, N'Excel import', GETDATE()),
        (@K, 4, 1, 1, N'Excel import', GETDATE()),
        (@K, 5, 1, 1, N'Excel import', GETDATE()),
        (@K, 6, 1, NULL, N'Excel import', GETDATE()),
        (@K, 7, 1, NULL, N'Excel import', GETDATE()),
        (@K, 8, 1, NULL, N'Excel import', GETDATE()),
        (@K, 9, 1, NULL, N'Excel import', GETDATE()),
        (@K, 10, 1, NULL, N'Excel import', GETDATE()),
        (@K, 11, 1, NULL, N'Excel import', GETDATE()),
        (@K, 12, 1, NULL, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 6, N'Achieve Zero Harm', N'To achieve zero harm', N'Zero injuries & zero fatalities', N'Number of Safety Observations (monthly average)', N'Total number of Safety Observations reported ÷ Number of month(s)', N'Number', N'Higher', N'AVG',
            NULL, 210, 200, 0, 1, NULL, NULL, NULL, N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 1, 200, 200, N'Excel import', GETDATE()),
        (@K, 2, 200, 200, N'Excel import', GETDATE()),
        (@K, 3, 200, 200, N'Excel import', GETDATE()),
        (@K, 4, 200, 200, N'Excel import', GETDATE()),
        (@K, 5, 200, 200, N'Excel import', GETDATE()),
        (@K, 6, 200, NULL, N'Excel import', GETDATE()),
        (@K, 7, 200, NULL, N'Excel import', GETDATE()),
        (@K, 8, 200, NULL, N'Excel import', GETDATE()),
        (@K, 9, 200, NULL, N'Excel import', GETDATE()),
        (@K, 10, 200, NULL, N'Excel import', GETDATE()),
        (@K, 11, 200, NULL, N'Excel import', GETDATE()),
        (@K, 12, 200, NULL, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 7, N'Achieve Zero Harm', N'To achieve zero harm', N'Zero injuries & zero fatalities', N'% of Observations and near miss incidents closed', N'(Total no. of Observations and near miss incidents closed on-time / Total no. of Observations & near miss incidents reported) X 100
1) Observations are Unsafe Acts and Conditions.
2) Department wise observations will be reported separately.', N'%', N'Higher', N'AVG',
            NULL, 0.9, 0.95, 1, 1, NULL, N'Traget: OPS = 300, GS = 100, QA/QC= 30, IT=30, Head Office =10 these can be revised as per onsite situations', N'Traget: OPS = 300, GS = 100, QA/QC= 30, IT=30, Head Office =10 these can be revised as per onsite situations.', N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 1, 0.95, 0.95, N'Excel import', GETDATE()),
        (@K, 2, 0.95, 0.95, N'Excel import', GETDATE()),
        (@K, 3, 0.95, 0.95, N'Excel import', GETDATE()),
        (@K, 4, 0.95, 0.95, N'Excel import', GETDATE()),
        (@K, 5, 0.95, 0.9, N'Excel import', GETDATE()),
        (@K, 6, 0.95, NULL, N'Excel import', GETDATE()),
        (@K, 7, 0.95, NULL, N'Excel import', GETDATE()),
        (@K, 8, 0.95, NULL, N'Excel import', GETDATE()),
        (@K, 9, 0.95, NULL, N'Excel import', GETDATE()),
        (@K, 10, 0.95, NULL, N'Excel import', GETDATE()),
        (@K, 11, 0.95, NULL, N'Excel import', GETDATE()),
        (@K, 12, 0.95, NULL, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 8, N'Achieve Zero Harm', N'To achieve zero harm', N'Zero injuries & zero fatalities', N'% Completion of HSE Training according to schedule', N'No. of HSE Training conducted as per schedule / Total no. of HSE Training scheduled*100', N'%', N'Higher', N'AVG',
            NULL, 2.083333, 1, 1, 1, NULL, N'02 training per month plan and  total 24 HSE Training annually', N'02 training per month plan and  total 24 HSE Training annually', N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 1, 1, 1, N'Excel import', GETDATE()),
        (@K, 2, 1, 1, N'Excel import', GETDATE()),
        (@K, 3, 1, 1, N'Excel import', GETDATE()),
        (@K, 4, 1, 1, N'Excel import', GETDATE()),
        (@K, 5, 1, 1, N'Excel import', GETDATE()),
        (@K, 6, 1, NULL, N'Excel import', GETDATE()),
        (@K, 7, 1, NULL, N'Excel import', GETDATE()),
        (@K, 8, 1, NULL, N'Excel import', GETDATE()),
        (@K, 9, 1, NULL, N'Excel import', GETDATE()),
        (@K, 10, 1, NULL, N'Excel import', GETDATE()),
        (@K, 11, 1, NULL, N'Excel import', GETDATE()),
        (@K, 12, 1, NULL, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 9, N'To establish a cohesive, robust, and adaptable governance framework.', N'To establish a cohesive, robust, and adaptable governance framework.', N'Establish a cohesive, robust, and adaptable governance framework.', N'Number of Certifications and licenses delayed for renewal', N'Total number of Certifications and licenses delayed for renewal
Notes: The certifications are:
1) Environmental Permit to Operate (EPO) From RC- EPCD
2) Safety Certificate from RC Safety
3) Practice in Nuclear Measuring Gauging From NRRC
4) Clinic certificate
5) Radiation Certificate', N'Number', N'Lower', N'LAST',
            NULL, 1, 0, 1, 1, NULL, N'Safety Certificate, Permit to operate for environmental certificate, Non-profit First Aid Clinic certificate received, and Practice License for Radiation Protection is pending.', N'Safety Certificate, Permit to operate for environmental certificate, Non-profit First Aid Clinic certificate received, and Practice License for Radiation Protection is pending.', N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 1, 0, 1, N'Excel import', GETDATE()),
        (@K, 2, 0, 1, N'Excel import', GETDATE()),
        (@K, 3, 0, 1, N'Excel import', GETDATE()),
        (@K, 4, 0, 1, N'Excel import', GETDATE()),
        (@K, 5, 0, 0, N'Excel import', GETDATE()),
        (@K, 6, 0, NULL, N'Excel import', GETDATE()),
        (@K, 7, 0, NULL, N'Excel import', GETDATE()),
        (@K, 8, 0, NULL, N'Excel import', GETDATE()),
        (@K, 9, 0, NULL, N'Excel import', GETDATE()),
        (@K, 10, 0, NULL, N'Excel import', GETDATE()),
        (@K, 11, 0, NULL, N'Excel import', GETDATE()),
        (@K, 12, 0, NULL, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 10, N'To establish a cohesive, robust, and adaptable governance framework.', N'To establish a cohesive, robust, and adaptable governance framework.', N'Establish a cohesive, robust, and adaptable governance framework.', N'% of Incident investigations conducted and closed out within target date', N'No. of Incident investigated and closed out/ Total no. of Incidents * 100', N'%', N'Higher', N'AVG',
            NULL, 0.666667, 1, 1, 1, NULL, NULL, NULL, N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 1, 1, 1, N'Excel import', GETDATE()),
        (@K, 2, 1, 1, N'Excel import', GETDATE()),
        (@K, 3, 1, 1, N'Excel import', GETDATE()),
        (@K, 4, 1, 1, N'Excel import', GETDATE()),
        (@K, 5, 1, 1, N'Excel import', GETDATE()),
        (@K, 6, 1, NULL, N'Excel import', GETDATE()),
        (@K, 7, 1, NULL, N'Excel import', GETDATE()),
        (@K, 8, 1, NULL, N'Excel import', GETDATE()),
        (@K, 9, 1, NULL, N'Excel import', GETDATE()),
        (@K, 10, 1, NULL, N'Excel import', GETDATE()),
        (@K, 11, 1, NULL, N'Excel import', GETDATE()),
        (@K, 12, 1, NULL, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 11, N'Achieve Zero Harm', N'To achieve zero harm', N'Zero injuries & zero fatalities', N'Fire Extinguisher and equipment Inspection & Testing', N'Number of Fire extinguishers & equipment Serviced & tested (Pressure and Hydrostatic)/Total number of Fire extinguishers Serviced & tested (Pressure and Hydrostatic) before due date*100', N'%', N'Higher', N'AVG',
            NULL, 1105, 1, 1, 1, NULL, N'A total of 1,105 fire extinguishers were inspected by 3rd party in the Company. It is planned to do the Hydrostatic test in the coming year (once in 5-years as standar practice)

Monthly targets is 1105 for fire extinguisher and for Hydrostatic test is once in 5-years as standar practice', N'A total of 1,105 fire extinguishers were inspected by 3rd party in the Company. It is planned to do the Hydrostatic test in the coming year (once in 5-years as standar practice)

Monthly targets is 1105 for fire extinguisher and for Hydrostatic test is once in 5-years as standar practice', N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 1, 1, 1, N'Excel import', GETDATE()),
        (@K, 2, 1, 1, N'Excel import', GETDATE()),
        (@K, 3, 1, 1, N'Excel import', GETDATE()),
        (@K, 4, 1, 1, N'Excel import', GETDATE()),
        (@K, 5, 1, 1, N'Excel import', GETDATE()),
        (@K, 6, 1, NULL, N'Excel import', GETDATE()),
        (@K, 7, 1, NULL, N'Excel import', GETDATE()),
        (@K, 8, 1, NULL, N'Excel import', GETDATE()),
        (@K, 9, 1, NULL, N'Excel import', GETDATE()),
        (@K, 10, 1, NULL, N'Excel import', GETDATE()),
        (@K, 11, 1, NULL, N'Excel import', GETDATE()),
        (@K, 12, 1, NULL, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 12, N'To establish a cohesive, robust, and adaptable governance framework.', N'To establish a cohesive, robust, and adaptable governance framework.', N'Establish a cohesive, robust, and adaptable governance framework.', N'Overdue Audit Observations (Internal and External)', N'Number of Overdue Audit Observations
Note: Both Internal & External Audit Observations will be reported.', N'Number', N'Lower', N'LAST',
            NULL, 2, 0, 1, 1, NULL, NULL, NULL, N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 1, 0, 2, N'Excel import', GETDATE()),
        (@K, 2, 0, 2, N'Excel import', GETDATE()),
        (@K, 3, 0, 2, N'Excel import', GETDATE()),
        (@K, 4, 0, 2, N'Excel import', GETDATE()),
        (@K, 5, 0, 1, N'Excel import', GETDATE()),
        (@K, 6, 0, NULL, N'Excel import', GETDATE()),
        (@K, 7, 0, NULL, N'Excel import', GETDATE()),
        (@K, 8, 0, NULL, N'Excel import', GETDATE()),
        (@K, 9, 0, NULL, N'Excel import', GETDATE()),
        (@K, 10, 0, NULL, N'Excel import', GETDATE()),
        (@K, 11, 0, NULL, N'Excel import', GETDATE()),
        (@K, 12, 0, NULL, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 13, N'To establish a cohesive, robust, and adaptable governance framework.', N'To establish a cohesive, robust, and adaptable governance framework.', N'Establish a cohesive, robust, and adaptable governance framework.', N'EPO compliance report submission to RC', N'Submission of EPO compliance reports on a quarterly basis to Royal commission', N'number', N'Higher', N'SUM',
            NULL, 3, 4, 1, 1, NULL, NULL, NULL, N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 3, 1, 1, N'Excel import', GETDATE()),
        (@K, 6, 1, NULL, N'Excel import', GETDATE()),
        (@K, 9, 1, NULL, N'Excel import', GETDATE()),
        (@K, 12, 1, NULL, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 14, N'To establish a cohesive, robust, and adaptable governance framework.', N'To establish a cohesive, robust, and adaptable governance framework.', N'Establish a cohesive, robust, and adaptable governance framework.', N'Noise survey report at fence line', N'Monthly monitoring of noise levels at fence line of Solb Steel', N'number', N'Higher', N'SUM',
            NULL, 6, 12, 1, 1, NULL, NULL, NULL, N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 1, 1, 1, N'Excel import', GETDATE()),
        (@K, 2, 1, 1, N'Excel import', GETDATE()),
        (@K, 3, 1, 1, N'Excel import', GETDATE()),
        (@K, 4, 1, 1, N'Excel import', GETDATE()),
        (@K, 5, 1, 1, N'Excel import', GETDATE()),
        (@K, 6, 1, NULL, N'Excel import', GETDATE()),
        (@K, 7, 1, NULL, N'Excel import', GETDATE()),
        (@K, 8, 1, NULL, N'Excel import', GETDATE()),
        (@K, 9, 1, NULL, N'Excel import', GETDATE()),
        (@K, 10, 1, NULL, N'Excel import', GETDATE()),
        (@K, 11, 1, NULL, N'Excel import', GETDATE()),
        (@K, 12, 1, NULL, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 15, N'To establish a cohesive, robust, and adaptable governance framework.', N'To establish a cohesive, robust, and adaptable governance framework.', N'To achieve the ESG Management objectives on annual basis as per  Road Map', N'Quarterly Sustainability Roadmap progress review meetings', N'Number of quarterly Sustainability Roadmap progress review meetings conducted', N'Number', N'Higher', N'SUM',
            0, 0, 4, 1, 1, NULL, NULL, NULL, N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 3, 1, 1, N'Excel import', GETDATE()),
        (@K, 6, 1, NULL, N'Excel import', GETDATE()),
        (@K, 9, 1, NULL, N'Excel import', GETDATE()),
        (@K, 12, 1, NULL, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 16, N'Achieve Zero Harm', N'To achieve zero harm', N'To achieve a work related Health Incident Frequency Rate (HIFR) of zero with 100% occupational health surveillance on annual basis', N'% of employees attended periodic medical examination', N'Number of employees attended periodic medical examination against targeted employees, in %', N'%', N'Higher', N'AVG',
            NULL, 0.815, 1, 1, 1, NULL, NULL, NULL, N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 1, 1, 1, N'Excel import', GETDATE()),
        (@K, 2, 1, 1, N'Excel import', GETDATE()),
        (@K, 3, 1, 1, N'Excel import', GETDATE()),
        (@K, 4, 1, 1, N'Excel import', GETDATE()),
        (@K, 5, 1, 1, N'Excel import', GETDATE()),
        (@K, 6, 1, NULL, N'Excel import', GETDATE()),
        (@K, 7, 1, NULL, N'Excel import', GETDATE()),
        (@K, 8, 1, NULL, N'Excel import', GETDATE()),
        (@K, 9, 1, NULL, N'Excel import', GETDATE()),
        (@K, 10, 1, NULL, N'Excel import', GETDATE()),
        (@K, 11, 1, NULL, N'Excel import', GETDATE()),
        (@K, 12, 1, NULL, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 17, N'Achieve Zero Harm', N'To achieve zero harm', N'To achieve a work related Health Incident Frequency Rate (HIFR) of zero with 100% occupational health surveillance on annual basis', N'Health,  Safety  & Well-being Awareness Session', N'Total Health & Well-being Awareness sessions (either online/offline) to be conducted', N'Number', N'Higher', N'SUM',
            NULL, 35, 48, 1, 1, NULL, N'As part of the monthly HSE campaign, the Safety Department will share one safety topic every month through email. This will include one safety poster, Video or a safety moment (written or visual). All departments are required to print and display the shared materials at key locations and discuss the topic during pre-job safety briefings.
During site visits, the HSE Team will verify employee awareness by asking questions related to the monthly topic. If employees are not aware, the HSE Team will provide clarification and repeat the campaign message.
To enhance awareness, the HSE Department will run four campaigns per month, using different types of materials such as posters, memos, safety moments, videos, or other written/visual content.
It is the responsibility of the Department Head or the designated safety representative to ensure that each monthly safety topic is communicated and explained to all employees through toolbox talks, training sessions, or departmental briefings.
Monthly Target:
04 HSE campaigns per month (1 topic delivered through 4 different communication formats).
100% display and communication of the monthly safety topic in all departments.', N'As part of the monthly HSE campaign, the Safety Department will share one safety topic every month through email. This will include one safety poster, Video or a safety moment (written or visual). All departments are required to print and display the shared materials at key locations and discuss the topic during pre-job safety briefings.
During site visits, the HSE Team will verify employee awareness by asking questions related to the monthly topic. If employees are not aware, the HSE Team will provide clarification and repeat the campaign message.
To enhance awareness, the HSE Department will run four campaigns per month, using different types of materials such as posters, memos, safety moments, videos, or other written/visual content.
It is the responsibility of the Department Head or the designated safety representative to ensure that each monthly safety topic is communicated and explained to all employees through toolbox talks, training sessions, or departmental briefings.
Monthly Target:
04 HSE campaigns per month (1 topic delivered through 4 different communication formats).
100% display and communication of the monthly safety topic in all departments.', N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 1, 4, 4, N'Excel import', GETDATE()),
        (@K, 2, 4, 4, N'Excel import', GETDATE()),
        (@K, 3, 4, 4, N'Excel import', GETDATE()),
        (@K, 4, 4, 4, N'Excel import', GETDATE()),
        (@K, 5, 4, 4, N'Excel import', GETDATE()),
        (@K, 6, 4, NULL, N'Excel import', GETDATE()),
        (@K, 7, 4, NULL, N'Excel import', GETDATE()),
        (@K, 8, 4, NULL, N'Excel import', GETDATE()),
        (@K, 9, 4, NULL, N'Excel import', GETDATE()),
        (@K, 10, 4, NULL, N'Excel import', GETDATE()),
        (@K, 11, 4, NULL, N'Excel import', GETDATE()),
        (@K, 12, 4, NULL, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 18, N'Achieve Zero Harm', N'To achieve zero harm', N'Zero injuries & zero fatalities', N'Trends in areas affecting employees health', N'Total days lost through sick leave reported in different health categories', N'Number', N'Lower', N'SUM',
            NULL, 1144, NULL, 1, 1, NULL, NULL, NULL, N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 1, NULL, 170, N'Excel import', GETDATE()),
        (@K, 2, NULL, 124, N'Excel import', GETDATE()),
        (@K, 3, NULL, 120, N'Excel import', GETDATE()),
        (@K, 4, NULL, 207, N'Excel import', GETDATE()),
        (@K, 5, NULL, 212, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 19, N'To establish a cohesive, robust, and adaptable governance framework.', N'To establish a cohesive, robust, and adaptable governance framework.', N'Establish a cohesive, robust, and adaptable governance framework.', N'Traffic Voilations', N'No. of traffic violations reported', N'Number', N'Lower', N'SUM',
            NULL, 100, 60, 1, 1, NULL, N'40% reduction from the previous levels', NULL, N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 1, 5, 10, N'Excel import', GETDATE()),
        (@K, 2, 5, 12, N'Excel import', GETDATE()),
        (@K, 3, 5, 9, N'Excel import', GETDATE()),
        (@K, 4, 5, 8, N'Excel import', GETDATE()),
        (@K, 5, 5, 3, N'Excel import', GETDATE()),
        (@K, 6, 5, NULL, N'Excel import', GETDATE()),
        (@K, 7, 5, NULL, N'Excel import', GETDATE()),
        (@K, 8, 5, NULL, N'Excel import', GETDATE()),
        (@K, 9, 5, NULL, N'Excel import', GETDATE()),
        (@K, 10, 5, NULL, N'Excel import', GETDATE()),
        (@K, 11, 5, NULL, N'Excel import', GETDATE()),
        (@K, 12, 5, NULL, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 20, N'To establish a cohesive, robust, and adaptable governance framework.', N'To establish a cohesive, robust, and adaptable governance framework.', N'Establish a cohesive, robust, and adaptable governance framework.', N'Traffic Incidents', N'No. of traffic incidents reported', N'Number', N'Lower', N'SUM',
            NULL, 1, 0, 1, 1, NULL, NULL, NULL, N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 1, 0, 0, N'Excel import', GETDATE()),
        (@K, 2, 0, 0, N'Excel import', GETDATE()),
        (@K, 3, 0, 0, N'Excel import', GETDATE()),
        (@K, 4, 0, 0, N'Excel import', GETDATE()),
        (@K, 5, 0, 0, N'Excel import', GETDATE()),
        (@K, 6, 0, NULL, N'Excel import', GETDATE()),
        (@K, 7, 0, NULL, N'Excel import', GETDATE()),
        (@K, 8, 0, NULL, N'Excel import', GETDATE()),
        (@K, 9, 0, NULL, N'Excel import', GETDATE()),
        (@K, 10, 0, NULL, N'Excel import', GETDATE()),
        (@K, 11, 0, NULL, N'Excel import', GETDATE()),
        (@K, 12, 0, NULL, N'Excel import', GETDATE());

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 21, N'To establish a cohesive, robust, and adaptable governance framework.', N'To establish a cohesive, robust, and adaptable governance framework.', N'To reduce the risk rating of identified top 20 controllable risks by 40% on annual basis', N'Reduction in severity of identified controllable risks against target.', N'No. of identified Risk''s severity reduced', N'Number', N'Lower', N'SUM',
            NULL, NULL, NULL, 1, 1, NULL, N'To be discussed further with the top management on reporting of this KPI across all related functions.', N'Risk section is transferd to compliance departments.', N'Excel import');
    SET @K = SCOPE_IDENTITY();

    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType, Aggregation,
                        PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (2026, 22, N'Achieve Zero Harm', N'To achieve zero harm', N'To design and implement new ideas and processes to help drive continuous improvement.', N'1) Score-Based HSE Inspection System
2) Implementation of Sustainability Roadmap of Solb Steel.', N'Average Percentage Score of Quarterly HSE Inspections Across All Departments.', N'Number', N'Higher', N'SUM',
            NULL, 2, 2, 1, 0, N'1) Score-Based HSE Inspection System
2) Implementation of Sustainability Roadmap of Solb Steel.', N'Please refer to the initiative sheets for details.', N'Please refer to the initiative sheets for details.', N'Excel import');
    SET @K = SCOPE_IDENTITY();
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate) VALUES
        (@K, 1, NULL, 2, N'Excel import', GETDATE()),
        (@K, 2, NULL, 2, N'Excel import', GETDATE()),
        (@K, 3, NULL, 2, N'Excel import', GETDATE()),
        (@K, 4, NULL, 2, N'Excel import', GETDATE()),
        (@K, 5, NULL, 2, N'Excel import', GETDATE());

    INSERT dbo.SherInitiative (KpiYear, SortNo, InitiativeName, Description, ExpectedImpact, InitiativeOwner, StartDate, DueDate, ProgressSinceLast,
                               ActualCompletionDate, Budget, CurrentYearPlan, CommittedPayments, ActualPayments, OverallAssessment, CreatedBy)
    VALUES (2026, 1, N'Score Based-HSE inspection System', N'Development and implementation of a score-based Health, Safety, and Environment (HSE) inspection system to standardize on-site inspections, enhance reporting quality, and support data-driven decision-making across all departments. The system involves detailed bi-monthly inspections covering observations, interviews, documentation reviews, and procedure compliance. A minimum of four and up to six comprehensive inspections will be carried out during 2026.
The initiative addresses long-pending issues, ensures follow-up actions, strengthens preparedness for RC inspections (Safety Certificates and Environmental Permit to Operate), and supports ISO Integrated Management System compliance. SHER inspection teams, accompanied by departmental Points of Contact (POCs), will conduct inspections based on a predefined scope, starting with a kickoff meeting and concluding with an exit meeting.
Departmental HSE scores will be formally shared through detailed reports, and an overall HSE Performance Scorecard for each department will be issued to management for their review and further actions.', N'01- Data-driven evaluation of HSE performance across all departments.
02- Clear identification of improvement opportunities using scored inspection outcomes, including planning targeted training to enhance skills.
03- Recognition and appreciation of departments demonstrating top HSE performance.
04- Issuance of HSE violation notices for consistently poor performance.
05- Strengthened compliance and alignment with ISO standards through structured, measurable inspection criteria.', N'Waseem Rafique', '2025-11-20', '2026-06-30', N'Pilot project (trial of the Score-Based HSE Inspection System) has been completed, and result analysis is currently in progress. The full launch is planned for January 2026. The pilot project scores will be used as the official 2025 HSE Annual Performance results and will serve as the basis for finalizing Rewards and Recognition.
Pilot project (trial of score-based HSE inspection) executed during November–December 2025. Results are currently under compilation and review. Based on findings, a formal procedure will be developed for implementation across all Solb Steel functions.',
            '2026-05-30', N'not applicable at this stage', N'Execute the pilot project, analyze results, and draft the official policy and procedure. Prepare for implementation of the score-based inspection system across all operational and maintenance departments.', N'N/A', N'N/A', N'The Score-Based Inspection System has shown a positive annual impact in Q1-2026, achieving an average inspection score of 79.6%, with the process continuing across all departments. The system has enhanced the sense of responsibility at both individual and departmental levels and has successfully identified and addressed areas of opportunity. It also provides a clear roadmap for measuring, monitoring, and continuously improving departmental HSE performance.', N'Excel import');
    SET @I = SCOPE_IDENTITY();
    INSERT dbo.SherInitiativeTask (InitiativeID, SortNo, TaskName, Responsible, StartDate, DueDate, EndDate, Progress, Justification) VALUES
        (@I, 1, N'Task 1 Pilot project execution to check effectiveness, improve the area of opportunity, data based decision making for departmetnal annual HSE performance of 2025', N'SHER department inspection team led by Safety specialist', '2025-11-20', '2025-12-20', '2025-12-15', 1, N'Result issued to all relevant departments, and considered for Reward & Recognition for 2025 as well.'),
        (@I, 2, N'Task 2 – Development of Procedures. Development of procedures for proper implementation across all functions.', N'SHER department led by Safety specialist', '2025-12-15', '2026-01-30', '2026-01-15', 1, N'Procedure integrated ISO requirements, RC expectations, and scored-inspection methodology.'),
        (@I, 3, N'Task 3 Launch of Initiative (From Jan 2026) Full launch of the Score-Based HSE Inspection System.', N'SHER Department', '2026-01-01', '2026-03-31', '2026-04-15', 1, N'Q1-2026 Score based inspection completed and score card issued to all departments'),
        (@I, 4, N'Task 4 Initiative Annual Impact Report: evalution and impact analysis', N'Safety Specialist', '2026-04-01', '2026-06-30', '2026-05-30', 1, N'The Score-Based Inspection System has shown a positive annual impact in Q1-2026, achieving an average inspection score of 79.6%, with the process continuing across all departments. The system has enhanced the sense of responsibility at both individual and departmental levels and has successfully identified and addressed areas of opportunity. It also provides a clear roadmap for measuring, monitoring, and continuously improving departmental HSE performance.');

    INSERT dbo.SherInitiative (KpiYear, SortNo, InitiativeName, Description, ExpectedImpact, InitiativeOwner, StartDate, DueDate, ProgressSinceLast,
                               ActualCompletionDate, Budget, CurrentYearPlan, CommittedPayments, ActualPayments, OverallAssessment, CreatedBy)
    VALUES (2026, 2, N'Implementation of Sustainability Roadmap of Solb Steel.', N'To have a targeted approach for the 12 principles based on the listed KPI''s for each of the principle and progress towards a resilient and sustainable future of Solb Steel company.', N'To be proactive in the domain of Sustainabiliy and mitigate the risks of Environmental, social and governance principles.', N'HSE Manager', '2025-11-01', '2026-10-15', N'We have drafted the roadmap and sent internally for comments. Once this gets finalized, we will send this for review.',
            NULL, N'Under discussion', N'To prepare and finalize the Sustainability Roadmap to 2030', 0, 0, N'We have drafted the roadmap and sent internally for comments. Once this gets finalized, we will send this for review.', N'Excel import');
    SET @I = SCOPE_IDENTITY();
    INSERT dbo.SherInitiativeTask (InitiativeID, SortNo, TaskName, Responsible, StartDate, DueDate, EndDate, Progress, Justification) VALUES
        (@I, 1, N'Develop and approval of the Sustainaility roadmap for Solb Steel', N'Bharath Polisetty', '2025-11-01', '2026-01-15', '2026-02-28', 1, NULL),
        (@I, 2, N'Develop the Governance structure for review and reporting of Sustainability Roadmap progress.', N'Bharath Polisetty', '2026-01-16', '2026-03-31', '2026-03-15', 1, NULL),
        (@I, 3, N'Identification of KPIs, setting the targets, finalization of action plan for monitoring the progress of Sustainablity Roadmap', N'Bharath Polisetty', '2026-04-01', '2026-06-30', NULL, 0.6, NULL),
        (@I, 4, N'Development of Policies and Procedures', N'Bharath Polisetty', '2026-07-01', '2026-08-31', NULL, NULL, NULL),
        (@I, 5, N'Sustainability Roadmap progress review meeting with Sustainability action group', N'Bharath Polisetty', '2026-09-01', '2026-09-30', NULL, NULL, NULL),
        (@I, 6, N'Initiative closure', N'Bharath Polisetty', '2026-10-01', '2026-10-15', NULL, NULL, NULL);

    COMMIT TRANSACTION;
END
GO

/* Check */
SELECT 'SherKpi' AS TableName, COUNT(*) AS Rows FROM dbo.SherKpi WHERE KpiYear = 2026
UNION ALL SELECT 'SherKpiMonthly', COUNT(*) FROM dbo.SherKpiMonthly m JOIN dbo.SherKpi k ON k.KpiID = m.KpiID WHERE k.KpiYear = 2026
UNION ALL SELECT 'SherInitiative', COUNT(*) FROM dbo.SherInitiative WHERE KpiYear = 2026
UNION ALL SELECT 'SherInitiativeTask', COUNT(*) FROM dbo.SherInitiativeTask t JOIN dbo.SherInitiative i ON i.InitiativeID = t.InitiativeID WHERE i.KpiYear = 2026;
GO
