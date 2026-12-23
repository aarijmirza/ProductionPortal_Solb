/*
    Planning dashboards: clears the figures that were only copied from the 14-Dec PDF and are not
    confirmed, so the dashboards show 0 until Planning enters the real figures.
      - SMP grade actuals (13-Dec figures)                -> empty (dashboard shows 0)
      - On-order of Calcined Carbon and Aluminum Sticks   -> empty (dashboard shows 0)
      - "Prepared by" name                                -> empty
    Only these columns of the new planning tables are changed. No rows are deleted.
*/
SET XACT_ABORT ON;
BEGIN TRANSACTION;
UPDATE dbo.PlanCampaignItem SET ManualActualMT = NULL WHERE Plant = N'SMP';
UPDATE dbo.RawMatMaterial SET OnOrderQty = NULL WHERE Material IN (N'Calcined Carbon', N'Aluminum Sticks');
UPDATE dbo.PlanCampaign SET PreparedBy = NULL;
UPDATE dbo.RawMatPlanYear SET PreparedBy = NULL;
COMMIT TRANSACTION;
SELECT (SELECT COUNT(*) FROM dbo.PlanCampaignItem WHERE Plant = N'SMP' AND ManualActualMT IS NULL) AS SmpGradesCleared,
       (SELECT COUNT(*) FROM dbo.RawMatMaterial WHERE OnOrderQty IS NULL AND Material IN (N'Calcined Carbon', N'Aluminum Sticks')) AS OnOrderCleared;
