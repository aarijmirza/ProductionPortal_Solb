USE Production_Solb;
/* READ ONLY: definitions of the heat summary procedures. Changes nothing. */
SET NOCOUNT ON;
SELECT 'P_' + name AS K, REPLACE(REPLACE(OBJECT_DEFINITION(object_id), CHAR(13), ' '), CHAR(10), ' ') AS Def FROM sys.procedures WHERE name IN ('sp_GetEAF_ByDate', 'sp_GetLF_ByDate', 'sp_GetCCMDailyHeatSummary');
