USE [Production_Solb];

IF COL_LENGTH('dbo.SMPDelayDaywise', 'UpdatedEquipment') IS NULL
    ALTER TABLE dbo.SMPDelayDaywise ADD UpdatedEquipment nvarchar(250) NULL;
