-- EHSS Monthly Performance report: monthly input table.
-- Run once on 10.1.10.115\PROD01, database Production_Solb, with an account that can create tables.

USE Production_Solb;
GO

IF OBJECT_ID(N'dbo.EhssMonthlyInput', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.EhssMonthlyInput
    (
        ReportMonth   date           NOT NULL,
        IndicatorKey  varchar(20)    NOT NULL,
        TargetText    nvarchar(100)  NULL,
        PreviousText  nvarchar(100)  NULL,
        CurrentText   nvarchar(200)  NULL,
        YtdText       nvarchar(100)  NULL,
        TrendStatus   char(1)        NULL,
        AnnualStatus  char(1)        NULL,
        Remarks       nvarchar(2000) NULL,
        UpdatedBy     nvarchar(256)  NOT NULL,
        UpdatedUtc    datetime2(0)   NOT NULL,
        CONSTRAINT PK_EhssMonthlyInput PRIMARY KEY (ReportMonth, IndicatorKey),
        CONSTRAINT CK_EhssMonthlyInput_Month CHECK (DAY(ReportMonth) = 1),
        CONSTRAINT CK_EhssMonthlyInput_Trend CHECK (TrendStatus IN ('G', 'A', 'R', 'N')),
        CONSTRAINT CK_EhssMonthlyInput_Annual CHECK (AnnualStatus IN ('G', 'A', 'R', 'N'))
    );
END;
GO

-- The portal connects as WebReportViewer.
GRANT SELECT, INSERT, UPDATE ON dbo.EhssMonthlyInput TO WebReportViewer;
GO
