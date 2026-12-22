/* =====================================================================
   Fire & Emergency Services - daily log (EHSS)
   Database : Production_Solb
   - Creates 1 NEW table dbo.FireDailyLog (only if it does not exist yet).
   - Loads 01-15 December 2026 from Fire_Data_for_EHSS_dashboard.xlsx
     (only if no December 2026 day exists yet).
   - Does NOT change or delete any existing table or data.
   ===================================================================== */
USE Production_Solb;
GO
IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF OBJECT_ID('dbo.FireDailyLog', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.FireDailyLog
    (
        LogDate            DATE           NOT NULL CONSTRAINT PK_FireDailyLog PRIMARY KEY,
        GenuineAlarms      INT            NULL,
        FalseAlarms        INT            NULL,
        SystemFaults       INT            NULL,
        EmergencyCalls     INT            NULL,
        IncidentsAttended  INT            NULL,
        Patrols            INT            NULL,
        Drills             INT            NULL,
        TruckStatus        NVARCHAR(20)   NULL,   -- Ready / Not Ready
        Manpower           NVARCHAR(20)   NULL,   -- Available / Shortage
        CommsSystem        NVARCHAR(20)   NULL,   -- Operational / Not Operational
        PumpStatus         NVARCHAR(20)   NULL,   -- Available / Unavailable
        TrainingSessions   INT            NULL,
        Participants       INT            NULL,
        Remarks            NVARCHAR(1000) NULL,
        CreatedBy          NVARCHAR(100)  NULL,
        CreatedDate        DATETIME       NOT NULL CONSTRAINT DF_FireDailyLog_CreatedDate DEFAULT (GETDATE()),
        UpdatedBy          NVARCHAR(100)  NULL,
        UpdatedDate        DATETIME       NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.FireDailyLog WHERE LogDate >= '2026-12-01' AND LogDate < '2027-01-01')
    INSERT dbo.FireDailyLog (LogDate, GenuineAlarms, FalseAlarms, SystemFaults, EmergencyCalls, IncidentsAttended, Patrols, Drills,
                             TruckStatus, Manpower, CommsSystem, PumpStatus, TrainingSessions, Participants, CreatedBy)
    VALUES
        ('2026-12-01', 0, 1, 1, 0, 0, 4, 0, N'Ready', N'Available', N'Operational', N'Available', 1, 18, N'Excel import'),
        ('2026-12-02', 0, 2, 0, 0, 0, 4, 0, N'Ready', N'Available', N'Operational', N'Available', 0, 0, N'Excel import'),
        ('2026-12-03', 0, 0, 1, 1, 0, 3, 0, N'Ready', N'Available', N'Operational', N'Available', 1, 14, N'Excel import'),
        ('2026-12-04', 0, 1, 0, 0, 0, 4, 0, N'Ready', N'Available', N'Operational', N'Available', 0, 0, N'Excel import'),
        ('2026-12-05', 0, 0, 0, 0, 0, 4, 0, N'Ready', N'Available', N'Operational', N'Available', 1, 22, N'Excel import'),
        ('2026-12-06', 0, 1, 2, 0, 0, 4, 0, N'Ready', N'Available', N'Operational', N'Available', 0, 0, N'Excel import'),
        ('2026-12-07', 0, 0, 0, 0, 0, 5, 0, N'Ready', N'Available', N'Operational', N'Available', 1, 16, N'Excel import'),
        ('2026-12-08', 0, 1, 0, 0, 0, 4, 0, N'Ready', N'Available', N'Operational', N'Available', 0, 0, N'Excel import'),
        ('2026-12-09', 0, 0, 1, 0, 0, 4, 0, N'Ready', N'Available', N'Operational', N'Available', 1, 20, N'Excel import'),
        ('2026-12-10', 0, 2, 1, 0, 0, 4, 0, N'Ready', N'Available', N'Operational', N'Available', 0, 0, N'Excel import'),
        ('2026-12-11', 0, 0, 0, 0, 0, 3, 0, N'Ready', N'Available', N'Operational', N'Available', 1, 15, N'Excel import'),
        ('2026-12-12', 0, 1, 0, 0, 0, 4, 0, N'Ready', N'Available', N'Operational', N'Available', 0, 0, N'Excel import'),
        ('2026-12-13', 0, 0, 0, 0, 0, 4, 0, N'Ready', N'Available', N'Operational', N'Available', 1, 19, N'Excel import'),
        ('2026-12-14', 0, 1, 1, 0, 0, 4, 0, N'Ready', N'Available', N'Operational', N'Available', 0, 0, N'Excel import'),
        ('2026-12-15', 0, 2, 2, 1, 0, 4, 0, N'Ready', N'Available', N'Operational', N'Available', 1, 21, N'Excel import');
GO

SELECT COUNT(*) AS DecemberDays FROM dbo.FireDailyLog WHERE LogDate >= '2026-12-01' AND LogDate < '2027-01-01';
GO
