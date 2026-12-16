USE [Production_Solb];

IF COL_LENGTH('dbo.UserRole', 'FormControllers') IS NULL
    ALTER TABLE dbo.UserRole ADD FormControllers nvarchar(max) NULL;
