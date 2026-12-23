USE Production_Solb;
/* READ ONLY: lists tables, row counts and columns for dashboard data sources. Changes nothing. */
SET NOCOUNT ON;
SELECT '#TABLE' AS K, s.name + '.' + t.name AS TableName, CAST(SUM(p.rows) AS varchar(20)) AS Info
FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id
JOIN sys.partitions p ON p.object_id = t.object_id AND p.index_id IN (0,1)
GROUP BY s.name, t.name
UNION ALL
SELECT '#COL', c.TABLE_SCHEMA + '.' + c.TABLE_NAME, c.COLUMN_NAME + ' ' + c.DATA_TYPE
FROM INFORMATION_SCHEMA.COLUMNS c
WHERE c.TABLE_NAME LIKE '%SMP%' OR c.TABLE_NAME LIKE '%Bundl%' OR c.TABLE_NAME LIKE '%SupplyChain%'
   OR c.TABLE_NAME LIKE '%Consumption%' OR c.TABLE_NAME LIKE '%Target%' OR c.TABLE_NAME LIKE '%Plan%'
   OR c.TABLE_NAME LIKE '%Order%' OR c.TABLE_NAME LIKE '%Sales%' OR c.TABLE_NAME LIKE '%Material%'
   OR c.TABLE_NAME LIKE '%CCM%' OR c.TABLE_NAME LIKE '%Billet%' OR c.TABLE_NAME LIKE '%Rolling%'
   OR c.TABLE_NAME LIKE '%Stock%' OR c.TABLE_NAME LIKE '%Grade%' OR c.TABLE_NAME LIKE '%Production%'
   OR c.TABLE_NAME LIKE '%Dispatch%' OR c.TABLE_NAME LIKE '%Collection%' OR c.TABLE_NAME LIKE '%Heat%'
ORDER BY 1 DESC, 2, 3;
