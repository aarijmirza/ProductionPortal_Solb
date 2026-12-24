USE Production_Solb;
GO
/* =========================================================
   EHSS - Environment Dashboard (Env_dashboard.xlsx)
   Creates dbo.EnvironmentMonthly: one row per year + month,
   Target and Actual for each parameter.
   Safe to run more than once. Nothing is deleted or changed.
   ========================================================= */
SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.EnvironmentMonthly', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.EnvironmentMonthly
    (
        PeriodYear  INT NOT NULL,
        PeriodMonth TINYINT NOT NULL,
        CrudeSteelTarget DECIMAL(18, 4) NULL,
        CrudeSteelActual DECIMAL(18, 4) NULL,
        PurchasedBilletsTarget DECIMAL(18, 4) NULL,
        PurchasedBilletsActual DECIMAL(18, 4) NULL,
        RebarsTarget DECIMAL(18, 4) NULL,
        RebarsActual DECIMAL(18, 4) NULL,
        WirerodsTarget DECIMAL(18, 4) NULL,
        WirerodsActual DECIMAL(18, 4) NULL,
        GhgIntensityTarget DECIMAL(18, 4) NULL,
        GhgIntensityActual DECIMAL(18, 4) NULL,
        ParticulateIntensityTarget DECIMAL(18, 4) NULL,
        ParticulateIntensityActual DECIMAL(18, 4) NULL,
        EnergyIntensityTarget DECIMAL(18, 4) NULL,
        EnergyIntensityActual DECIMAL(18, 4) NULL,
        WaterIntensityTarget DECIMAL(18, 4) NULL,
        WaterIntensityActual DECIMAL(18, 4) NULL,
        ByProductGenerationTarget DECIMAL(18, 4) NULL,
        ByProductGenerationActual DECIMAL(18, 4) NULL,
        ByProductSalesTarget DECIMAL(18, 4) NULL,
        ByProductSalesActual DECIMAL(18, 4) NULL,
        Remarks     NVARCHAR(1000) NULL,
        CreatedBy   NVARCHAR(100) NULL,
        CreatedDate DATETIME NOT NULL CONSTRAINT DF_EnvironmentMonthly_Created DEFAULT (GETDATE()),
        UpdatedBy   NVARCHAR(100) NULL,
        UpdatedDate DATETIME NULL,
        CONSTRAINT PK_EnvironmentMonthly PRIMARY KEY (PeriodYear, PeriodMonth),
        CONSTRAINT CK_EnvironmentMonthly_Month CHECK (PeriodMonth BETWEEN 1 AND 12)
    );
END;
GO

SELECT 'EnvironmentMonthly' AS TableName, COUNT(*) AS ExistingRows FROM dbo.EnvironmentMonthly;
