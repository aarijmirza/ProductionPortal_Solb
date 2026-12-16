IF COL_LENGTH('dbo.SMPDelayDaywise', 'Team') IS NULL
    ALTER TABLE dbo.SMPDelayDaywise ADD Team nvarchar(50) NULL;
IF COL_LENGTH('dbo.SMPDelayDaywise', 'ShiftIncharge') IS NULL
    ALTER TABLE dbo.SMPDelayDaywise ADD ShiftIncharge nvarchar(100) NULL;
IF COL_LENGTH('dbo.SMPDelayDaywise', 'HotOut') IS NULL
    ALTER TABLE dbo.SMPDelayDaywise ADD HotOut int NULL;
IF COL_LENGTH('dbo.SMPDelayDaywise', 'DelayType') IS NULL
    ALTER TABLE dbo.SMPDelayDaywise ADD DelayType nvarchar(100) NULL;
IF COL_LENGTH('dbo.SMPDelayDaywise', 'Component') IS NULL
    ALTER TABLE dbo.SMPDelayDaywise ADD Component nvarchar(250) NULL;
IF COL_LENGTH('dbo.SMPDelayDaywise', 'Reason') IS NULL
    ALTER TABLE dbo.SMPDelayDaywise ADD Reason nvarchar(max) NULL;
