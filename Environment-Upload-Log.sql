USE Production_Solb;
GO
/* =========================================================
   EHSS - Environment Excel upload history
   Creates dbo.EnvironmentUploadLog (who uploaded which file).
   Safe to run more than once. Nothing is deleted or changed.
   ========================================================= */
SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.EnvironmentUploadLog', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.EnvironmentUploadLog
    (
        ID           INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_EnvironmentUploadLog PRIMARY KEY,
        PeriodYear   INT NOT NULL,
        FileName     NVARCHAR(260) NULL,
        MonthsSaved  INT NOT NULL CONSTRAINT DF_EnvironmentUploadLog_Months DEFAULT (0),
        ValuesSaved  INT NOT NULL CONSTRAINT DF_EnvironmentUploadLog_Values DEFAULT (0),
        UploadedBy   NVARCHAR(100) NULL,
        UploadedDate DATETIME NOT NULL CONSTRAINT DF_EnvironmentUploadLog_Date DEFAULT (GETDATE())
    );
    CREATE INDEX IX_EnvironmentUploadLog_Year ON dbo.EnvironmentUploadLog (PeriodYear, UploadedDate DESC);
END;
GO

SELECT 'EnvironmentUploadLog' AS TableName, COUNT(*) AS ExistingRows FROM dbo.EnvironmentUploadLog;
