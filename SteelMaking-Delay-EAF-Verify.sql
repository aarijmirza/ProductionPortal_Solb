USE [Production_Solb];
GO

-- Set the date range and, optionally, the delay record ID to verify.
DECLARE @FromDate date = '2026-12-01';
DECLARE @ToDate date = '2026-12-20';
DECLARE @DelayID int = NULL;
DECLARE @ToExclusive date = DATEADD(day, 1, @ToDate);

-- Same inclusive date range used by Steel Making Delay List.
SELECT ID, ProductionDate, DelayCode, Area, Equipment, UpdatedEquipment,
       DelayDescription, ShiftGroup, DelayStart, DelayFinish, TotalMinutes,
       UpdatedBy, UpdatedDate
FROM dbo.SMPDelayDaywise
WHERE ISNULL(StatusID, 1) = 1
  AND ProductionDate >= @FromDate
  AND ProductionDate < @ToExclusive
  AND (@DelayID IS NULL OR ID = @DelayID)
ORDER BY ProductionDate DESC, ID DESC;

-- Same date bounds passed by Electric Arc Furnace List.
EXEC dbo.sp_GetEAF_ByDate @FromDate = @FromDate, @ToDate = @ToExclusive;
GO
