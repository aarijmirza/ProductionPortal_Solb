/* =====================================================================
   Security & Gate Operations - monthly figures (EHSS)
   Database : Production_Solb
   - Creates 1 NEW table dbo.SecurityGateMonthly (only if it does not exist).
   - Does NOT change or delete any existing table or data.
   ===================================================================== */
USE Production_Solb;
GO

IF OBJECT_ID('dbo.SecurityGateMonthly', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.SecurityGateMonthly
    (
        PeriodYear          INT            NOT NULL,
        PeriodMonth         TINYINT        NOT NULL,
        TrucksDispatched    INT            NULL,
        TruckEntries        INT            NULL,
        Visitors            INT            NULL,
        Contractors         INT            NULL,
        BilletEntries       INT            NULL,
        ScrapEntries        INT            NULL,
        LimeEntries         INT            NULL,
        LpgEntries          INT            NULL,
        SecurityViolations  INT            NULL,
        IdCardsIssued       INT            NULL,
        SecurityPatrols     INT            NULL,
        SecurityIncidents   INT            NULL,
        KeyHighlight        NVARCHAR(500)  NULL,
        Remarks             NVARCHAR(MAX)  NULL,
        CreatedBy           NVARCHAR(100)  NULL,
        CreatedDate         DATETIME       NOT NULL CONSTRAINT DF_SecurityGateMonthly_CreatedDate DEFAULT (GETDATE()),
        UpdatedBy           NVARCHAR(100)  NULL,
        UpdatedDate         DATETIME       NULL,
        CONSTRAINT PK_SecurityGateMonthly PRIMARY KEY (PeriodYear, PeriodMonth),
        CONSTRAINT CK_SecurityGateMonthly_Month CHECK (PeriodMonth BETWEEN 1 AND 12)
    );
END
GO

SELECT name, create_date FROM sys.tables WHERE name = 'SecurityGateMonthly';
GO
