IF OBJECT_ID(N'dbo.OperationsKpiMonthlyInput', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.OperationsKpiMonthlyInput
    (
        ReportMonth date NOT NULL,
        KpiID int NOT NULL,
        Actual decimal(19, 6) NULL,
        UpdatedBy nvarchar(256) NOT NULL,
        UpdatedUtc datetime2(0) NOT NULL,
        CONSTRAINT PK_OperationsKpiMonthlyInput PRIMARY KEY (ReportMonth, KpiID),
        CONSTRAINT CK_OperationsKpiMonthlyInput_Month CHECK (DAY(ReportMonth) = 1),
        CONSTRAINT CK_OperationsKpiMonthlyInput_Actual CHECK (Actual >= 0)
    );
END;
