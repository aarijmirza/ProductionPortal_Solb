USE Production_Solb;
/* READ ONLY: sample rows for dashboard binding. Changes nothing. */
SET NOCOUNT ON;
SELECT TOP 5 'SMP' AS Src, [Date], TotalCastedTon, ProductionPlan, NoOfHeats, DRI_HBI, DRI_OLD_DRI, HBI, ScrapCharge, ScrapConsumption, Lime, LFLime, DoloLime, ChargeCoal, CalcinedCarbon, FeSi, SiMn, EAFElectrode, LRFElectrode, Flourspar, RiceHusk, StatusID FROM dbo.SMPDayWiseProduction ORDER BY [Date] DESC;
SELECT MIN([Date]) AS MinDate, MAX([Date]) AS MaxDate, COUNT(*) AS N FROM dbo.SMPDayWiseProduction WHERE StatusID = 1;
SELECT TOP 8 'BUNDLE' AS Src, [Date], Plant, Profile, Size, SteelGrade, TheoriticalWeight, TotalActualWeight, StatusID FROM dbo.BundlingSection ORDER BY [Date] DESC;
SELECT Plant, Profile, Size, COUNT(*) AS N, SUM(TheoriticalWeight) AS W, MIN([Date]) AS D1, MAX([Date]) AS D2 FROM dbo.BundlingSection WHERE StatusID = 1 AND [Date] >= '2026-11-01' GROUP BY Plant, Profile, Size ORDER BY Plant, Profile, Size;
SELECT TOP 10 'RMDT' AS Src, Plant, TargetDate, DailyProductionTarget, StatusID FROM dbo.RollingMillDailyTargets ORDER BY TargetDate DESC;
SELECT TOP 10 'RMT' AS Src, Plant, [Year], [Month], Profile, Size, ProductionTarget, StatusID FROM dbo.RollingMillTargets ORDER BY ID DESC;
SELECT 'CCMD' AS Src, H.ReportDate, D.Grade, COUNT(*) AS N, SUM(D.TotalWeight) AS TotalWeight, SUM(D.PrimeBilletWeight) AS Prime FROM dbo.CCMDailyProductionReportDetail D JOIN dbo.CCMDailyProductionReport H ON H.ID = D.ReportID WHERE D.StatusID = 1 AND H.StatusID = 1 GROUP BY H.ReportDate, D.Grade ORDER BY H.ReportDate DESC;
SELECT 'CCM' AS Src, CAST([Date] AS date) AS D, Grade, COUNT(*) AS N, SUM(BilletTotalWeight) AS W FROM dbo.CCM WHERE StatusID = 1 GROUP BY CAST([Date] AS date), Grade ORDER BY 2 DESC;
SELECT TOP 5 'EAF' AS Src, * FROM dbo.ElectricArcFurnace ORDER BY ID DESC;
SELECT TOP 15 'RCV' AS Src, R.ItemName, R.MaterialType, R.Quantity, S.ReportDate FROM dbo.SupplyChainReceivedMaterial R JOIN dbo.SupplyChainDaily S ON S.ID = R.SupplyChainDailyID ORDER BY S.ReportDate DESC;
SELECT 'RCVITEMS' AS Src, MaterialType, ItemName, COUNT(*) AS N FROM dbo.SupplyChainReceivedMaterial GROUP BY MaterialType, ItemName ORDER BY 2, 3;
SELECT TOP 3 'SCD' AS Src, ReportDate, DRI, HBI, Scrap, Billet, Rebar, WireRodCoil, DailyDispatch, MTDDispatch FROM dbo.SupplyChainDaily WHERE ISNULL(StatusID,1)=1 ORDER BY ReportDate DESC;
SELECT 'GRADES' AS Src, SteelGrade, SpecGrade, Width, Length FROM dbo.BilletGrades;
