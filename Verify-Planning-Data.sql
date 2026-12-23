USE Production_Solb;
/* READ ONLY: checks the data the Planning dashboards read (08-Dec-2026 to 22-Dec-2026). Changes nothing. */
SET NOCOUNT ON;
DECLARE @S date = '2026-12-08', @E date = '2026-12-22';
SELECT 'A_SMP_DAILY' AS K, [Date], COUNT(*) AS RowsPerDay, SUM(TotalCastedTon) AS CastedTon, MAX(ProductionPlan) AS SmpPlanInTable
FROM dbo.SMPDayWiseProduction WHERE StatusID = 1 AND [Date] BETWEEN @S AND @E GROUP BY [Date] ORDER BY [Date];
SELECT 'B_SMP_DUP_ALLSTATUS' AS K, [Date], StatusID, COUNT(*) AS N FROM dbo.SMPDayWiseProduction WHERE [Date] BETWEEN @S AND @E GROUP BY [Date], StatusID HAVING COUNT(*) > 1;
SELECT 'C_BUNDLE_PLANTS' AS K, ISNULL(Plant, '(null)') AS Plant, StatusID, COUNT(*) AS N, SUM(TheoriticalWeight) AS Theo, SUM(TotalActualWeight) AS Act
FROM dbo.BundlingSection WHERE [Date] >= @S AND [Date] < DATEADD(DAY, 1, @E) GROUP BY Plant, StatusID ORDER BY Plant, StatusID;
SELECT 'D_BUNDLE_DAILY' AS K, CAST([Date] AS date) AS D, Plant, SUM(TheoriticalWeight) AS Theo, SUM(TotalActualWeight) AS Act, COUNT(*) AS N
FROM dbo.BundlingSection WHERE StatusID = 1 AND [Date] >= @S AND [Date] < DATEADD(DAY, 1, @E) GROUP BY CAST([Date] AS date), Plant ORDER BY Plant, D;
SELECT 'E_BUNDLE_SIZES' AS K, Plant, Profile, Size, SUM(TheoriticalWeight) AS Theo, COUNT(*) AS N
FROM dbo.BundlingSection WHERE StatusID = 1 AND [Date] >= @S AND [Date] < DATEADD(DAY, 1, @E) GROUP BY Plant, Profile, Size ORDER BY Plant, Profile, Size;
SELECT 'F_BUNDLE_NULLWEIGHT' AS K, COUNT(*) AS N FROM dbo.BundlingSection WHERE StatusID = 1 AND [Date] >= @S AND TheoriticalWeight IS NULL;
SELECT 'G_RM_TARGETS' AS K, Plant, TargetDate, DailyProductionTarget FROM dbo.RollingMillDailyTargets WHERE StatusID = 1 AND TargetDate BETWEEN @S AND @E ORDER BY Plant, TargetDate;
SELECT 'H_PLAN' AS K, Plant, SUM(PlanMT) AS PlanTotal, SUM(CASE WHEN PlanDate <= @E THEN PlanMT END) AS PlanDueTo22 FROM dbo.PlanCampaignDaily GROUP BY Plant;
SELECT TOP 3 'I_SUPPLY' AS K, ReportDate, DRI, HBI, Scrap, MTDDispatch, StatusID FROM dbo.SupplyChainDaily ORDER BY ReportDate DESC, ID DESC;
