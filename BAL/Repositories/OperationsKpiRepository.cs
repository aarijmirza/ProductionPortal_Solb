using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using WebAPICode.Helpers;

namespace BAL.Repositories
{
    public class OperationsKpiRepository
    {
        private readonly DBHelper db = new DBHelper();

        public Dictionary<int, decimal?> GetPortalActuals(DateTime month)
        {
            const string query = @"
WITH Smp AS
(
    SELECT SUM(CAST(TotalCastedTon AS decimal(28, 8))) AS Tons,
        SUM(CAST(NoOfHeats AS decimal(28, 8))) AS Heats,
        AVG(CASE WHEN TotalCastedTon > 0 THEN CAST(SMPMaterialYield AS decimal(28, 8)) END) AS Yield,
        AVG(CASE WHEN TotalCastedTon > 0 THEN CAST(Availability AS decimal(28, 8)) END) AS Availability,
        AVG(CASE WHEN TotalCastedTon > 0 THEN CAST(EAFLF AS decimal(28, 8)) END) AS Power,
        AVG(CASE WHEN TotalCastedTon > 0 THEN CAST(LPG AS decimal(28, 8)) END) AS LPG,
        AVG(CASE WHEN TotalCastedTon > 0 THEN CAST(O2 AS decimal(28, 8)) END) AS Oxygen,
        AVG(CASE WHEN TotalCastedTon > 0 THEN CAST(N2 AS decimal(28, 8)) END) AS Nitrogen,
        AVG(CASE WHEN TotalCastedTon > 0 THEN CAST(Argon AS decimal(28, 8)) END) AS Argon,
        AVG(CASE WHEN TotalCastedTon > 0 THEN CAST(ScrapConsumption AS decimal(28, 8)) END) AS Scrap,
        AVG(CASE WHEN TotalCastedTon > 0 THEN CAST(FeSi AS decimal(28, 8)) END) AS FeSi,
        AVG(CASE WHEN TotalCastedTon > 0 THEN CAST(SiMn AS decimal(28, 8)) END) AS SiMn,
        AVG(CASE WHEN TotalCastedTon > 0 THEN CAST(EAFElectrode AS decimal(28, 8)) END) AS EAFElectrode,
        AVG(CASE WHEN TotalCastedTon > 0 THEN CAST(LRFElectrode AS decimal(28, 8)) END) AS LFElectrode,
        AVG(CASE WHEN TotalCastedTon > 0 THEN CAST(Flourspar AS decimal(28, 8)) END) AS Fluorspar,
        AVG(CASE WHEN TotalCastedTon > 0 THEN CAST(CalcinedCarbon AS decimal(28, 8)) END) AS Carbon,
        AVG(CASE WHEN TotalCastedTon > 0 THEN CAST(ChargeCoal AS decimal(28, 8)) END) AS Coal,
        AVG(CASE WHEN TotalCastedTon > 0 THEN CAST(RiceHusk AS decimal(28, 8)) END) AS RiceHusk,
        AVG(CASE WHEN TotalCastedTon > 0 THEN CAST(Lime AS decimal(28, 8)) + CAST(LFLime AS decimal(28, 8)) END) AS Lime,
        AVG(CASE WHEN TotalCastedTon > 0 THEN CAST(DoloLime AS decimal(28, 8)) END) AS DoloLime
    FROM dbo.SMPDayWiseProduction
    WHERE [Date] >= @Month AND [Date] < @End AND StatusID = 1
),
Finished AS
(
    SELECT SUM(CASE WHEN plant.Code = 'ROLLINGMILL1' THEN B.TheoriticalWeight END) AS RM1Tons,
        SUM(CASE WHEN plant.Code = 'ROLLINGMILL2' THEN B.TheoriticalWeight END) AS RM2Tons,
        SUM(CASE WHEN plant.Code = 'ROLLINGMILL1' AND UPPER(LTRIM(RTRIM(B.Profile))) IN ('RB', 'PB', 'RC', 'RIC', 'REBAR', 'PLAIN BAR', 'REBAR IN COIL') THEN B.TheoriticalWeight END) AS RM1Rebar,
        SUM(CASE WHEN plant.Code = 'ROLLINGMILL2' AND UPPER(LTRIM(RTRIM(B.Profile))) IN ('RB', 'PB', 'RC', 'RIC', 'REBAR', 'PLAIN BAR', 'REBAR IN COIL') THEN B.TheoriticalWeight END) AS RM2Rebar,
        SUM(CASE WHEN plant.Code = 'ROLLINGMILL2' AND UPPER(LTRIM(RTRIM(B.Profile))) LIKE 'W%' THEN B.TheoriticalWeight END) AS RM2WireRod
    FROM dbo.BundlingSection B
    CROSS APPLY (VALUES(REPLACE(UPPER(LTRIM(RTRIM(B.Plant))), ' ', ''))) plant(Code)
    WHERE B.[Date] >= @Month AND B.[Date] < @End AND B.StatusID = 1
),
Utilities AS
(
    SELECT SUM(CASE WHEN plant.Code IN ('RM1', 'ROLLINGMILL1') THEN P.FuelConsumption END) AS RM1Fuel,
        SUM(CASE WHEN plant.Code IN ('RM1', 'ROLLINGMILL1') THEN P.PowerConsumption END) AS RM1Power,
        SUM(CASE WHEN plant.Code IN ('RM1', 'ROLLINGMILL1') THEN P.WaterConsumption END) AS RM1Water,
        SUM(CASE WHEN plant.Code IN ('RM2', 'ROLLINGMILL2') THEN P.FuelConsumption END) AS RM2Fuel,
        SUM(CASE WHEN plant.Code IN ('RM2', 'ROLLINGMILL2') THEN P.PowerConsumption END) AS RM2Power,
        SUM(CASE WHEN plant.Code IN ('RM2', 'ROLLINGMILL2') THEN P.WaterConsumption END) AS RM2Water,
        SUM(CASE WHEN plant.Code IN ('SMP', 'STEELMAKING', 'STEELMAKINGPLANT') THEN P.WaterConsumption END) AS SMPWater
    FROM dbo.PlantConsumption P
    CROSS APPLY (VALUES(REPLACE(UPPER(LTRIM(RTRIM(P.Plant))), ' ', ''))) plant(Code)
    WHERE P.[Date] >= @Month AND P.[Date] < @End AND P.StatusID = 1
),
MillShifts AS
(
    SELECT DISTINCT CAST([Date] AS date) AS WorkDate, LTRIM(RTRIM(Plant)) AS Plant,
        UPPER(LTRIM(RTRIM(Shift))) AS ShiftName
    FROM dbo.RMShiftDetails
    WHERE [Date] >= @Month AND [Date] < @End AND StatusID = 1
        AND NULLIF(LTRIM(RTRIM(Shift)), '') IS NOT NULL
),
MillMinutes AS
(
    SELECT Plant, SUM(CASE WHEN ShiftName IN ('LONG MORNING', 'LONG NIGHT') THEN 720.0 ELSE 480.0 END) AS Minutes
    FROM MillShifts GROUP BY Plant
),
MillDelays AS
(
    SELECT LTRIM(RTRIM(Plant)) AS Plant, SUM(CAST(TotalDuration AS decimal(19, 4))) AS Total,
        SUM(CASE WHEN REPLACE(UPPER(LTRIM(RTRIM(DelayType))), ' ', '') IN ('SCHEDULED', 'SCHEDULEDDELAY', 'PLANNEDDOWNTIME')
            THEN CAST(TotalDuration AS decimal(19, 4)) ELSE 0 END) AS Planned,
        SUM(CASE WHEN REPLACE(UPPER(LTRIM(RTRIM(DelayType))), ' ', '') IN ('UNSCHEDULED', 'UNSCHEDULEDDELAY', 'UNPLANNEDDOWNTIME')
            THEN CAST(TotalDuration AS decimal(19, 4)) ELSE 0 END) AS Unplanned
    FROM dbo.PlantDelay
    WHERE [Date] >= @Month AND [Date] < @End AND StatusID = 1
    GROUP BY LTRIM(RTRIM(Plant))
),
MillBillets AS
(
    SELECT LTRIM(RTRIM(Plant)) AS Plant, SUM(TotalWeight) AS Tons
    FROM dbo.BilletDischarging
    WHERE [Date] >= @Month AND [Date] < @End AND StatusID = 1
    GROUP BY LTRIM(RTRIM(Plant))
),
MillMetrics AS
(
    SELECT M.Plant, M.Minutes, COALESCE(D.Unplanned, 0) AS Unplanned,
        CASE WHEN M.Minutes > COALESCE(D.Total, 0) THEN M.Minutes - COALESCE(D.Total, 0) ELSE 0 END AS RollingMinutes,
        CASE WHEN M.Minutes > COALESCE(D.Planned, 0) THEN M.Minutes - COALESCE(D.Planned, 0) ELSE 0 END AS PlannedMinutes
    FROM MillMinutes M LEFT JOIN MillDelays D ON D.Plant = M.Plant
)
SELECT metric.KpiID, metric.Actual
FROM Smp CROSS JOIN Finished CROSS JOIN Utilities
LEFT JOIN MillMetrics RM1 ON RM1.Plant = 'Rolling Mill 1'
LEFT JOIN MillMetrics RM2 ON RM2.Plant = 'Rolling Mill 2'
LEFT JOIN MillBillets B1 ON B1.Plant = 'Rolling Mill 1'
LEFT JOIN MillBillets B2 ON B2.Plant = 'Rolling Mill 2'
CROSS APPLY (VALUES
    (14, Smp.Tons), (15, Smp.Yield), (35, Smp.Heats), (37, Smp.Availability),
    (19, Smp.Scrap), (23, Smp.FeSi), (24, Smp.SiMn), (26, Smp.EAFElectrode), (27, Smp.LFElectrode),
    (28, Smp.Fluorspar), (29, Smp.Carbon), (30, Smp.Coal), (31, Smp.RiceHusk), (32, Smp.Lime), (33, Smp.DoloLime),
    (41, Smp.Power), (42, Utilities.SMPWater / NULLIF(Smp.Tons, 0)),
    (43, Smp.LPG), (44, Smp.Oxygen), (45, Smp.Nitrogen), (46, Smp.Argon),
    (55, Finished.RM1Rebar), (75, Finished.RM2Rebar), (76, Finished.RM2WireRod),
    (56, Finished.RM1Tons * 100.0 / NULLIF(B1.Tons, 0)), (77, Finished.RM2Tons * 100.0 / NULLIF(B2.Tons, 0)),
    (59, Finished.RM1Tons * 60.0 / NULLIF(RM1.RollingMinutes, 0)), (80, Finished.RM2Tons * 60.0 / NULLIF(RM2.RollingMinutes, 0)),
    (60, RM1.Unplanned * 100.0 / NULLIF(RM1.Minutes, 0)), (81, RM2.Unplanned * 100.0 / NULLIF(RM2.Minutes, 0)),
    (61, RM1.RollingMinutes * 100.0 / NULLIF(RM1.PlannedMinutes, 0)), (82, RM2.RollingMinutes * 100.0 / NULLIF(RM2.PlannedMinutes, 0)),
    (64, Utilities.RM1Fuel / NULLIF(Finished.RM1Tons, 0)),
    (65, Utilities.RM1Power / NULLIF(Finished.RM1Tons, 0)),
    (66, Utilities.RM1Water / NULLIF(Finished.RM1Tons, 0)),
    (85, Utilities.RM2Fuel / NULLIF(Finished.RM2Tons, 0)),
    (86, Utilities.RM2Power / NULLIF(Finished.RM2Tons, 0)),
    (87, Utilities.RM2Water / NULLIF(Finished.RM2Tons, 0))
) metric(KpiID, Actual);";

            return db.GetTableFromQuery(query, MonthParameter(month),
                new SqlParameter("@End", SqlDbType.Date) { Value = month.AddMonths(1) })
                .Rows.Cast<DataRow>().ToDictionary(row => (int)row["KpiID"], row =>
                    row.IsNull("Actual") ? (decimal?)null : Convert.ToDecimal(row["Actual"]));
        }

        public Dictionary<int, decimal?> GetMonthlyInputs(DateTime month)
        {
            return db.GetTableFromQuery(
                "SELECT KpiID, Actual FROM dbo.OperationsKpiMonthlyInput WHERE ReportMonth = @Month;",
                MonthParameter(month))
                .Rows.Cast<DataRow>().ToDictionary(row => (int)row["KpiID"], row => row.Field<decimal?>("Actual"));
        }

        public void SaveMonthlyInput(DateTime month, int id, decimal? actual, string userName)
        {
            const string query = @"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
UPDATE dbo.OperationsKpiMonthlyInput WITH (UPDLOCK, SERIALIZABLE)
SET Actual = @Actual, UpdatedBy = @User, UpdatedUtc = SYSUTCDATETIME()
WHERE ReportMonth = @Month AND KpiID = @ID;
IF @@ROWCOUNT = 0
    INSERT dbo.OperationsKpiMonthlyInput (ReportMonth, KpiID, Actual, UpdatedBy, UpdatedUtc)
    VALUES (@Month, @ID, @Actual, @User, SYSUTCDATETIME());
COMMIT TRANSACTION;";

            db.GetTableFromQuery(query, MonthParameter(month),
                new SqlParameter("@ID", SqlDbType.Int) { Value = id },
                new SqlParameter("@Actual", SqlDbType.Decimal)
                {
                    Precision = 19,
                    Scale = 6,
                    Value = (object)actual ?? DBNull.Value
                },
                new SqlParameter("@User", SqlDbType.NVarChar, 256) { Value = userName });
        }

        private static SqlParameter MonthParameter(DateTime month)
        {
            return new SqlParameter("@Month", SqlDbType.Date) { Value = month };
        }
    }
}
