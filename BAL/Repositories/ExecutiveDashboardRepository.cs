using DAL.Models;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Data.SqlClient;

namespace BAL.Repositories
{
    public class ExecutiveDashboardRepository
    {
        private static readonly string connectionString = "data source=10.1.10.115\\PROD01;initial catalog=Production_Solb;persist security info=True;user id=WebReportViewer;password=WebReportViewer;";

        //public ExecutiveDashboardRepository(string connectionString)
        //{
        //    if (string.IsNullOrWhiteSpace(connectionString))
        //    {
        //        throw new ArgumentException("Database connection string is required.", "connectionString");
        //    }

        //    this.connectionString = connectionString;
        //}

        public ExecutiveOperationsDashboardVM GetExecutiveDashboard(
            DateTime fromDate,
            DateTime toDate)
        {
            fromDate = fromDate.Date;
            toDate = toDate.Date;

            if (fromDate > toDate)
            {
                DateTime swap = fromDate;
                fromDate = toDate;
                toDate = swap;
            }

            ExecutiveOperationsDashboardVM model =
                new ExecutiveOperationsDashboardVM
                {
                    FromDate = fromDate,
                    ToDate = toDate,
                    GeneratedOn = DateTime.Now
                };

            using (SqlConnection connection = new SqlConnection(connectionString))
            using (SqlCommand command = new SqlCommand(
                "dbo.sp_GetExecutiveOperationsDashboard",
                connection))
            {
                command.CommandType = CommandType.StoredProcedure;
                command.CommandTimeout = 180;

                command.Parameters.Add("@FromDate", SqlDbType.Date).Value = fromDate;
                command.Parameters.Add("@ToDate", SqlDbType.Date).Value = toDate;

                connection.Open();

                using (SqlDataReader reader = command.ExecuteReader())
                {
                    // Result set 1: executive summary
                    if (reader.Read())
                    {
                        model.Summary = new ExecutiveSummaryVM
                        {
                            TotalProduction = GetDecimal(reader, "TotalProduction"),
                            SMPYield = GetDecimal(reader, "SMPYield"),
                            SMPAvailability = GetDecimal(reader, "SMPAvailability"),
                            DispatchMTD = GetDecimal(reader, "DispatchMTD"),
                            DispatchMTDTarget = GetDecimal(reader, "DispatchMTDTarget"),
                            PowerConsumption = GetDecimal(reader, "PowerConsumption"),
                            PowerTarget = GetDecimal(reader, "PowerTarget"),
                            TotalDowntimeMinutes = GetDecimal(reader, "TotalDowntimeMinutes"),
                            MaintenanceClosure = GetDecimal(reader, "MaintenanceClosure"),
                            HealthScore = GetDecimal(reader, "HealthScore"),
                            SMPPlanVariancePercentage = GetDecimal(reader, "SMPPlanVariancePercentage"),
                            DataQualityScore = GetDecimal(reader, "DataQualityScore"),
                            DataWarningCount = GetInt(reader, "DataWarningCount"),
                            DataQualityStatus = GetString(reader, "DataQualityStatus")
                        };
                    }

                    // Result set 2: selected / MTD / YTD production
                    if (reader.NextResult())
                    {
                        while (reader.Read())
                        {
                            ProductionPeriodVM period = new ProductionPeriodVM
                            {
                                PeriodName = GetString(reader, "PeriodName"),
                                SMP = GetDecimal(reader, "SMP"),
                                RM1 = GetDecimal(reader, "RM1"),
                                RM2 = GetDecimal(reader, "RM2"),
                                SMPPlan = GetDecimal(reader, "SMPPlan")
                            };

                            if (period.PeriodName.Equals(
                                "Selected",
                                StringComparison.OrdinalIgnoreCase))
                            {
                                model.SelectedProduction = period;
                            }
                            else if (period.PeriodName.Equals(
                                "MTD",
                                StringComparison.OrdinalIgnoreCase))
                            {
                                model.MTDProduction = period;
                            }
                            else if (period.PeriodName.Equals(
                                "YTD",
                                StringComparison.OrdinalIgnoreCase))
                            {
                                model.YTDProduction = period;
                            }
                        }
                    }

                    // Result set 3: last 12 months production
                    if (reader.NextResult())
                    {
                        while (reader.Read())
                        {
                            model.ProductionTrend.Add(new ProductionTrendVM
                            {
                                MonthStart = GetDateTime(reader, "MonthStart") ?? DateTime.MinValue,
                                MonthLabel = GetString(reader, "MonthLabel"),
                                SMP = GetNullableDecimal(reader, "SMP"),
                                RM1 = GetNullableDecimal(reader, "RM1"),
                                RM2 = GetNullableDecimal(reader, "RM2"),
                                Total = GetNullableDecimal(reader, "Total")
                            });
                        }
                    }

                    // Result set 4: supply chain snapshot
                    if (reader.NextResult() && reader.Read())
                    {
                        model.SupplyChain = new SupplyChainSnapshotVM
                        {
                            ReportDate = GetDateTime(reader, "ReportDate"),
                            RawMaterialStock = GetDecimal(reader, "RawMaterialStock"),
                            FinishedGoodsStock = GetDecimal(reader, "FinishedGoodsStock"),
                            DailyDispatch = GetDecimal(reader, "DailyDispatch"),
                            DailyDispatchTarget = GetDecimal(reader, "DailyDispatchTarget"),
                            DailyTruck = GetDecimal(reader, "DailyTruck"),
                            DailyTruckTarget = GetDecimal(reader, "DailyTruckTarget"),
                            MTDDispatch = GetDecimal(reader, "MTDDispatch"),
                            MTDDispatchTarget = GetDecimal(reader, "MTDDispatchTarget"),
                            MTDTruck = GetDecimal(reader, "MTDTruck"),
                            MTDTruckTarget = GetDecimal(reader, "MTDTruckTarget")
                        };
                    }

                    // Result set 5: utilities
                    if (reader.NextResult())
                    {
                        while (reader.Read())
                        {
                            model.Utilities.Add(new UtilityComplianceVM
                            {
                                UtilityName = GetString(reader, "UtilityName"),
                                Unit = GetString(reader, "Unit"),
                                Actual = GetDecimal(reader, "Actual"),
                                Target = GetDecimal(reader, "Target"),
                                VariancePercentage = GetDecimal(reader, "VariancePercentage"),
                                Status = GetString(reader, "Status")
                            });
                        }
                    }

                    // Result set 6: department performance
                    if (reader.NextResult())
                    {
                        while (reader.Read())
                        {
                            model.Departments.Add(new DepartmentPerformanceVM
                            {
                                DepartmentCode = GetString(reader, "DepartmentCode"),
                                DepartmentName = GetString(reader, "DepartmentName"),
                                Score = GetDecimal(reader, "Score"),
                                MetricLabel = GetString(reader, "MetricLabel"),
                                IsBenchmarkBased = GetBool(reader, "IsBenchmarkBased"),
                                PrimaryText = GetString(reader, "PrimaryText"),
                                SecondaryText = GetString(reader, "SecondaryText")
                            });
                        }
                    }

                    // Result set 7: risks
                    if (reader.NextResult())
                    {
                        while (reader.Read())
                        {
                            model.TopRisks.Add(new OperationalRiskVM
                            {
                                Rank = GetInt(reader, "Rank"),
                                RiskTitle = GetString(reader, "RiskTitle"),
                                RiskDetail = GetString(reader, "RiskDetail"),
                                RiskValue = GetString(reader, "RiskValue"),
                                RiskScore = GetDecimal(reader, "RiskScore"),
                                Severity = GetString(reader, "Severity")
                            });
                        }
                    }

                    // Result set 8: open management actions
                    if (reader.NextResult())
                    {
                        while (reader.Read())
                        {
                            model.ManagementActions.Add(new ManagementActionVM
                            {
                                Priority = GetString(reader, "Priority"),
                                Action = GetString(reader, "Action"),
                                Owner = GetString(reader, "Owner"),
                                DueDate = GetDateTime(reader, "DueDate"),
                                Plant = GetString(reader, "Plant")
                            });
                        }
                    }

                    // Result set 9: executive KPI trend
                    if (reader.NextResult())
                    {
                        while (reader.Read())
                        {
                            model.ExecutiveTrend.Add(new ExecutiveTrendVM
                            {
                                MonthStart = GetDateTime(reader, "MonthStart") ?? DateTime.MinValue,
                                MonthLabel = GetString(reader, "MonthLabel"),
                                ProductionScore = GetNullableDecimal(reader, "ProductionScore"),
                                AvailabilityScore = GetNullableDecimal(reader, "AvailabilityScore"),
                                MaintenanceScore = GetNullableDecimal(reader, "MaintenanceScore"),
                                SupplyChainScore = GetNullableDecimal(reader, "SupplyChainScore")
                            });
                        }
                    }

                    // Result set 10: data-validation issues
                    if (reader.NextResult())
                    {
                        while (reader.Read())
                        {
                            model.DataValidationIssues.Add(new DataValidationIssueVM
                            {
                                IssueID = GetInt(reader, "IssueID"),
                                SourceName = GetString(reader, "SourceName"),
                                FieldName = GetString(reader, "FieldName"),
                                IssueMessage = GetString(reader, "IssueMessage"),
                                AffectedRows = GetInt(reader, "AffectedRows"),
                                Severity = GetString(reader, "Severity")
                            });
                        }
                    }
                }
            }

            return model;
        }

        // =============================================================
        // EXECUTIVE REPORT - PRODUCTION, DISPATCH AND STOCK
        // Production : dbo.BundlingSection.TheoriticalWeight
        //              Profiles are reported separately for each mill.
        //              Day   = selected report date
        //              Month = 1st of that month .. production day
        // Dispatch   : product entries from the selected report date and month.
        // Stock      : dbo.SupplyChainDaily.Rebar / WireRodCoil of the report date
        // =============================================================
        public ExecutiveFGReportVM GetExecutiveFGReport(DateTime reportDate, DateTime? dispatchDate = null)
        {
            reportDate = reportDate.Date;
            // Dispatch can be read for a different day than production and stock (default: the same day).
            DateTime dispatchDay = (dispatchDate ?? reportDate).Date;
            DateTime dispatchMonthStart = new DateTime(dispatchDay.Year, dispatchDay.Month, 1);
            DateTime supplyRangeStart = new DateTime(Math.Min(dispatchMonthStart.Ticks, reportDate.Ticks));
            DateTime supplyRangeEnd = new DateTime(Math.Max(dispatchDay.Ticks, reportDate.Ticks)).AddDays(1);
            DateTime productionDate = reportDate;
            DateTime monthStart = new DateTime(productionDate.Year, productionDate.Month, 1);

            var report = new ExecutiveFGReportVM
            {
                ReportDate = reportDate,
                ProductionDate = productionDate
            };

            report.Rows.Add(new ExecutiveFGReportRowVM { Plant = "SMP", Product = "Billet" });
            report.Rows.Add(new ExecutiveFGReportRowVM { Plant = "RM1", Product = "Rebar" });
            report.Rows.Add(new ExecutiveFGReportRowVM { Plant = "RM2", Product = "Rebar" });
            report.Rows.Add(new ExecutiveFGReportRowVM { Plant = "RM1", Product = "Plain Bar" });
            report.Rows.Add(new ExecutiveFGReportRowVM { Plant = "RM2", Product = "Plain Bar" });
            report.Rows.Add(new ExecutiveFGReportRowVM { Plant = "RM2", Product = "Rebar in Coil" });
            report.Rows.Add(new ExecutiveFGReportRowVM { Plant = "RM2", Product = "Wire Rod" });

            const string sql = @"
SELECT N'SMP' AS Plant, N'Billet' AS Product,
       SUM(CASE WHEN S.[Date] >= @ProductionDate THEN S.TotalCastedTon END) AS DayTon,
       SUM(S.TotalCastedTon) AS MonthTon, COUNT(*) AS SourceRows
FROM dbo.SMPDayWiseProduction S
WHERE S.StatusID = 1 AND S.[Date] >= @MonthStart AND S.[Date] < DATEADD(DAY, 1, @ProductionDate)

UNION ALL

SELECT T.Plant, T.Product,
       SUM(CASE WHEN B.[Date] >= @ProductionDate THEN B.TheoriticalWeight END),
       SUM(B.TheoriticalWeight), COUNT(*)
FROM dbo.BundlingSection B
CROSS APPLY (VALUES (
    UPPER(REPLACE(LTRIM(RTRIM(B.Plant)), N' ', N'')),
    UPPER(LTRIM(RTRIM(B.Profile)))
)) N(Plant, Profile)
CROSS APPLY (VALUES (
    CASE WHEN N.Plant IN (N'RM1', N'RM01', N'ROLLINGMILL1', N'ROLLINGMILL01', N'ROLLINGMILL') THEN N'RM1'
         WHEN N.Plant IN (N'RM2', N'RM02', N'ROLLINGMILL2', N'ROLLINGMILL02') THEN N'RM2' END,
    CASE WHEN N.Profile LIKE N'W%' THEN N'Wire Rod'
         WHEN N.Profile IN (N'RB', N'REBAR') THEN N'Rebar'
         WHEN N.Profile IN (N'PB', N'PLAIN BAR') THEN N'Plain Bar'
         WHEN N.Profile IN (N'RC', N'RIC', N'REBAR IN COIL', N'REBAR COIL') THEN N'Rebar in Coil' END
)) T(Plant, Product)
WHERE B.StatusID = 1 AND B.[Date] >= @MonthStart AND B.[Date] < DATEADD(DAY, 1, @ProductionDate)
GROUP BY T.Plant, T.Product;

WITH Daily AS (
    SELECT S.*, CAST(S.ReportDate AS date) AS EntryDate,
           ROW_NUMBER() OVER (PARTITION BY CAST(S.ReportDate AS date) ORDER BY S.ID DESC) AS RowNumber
    FROM dbo.SupplyChainDaily S
    WHERE ISNULL(S.StatusID, 1) = 1
      AND S.ReportDate >= @SupplyRangeStart
      AND S.ReportDate < @SupplyRangeEnd
)
SELECT Product, SUM(CASE WHEN EntryDate = @DispatchDate THEN Dispatch END) AS DayDispatch,
       SUM(CASE WHEN EntryDate >= @DispatchMonthStart AND EntryDate <= @DispatchDate THEN Dispatch END) AS MonthDispatch,
       MAX(CASE WHEN EntryDate = @ReportDate THEN Stock END) AS PresentStock
FROM Daily
CROSS APPLY (VALUES
    (N'Billet', BilletDispatch, Billet),
    (N'Rebar', RebarDispatch, Rebar),
    (N'Plain Bar', PlainBarDispatch, PlainBarStock),
    (N'Rebar in Coil', RebarInCoilDispatch, RebarInCoil),
    (N'Wire Rod', WireRodDispatch, WireRodCoil)
) ProductEntries(Product, Dispatch, Stock)
WHERE RowNumber = 1
GROUP BY Product;";

            using (SqlConnection connection = new SqlConnection(connectionString))
            using (SqlCommand command = new SqlCommand(sql, connection))
            {
                command.CommandType = CommandType.Text;
                command.CommandTimeout = 120;
                command.Parameters.Add("@ReportDate", SqlDbType.Date).Value = reportDate;
                command.Parameters.Add("@ProductionDate", SqlDbType.Date).Value = productionDate;
                command.Parameters.Add("@MonthStart", SqlDbType.Date).Value = monthStart;
                command.Parameters.Add("@DispatchDate", SqlDbType.Date).Value = dispatchDay;
                command.Parameters.Add("@DispatchMonthStart", SqlDbType.Date).Value = dispatchMonthStart;
                command.Parameters.Add("@SupplyRangeStart", SqlDbType.Date).Value = supplyRangeStart;
                command.Parameters.Add("@SupplyRangeEnd", SqlDbType.Date).Value = supplyRangeEnd;

                connection.Open();

                using (SqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var row = report.Rows.FirstOrDefault(x => x.Plant == GetString(reader, "Plant") &&
                            x.Product == GetString(reader, "Product"));
                        if (row == null)
                        {
                            report.UnclassifiedProductionRows += (int)reader["SourceRows"];
                            continue;
                        }
                        row.ProductionDay = GetNullableDecimal(reader, "DayTon");
                        row.ProductionMonth = GetNullableDecimal(reader, "MonthTon");
                    }

                    if (reader.NextResult())
                    {
                        while (reader.Read())
                        {
                            // Shared stock and dispatch belong to the product, so assign them once.
                            var row = report.Rows.First(x => x.Product == GetString(reader, "Product"));
                            row.DispatchDay = GetNullableDecimal(reader, "DayDispatch");
                            row.DispatchMonth = GetNullableDecimal(reader, "MonthDispatch");
                            row.PresentStock = GetNullableDecimal(reader, "PresentStock");
                        }
                    }

                    report.HasStockRecord = report.Rows.Any(row => row.PresentStock.HasValue);
                    report.HasDispatchRecord = report.Rows.Any(row => row.DispatchDay.HasValue);
                    report.TotalDispatchDay = report.HasDispatchRecord ? report.Rows.Sum(row => row.DispatchDay) : null;
                    report.TotalDispatchMonth = report.Rows.Any(row => row.DispatchMonth.HasValue)
                        ? report.Rows.Sum(row => row.DispatchMonth) : null;
                }
            }

            return report;
        }


        // =============================================================
        // TOTAL DOWNTIME (planned + unplanned) for the selected period
        //   SMP     : dbo.SMPDelayDaywise.TotalMinutes
        //   RM1/RM2 : dbo.PlantDelay.TotalDuration (SMP rows ignored)
        // Same sources as the SMP and CMD dashboards.
        // =============================================================
        public decimal GetTotalDowntimeMinutesFromTables(DateTime fromDate, DateTime toDate)
        {
            fromDate = fromDate.Date;
            toDate = toDate.Date;
            if (fromDate > toDate) { DateTime tmp = fromDate; fromDate = toDate; toDate = tmp; }

            const string sql = @"
SELECT
    ISNULL((SELECT SUM(CAST(ISNULL(S.TotalMinutes, 0) AS DECIMAL(18, 2)))
            FROM   dbo.SMPDelayDaywise S
            WHERE  ISNULL(S.StatusID, 1) = 1
                   AND S.ProductionDate >= @FromDate
                   AND S.ProductionDate <  DATEADD(DAY, 1, @ToDate)), 0)
  + ISNULL((SELECT SUM(CAST(ISNULL(PD.TotalDuration, 0) AS DECIMAL(18, 2)))
            FROM   dbo.PlantDelay PD
            WHERE  ISNULL(PD.StatusID, 1) = 1
                   AND PD.[Date] >= @FromDate
                   AND PD.[Date] <  DATEADD(DAY, 1, @ToDate)
                   AND UPPER(REPLACE(ISNULL(PD.Plant, N''), N' ', N'')) NOT LIKE N'%SMP%'
                   AND UPPER(REPLACE(ISNULL(PD.Plant, N''), N' ', N'')) NOT LIKE N'%STEEL%'), 0) AS TotalMinutes;";

            using (SqlConnection connection = new SqlConnection(connectionString))
            using (SqlCommand command = new SqlCommand(sql, connection))
            {
                command.CommandType = CommandType.Text;
                command.CommandTimeout = 120;
                command.Parameters.Add("@FromDate", SqlDbType.Date).Value = fromDate;
                command.Parameters.Add("@ToDate", SqlDbType.Date).Value = toDate;
                connection.Open();

                object value = command.ExecuteScalar();
                return value == null || value == DBNull.Value ? 0m : Convert.ToDecimal(value);
            }
        }

        // =============================================================
        // ALIGNED METRICS - same rules as the plant dashboards
        //   SMP yield / availability / utilities : SMPDayWiseProduction,
        //       average of production days (TotalCastedTon > 0), StatusID = 1
        //       -> same as SMP Daily Dashboard
        //   SMP utility targets   : PlantConsumption (Plant = SMP)
        //   Rolling mill utilities: PlantConsumption RM1 + RM2 consumption
        //       / BundlingSection RM1 + RM2 production
        //       -> same as Rolling Mill Dashboard (no plant selected)
        // =============================================================
        public ExecutiveAlignedMetrics GetAlignedMetrics(DateTime fromDate, DateTime toDate)
        {
            fromDate = fromDate.Date;
            toDate = toDate.Date;
            if (fromDate > toDate) { DateTime tmp = fromDate; fromDate = toDate; toDate = tmp; }

            const string sql = @"
SELECT  S.TotalCastedTon, S.SMPMaterialYield, S.Availability, S.EAFLF, S.LPG, S.O2, S.N2, S.Argon
FROM    dbo.SMPDayWiseProduction S
WHERE   ISNULL(S.StatusID, 1) = 1
        AND S.[Date] >= @FromDate
        AND S.[Date] <  DATEADD(DAY, 1, @ToDate);

SELECT  P.Plant, P.PowerConsumption, P.FuelConsumption, P.WaterConsumption,
        P.PowerConsumptionKWHtarget, P.FuelConsumptionTarget, P.WaterConsumptionTarget,
        P.LPGNm3tonTarget, P.OxygenNm3tonTarget, P.NitrogenNm3tonTarget, P.ArgonNm3tonTarget
FROM    dbo.PlantConsumption P
WHERE   ISNULL(P.StatusID, 1) <> 3
        AND P.[Date] >= @FromDate
        AND P.[Date] <  DATEADD(DAY, 1, @ToDate);

SELECT  B.Plant, SUM(ISNULL(B.TheoriticalWeight, 0)) AS ProductionTon
FROM    dbo.BundlingSection B
WHERE   ISNULL(B.StatusID, 1) <> 3
        AND B.[Date] >= @FromDate
        AND B.[Date] <  DATEADD(DAY, 1, @ToDate)
GROUP BY B.Plant;

SELECT  COUNT(1) AS TotalCount,
        SUM(CASE WHEN UPPER(LTRIM(RTRIM(ISNULL(CM.CounterMeasureStatus, N'')))) = N'CLOSED' THEN 1 ELSE 0 END) AS ClosedCount
FROM    dbo.DelayCounterMeasure CM
        LEFT JOIN dbo.PlantDelay PD ON PD.ID = CM.PlantDelayID
        LEFT JOIN dbo.SMPDelayDaywise SD ON SD.ID = CM.SMPDelayID
WHERE   ISNULL(CM.StatusID, 1) <> 3
        AND (PD.ID IS NOT NULL OR SD.ID IS NOT NULL)
        AND (PD.ID IS NULL OR ISNULL(PD.StatusID, 1) <> 3)
        AND CAST(COALESCE(CM.UpdatedDate, CM.CreatedDate, PD.[Date], SD.ProductionDate) AS DATE) BETWEEN @FromDate AND @ToDate;";

            var smpDays = new List<Dictionary<string, decimal?>>();
            var smpTargets = new Dictionary<string, List<decimal>>(StringComparer.OrdinalIgnoreCase);
            decimal rmPower = 0m, rmFuel = 0m, rmWater = 0m, rmProduction = 0m;
            decimal cmTotal = 0m, cmClosed = 0m;
            var rmTargets = new Dictionary<string, List<decimal>>(StringComparer.OrdinalIgnoreCase);

            Func<object, decimal?> num = v =>
            {
                if (v == null || v == DBNull.Value) return null;
                decimal d;
                return decimal.TryParse(Convert.ToString(v).Replace(",", "").Trim(),
                    System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out d) ? d : (decimal?)null;
            };

            Action<Dictionary<string, List<decimal>>, string, decimal?> addTarget = (bag, key, v) =>
            {
                if (!v.HasValue || v.Value <= 0m) return;
                List<decimal> list;
                if (!bag.TryGetValue(key, out list)) { list = new List<decimal>(); bag[key] = list; }
                list.Add(v.Value);
            };

            Func<string, string> compact = s =>
                new string((s ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

            Func<string, bool> isRollingMill = raw =>
            {
                string c = compact(raw);
                return c.Contains("RM1") || c.Contains("RM2") || c.Contains("RM01") || c.Contains("RM02") ||
                       c.Contains("ROLLINGMILL") || c == "RM" || c == "1" || c == "2" || c == "01" || c == "02";
            };

            using (SqlConnection connection = new SqlConnection(connectionString))
            using (SqlCommand command = new SqlCommand(sql, connection))
            {
                command.CommandType = CommandType.Text;
                command.CommandTimeout = 120;
                command.Parameters.Add("@FromDate", SqlDbType.Date).Value = fromDate;
                command.Parameters.Add("@ToDate", SqlDbType.Date).Value = toDate;
                connection.Open();

                using (SqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        decimal? casted = num(reader["TotalCastedTon"]);
                        if (!casted.HasValue || casted.Value <= 0m)
                            continue; // production days only, like the SMP dashboard

                        smpDays.Add(new Dictionary<string, decimal?>
                        {
                            { "Yield", num(reader["SMPMaterialYield"]) },
                            { "Availability", num(reader["Availability"]) },
                            { "Power", num(reader["EAFLF"]) },
                            { "LPG", num(reader["LPG"]) },
                            { "Oxygen", num(reader["O2"]) },
                            { "Nitrogen", num(reader["N2"]) },
                            { "Argon", num(reader["Argon"]) }
                        });
                    }

                    reader.NextResult();
                    while (reader.Read())
                    {
                        string plant = compact(Convert.ToString(reader["Plant"]));

                        if (plant.Contains("SMP") || plant.Contains("STEEL"))
                        {
                            addTarget(smpTargets, "Power", num(reader["PowerConsumptionKWHtarget"]));
                            addTarget(smpTargets, "LPG", num(reader["LPGNm3tonTarget"]));
                            addTarget(smpTargets, "Oxygen", num(reader["OxygenNm3tonTarget"]));
                            addTarget(smpTargets, "Nitrogen", num(reader["NitrogenNm3tonTarget"]));
                            addTarget(smpTargets, "Argon", num(reader["ArgonNm3tonTarget"]));
                        }
                        else if (isRollingMill(plant))
                        {
                            rmPower += num(reader["PowerConsumption"]) ?? 0m;
                            rmFuel += num(reader["FuelConsumption"]) ?? 0m;
                            rmWater += num(reader["WaterConsumption"]) ?? 0m;
                            addTarget(rmTargets, "Power", num(reader["PowerConsumptionKWHtarget"]));
                            addTarget(rmTargets, "Fuel", num(reader["FuelConsumptionTarget"]));
                            addTarget(rmTargets, "Water", num(reader["WaterConsumptionTarget"]));
                        }
                    }

                    reader.NextResult();
                    while (reader.Read())
                    {
                        if (isRollingMill(Convert.ToString(reader["Plant"])))
                            rmProduction += num(reader["ProductionTon"]) ?? 0m;
                    }

                    // Counter measures: Rolling Mill (PlantDelay) + SMP (SMPDelayDaywise)
                    reader.NextResult();
                    if (reader.Read())
                    {
                        cmTotal = num(reader["TotalCount"]) ?? 0m;
                        cmClosed = num(reader["ClosedCount"]) ?? 0m;
                    }
                }
            }

            Func<string, decimal> smpAvg = key =>
            {
                var values = smpDays.Where(d => d[key].HasValue).Select(d => d[key].Value).ToList();
                return values.Count > 0 ? Math.Round(values.Average(), 2) : 0m;
            };

            Func<Dictionary<string, List<decimal>>, string, decimal> targetAvg = (bag, key) =>
            {
                List<decimal> list;
                return bag.TryGetValue(key, out list) && list.Count > 0 ? Math.Round(list.Average(), 2) : 0m;
            };

            var result = new ExecutiveAlignedMetrics
            {
                SMPProductionDays = smpDays.Count,
                SMPYield = smpAvg("Yield"),
                SMPAvailability = smpAvg("Availability"),
                RMProduction = rmProduction,
                CounterMeasureTotal = (int)cmTotal,
                CounterMeasureClosed = (int)cmClosed,
                MaintenanceClosure = cmTotal > 0m ? cmClosed * 100m / cmTotal : 0m
            };

            Func<string, string, decimal, decimal, UtilityComplianceVM> line = (name, unit, actual, target) =>
            {
                decimal variance = target > 0m ? Math.Round((actual - target) * 100m / target, 2) : 0m;
                return new UtilityComplianceVM
                {
                    UtilityName = name,
                    Unit = unit,
                    Actual = Math.Round(actual, 2),
                    Target = Math.Round(target, 2),
                    VariancePercentage = variance,
                    Status = target <= 0m ? "N/A" : actual <= target ? "Good" : variance <= 5m ? "Review" : "High"
                };
            };

            if (smpDays.Count > 0)
            {
                result.Utilities.Add(line("SMP Power (EAF-LF)", "kWh/t", smpAvg("Power"), targetAvg(smpTargets, "Power")));
                result.Utilities.Add(line("SMP LPG", "Nm3/t", smpAvg("LPG"), targetAvg(smpTargets, "LPG")));
                result.Utilities.Add(line("SMP Oxygen", "Nm3/t", smpAvg("Oxygen"), targetAvg(smpTargets, "Oxygen")));
                result.Utilities.Add(line("SMP Nitrogen", "Nm3/t", smpAvg("Nitrogen"), targetAvg(smpTargets, "Nitrogen")));
                result.Utilities.Add(line("SMP Argon", "Nm3/t", smpAvg("Argon"), targetAvg(smpTargets, "Argon")));
            }

            if (rmProduction > 0m)
            {
                result.Utilities.Add(line("RM Power (RM1 + RM2)", "kWh/t", rmPower / rmProduction, targetAvg(rmTargets, "Power")));
                result.Utilities.Add(line("RM Fuel (RM1 + RM2)", "L/t", rmFuel / rmProduction, targetAvg(rmTargets, "Fuel")));
                result.Utilities.Add(line("RM Water (RM1 + RM2)", "m3/t", rmWater / rmProduction, targetAvg(rmTargets, "Water")));
            }

            return result;
        }

        // =============================================================
        // HOME DASHBOARD - DAILY PLANT SUMMARY (SMP, RM1, RM2 separately)
        //   SMP production / plan / heats / KPIs : SMPDayWiseProduction (StatusID = 1)
        //   SMP downtime                         : SMPDelayDaywise
        //   RM1 / RM2 production                 : BundlingSection
        //   RM1 / RM2 downtime                   : PlantDelay (SMP rows ignored)
        //   RM1 / RM2 power                      : PlantConsumption / production
        //   Dispatch and stock                   : SupplyChainDaily (latest on/before date)
        // =============================================================
        public PlantDailySummaryVM GetPlantDailySummary(DateTime date)
        {
            date = date.Date;
            DateTime monthStart = new DateTime(date.Year, date.Month, 1);

            var model = new PlantDailySummaryVM { Date = date, MonthStart = monthStart };

            const string sql = @"
SELECT  CAST(S.[Date] AS DATE) AS D, S.TotalCastedTon, S.ProductionPlan, S.NoOfHeats,
        S.SMPMaterialYield, S.Availability, S.EAFLF, S.NetTapToTap
FROM    dbo.SMPDayWiseProduction S
WHERE   ISNULL(S.StatusID, 1) = 1
        AND S.[Date] >= @MonthStart AND S.[Date] < DATEADD(DAY, 1, @Date);

SELECT  CAST(S.ProductionDate AS DATE) AS D,
        SUM(CAST(ISNULL(S.TotalMinutes, 0) AS DECIMAL(18, 2))) AS Minutes
FROM    dbo.SMPDelayDaywise S
WHERE   ISNULL(S.StatusID, 1) = 1
        AND S.ProductionDate >= @MonthStart AND S.ProductionDate < DATEADD(DAY, 1, @Date)
GROUP BY CAST(S.ProductionDate AS DATE);

SELECT TOP 1
        COALESCE(NULLIF(LTRIM(RTRIM(S.DelayDescription1)), N''), S.DelayDescription, N'') AS Description,
        ISNULL(S.Agency, N'') AS Agency,
        CAST(ISNULL(S.TotalMinutes, 0) AS DECIMAL(18, 2)) AS Minutes
FROM    dbo.SMPDelayDaywise S
WHERE   ISNULL(S.StatusID, 1) = 1
        AND S.ProductionDate >= @Date AND S.ProductionDate < DATEADD(DAY, 1, @Date)
ORDER BY ISNULL(S.TotalMinutes, 0) DESC;

SELECT  ISNULL(B.Plant, N'') AS Plant, CAST(B.[Date] AS DATE) AS D,
        SUM(ISNULL(B.TheoriticalWeight, 0)) AS Ton
FROM    dbo.BundlingSection B
WHERE   ISNULL(B.StatusID, 1) <> 3
        AND B.[Date] >= @MonthStart AND B.[Date] < DATEADD(DAY, 1, @Date)
GROUP BY ISNULL(B.Plant, N''), CAST(B.[Date] AS DATE);

SELECT  ISNULL(PD.Plant, N'') AS Plant, CAST(PD.[Date] AS DATE) AS D,
        SUM(CAST(ISNULL(PD.TotalDuration, 0) AS DECIMAL(18, 2))) AS Minutes
FROM    dbo.PlantDelay PD
WHERE   ISNULL(PD.StatusID, 1) <> 3
        AND PD.[Date] >= @MonthStart AND PD.[Date] < DATEADD(DAY, 1, @Date)
GROUP BY ISNULL(PD.Plant, N''), CAST(PD.[Date] AS DATE);

SELECT TOP 100
        ISNULL(PD.Plant, N'') AS Plant,
        ISNULL(PD.AgencyName, N'') AS Agency,
        COALESCE(NULLIF(LTRIM(RTRIM(PD.DelayDescription1)), N''), PD.DelayDescription, N'') AS Description,
        CAST(ISNULL(PD.TotalDuration, 0) AS DECIMAL(18, 2)) AS Minutes
FROM    dbo.PlantDelay PD
WHERE   ISNULL(PD.StatusID, 1) <> 3
        AND PD.[Date] >= @Date AND PD.[Date] < DATEADD(DAY, 1, @Date)
ORDER BY ISNULL(PD.TotalDuration, 0) DESC;

SELECT  ISNULL(P.Plant, N'') AS Plant, P.PowerConsumption, P.PowerConsumptionKWHtarget
FROM    dbo.PlantConsumption P
WHERE   ISNULL(P.StatusID, 1) <> 3
        AND P.[Date] >= @Date AND P.[Date] < DATEADD(DAY, 1, @Date);

SELECT TOP 1 S.ReportDate, S.DailyDispatch, S.MTDDispatch, S.MTDDispatchTarget,
        S.Billet, S.Rebar, S.WireRodCoil, S.RebarInCoil, S.EpoxyRebar, S.ShortBar
FROM    dbo.SupplyChainDaily S
WHERE   ISNULL(S.StatusID, 1) <> 3
        AND S.ReportDate < DATEADD(DAY, 1, @Date)
ORDER BY S.ReportDate DESC, S.ID DESC;";

            Func<object, decimal?> num = v =>
            {
                if (v == null || v == DBNull.Value) return null;
                decimal d;
                return decimal.TryParse(Convert.ToString(v).Replace(",", "").Trim(),
                    System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out d) ? d : (decimal?)null;
            };

            Func<string, string> rmPlant = raw =>
            {
                string c = new string((raw ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
                if (c.Contains("RM2") || c.Contains("RM02") || c.Contains("ROLLINGMILL2") || c.Contains("ROLLINGMILL02") || c == "2" || c == "02")
                    return "RM2";
                if (c.Contains("RM1") || c.Contains("RM01") || c.Contains("ROLLINGMILL1") || c.Contains("ROLLINGMILL01") ||
                    c == "ROLLINGMILL" || c == "RM" || c == "1" || c == "01")
                    return "RM1";
                return null;
            };

            Func<string, PlantDailyRMVM> rm = key => key == "RM2" ? model.RM2 : model.RM1;

            var smpYield = new List<decimal>();
            var smpAvailability = new List<decimal>();
            var smpPower = new List<decimal>();
            var smpTapToTap = new List<decimal>();
            var rmPower = new Dictionary<string, decimal> { { "RM1", 0m }, { "RM2", 0m } };
            var rmPowerTarget = new Dictionary<string, List<decimal>>
            {
                { "RM1", new List<decimal>() },
                { "RM2", new List<decimal>() }
            };

            using (SqlConnection connection = new SqlConnection(connectionString))
            using (SqlCommand command = new SqlCommand(sql, connection))
            {
                command.CommandType = CommandType.Text;
                command.CommandTimeout = 120;
                command.Parameters.Add("@Date", SqlDbType.Date).Value = date;
                command.Parameters.Add("@MonthStart", SqlDbType.Date).Value = monthStart;
                connection.Open();

                using (SqlDataReader reader = command.ExecuteReader())
                {
                    // 1. SMP production rows (month to date)
                    while (reader.Read())
                    {
                        DateTime d = Convert.ToDateTime(reader["D"]).Date;
                        decimal ton = num(reader["TotalCastedTon"]) ?? 0m;
                        decimal plan = num(reader["ProductionPlan"]) ?? 0m;
                        decimal heats = num(reader["NoOfHeats"]) ?? 0m;

                        model.SMP.MTDProduction += ton;
                        model.SMP.MTDPlan += plan;
                        model.SMP.MTDHeats += heats;

                        if (d == date)
                        {
                            model.SMP.HasProductionRecord = true;
                            model.SMP.DayProduction += ton;
                            model.SMP.DayPlan += plan;
                            model.SMP.DayHeats += heats;

                            if (ton > 0m)
                            {
                                decimal? v;
                                if ((v = num(reader["SMPMaterialYield"])).HasValue) smpYield.Add(v.Value);
                                if ((v = num(reader["Availability"])).HasValue) smpAvailability.Add(v.Value);
                                if ((v = num(reader["EAFLF"])).HasValue) smpPower.Add(v.Value);
                                if ((v = num(reader["NetTapToTap"])).HasValue) smpTapToTap.Add(v.Value);
                            }
                        }
                    }

                    // 2. SMP downtime per day
                    reader.NextResult();
                    while (reader.Read())
                    {
                        decimal minutes = num(reader["Minutes"]) ?? 0m;
                        model.SMP.MTDDowntimeMinutes += minutes;
                        if (Convert.ToDateTime(reader["D"]).Date == date)
                            model.SMP.DayDowntimeMinutes += minutes;
                    }

                    // 3. SMP biggest delay of the day
                    reader.NextResult();
                    if (reader.Read())
                    {
                        model.SMP.TopDelay = GetString(reader, "Description");
                        model.SMP.TopDelayAgency = GetString(reader, "Agency");
                        model.SMP.TopDelayMinutes = num(reader["Minutes"]) ?? 0m;
                    }

                    // 4. RM production per plant and day
                    reader.NextResult();
                    while (reader.Read())
                    {
                        string key = rmPlant(GetString(reader, "Plant"));
                        if (key == null) continue;

                        decimal ton = num(reader["Ton"]) ?? 0m;
                        rm(key).MTDProduction += ton;
                        if (Convert.ToDateTime(reader["D"]).Date == date)
                            rm(key).DayProduction += ton;
                    }

                    // 5. RM downtime per plant and day
                    reader.NextResult();
                    while (reader.Read())
                    {
                        string key = rmPlant(GetString(reader, "Plant"));
                        if (key == null) continue; // SMP rows in PlantDelay are ignored

                        decimal minutes = num(reader["Minutes"]) ?? 0m;
                        rm(key).MTDDowntimeMinutes += minutes;
                        if (Convert.ToDateTime(reader["D"]).Date == date)
                            rm(key).DayDowntimeMinutes += minutes;
                    }

                    // 6. RM biggest delay of the day (rows are sorted by duration)
                    reader.NextResult();
                    while (reader.Read())
                    {
                        string key = rmPlant(GetString(reader, "Plant"));
                        if (key == null || !string.IsNullOrEmpty(rm(key).TopDelay)) continue;

                        rm(key).TopDelay = GetString(reader, "Description");
                        rm(key).TopDelayAgency = GetString(reader, "Agency");
                        rm(key).TopDelayMinutes = num(reader["Minutes"]) ?? 0m;
                    }

                    // 7. RM power of the day
                    reader.NextResult();
                    while (reader.Read())
                    {
                        string key = rmPlant(GetString(reader, "Plant"));
                        if (key == null) continue;

                        rmPower[key] += num(reader["PowerConsumption"]) ?? 0m;
                        decimal? target = num(reader["PowerConsumptionKWHtarget"]);
                        if (target.HasValue && target.Value > 0m) rmPowerTarget[key].Add(target.Value);
                    }

                    // 8. Supply chain snapshot
                    reader.NextResult();
                    if (reader.Read())
                    {
                        model.SupplyReportDate = GetDateTime(reader, "ReportDate");
                        model.DailyDispatch = num(reader["DailyDispatch"]) ?? 0m;
                        model.MTDDispatch = num(reader["MTDDispatch"]) ?? 0m;
                        model.MTDDispatchTarget = num(reader["MTDDispatchTarget"]) ?? 0m;
                        model.FinishedGoodsStock =
                            (num(reader["Billet"]) ?? 0m) + (num(reader["Rebar"]) ?? 0m) +
                            (num(reader["WireRodCoil"]) ?? 0m) + (num(reader["RebarInCoil"]) ?? 0m) +
                            (num(reader["EpoxyRebar"]) ?? 0m) + (num(reader["ShortBar"]) ?? 0m);
                    }
                }
            }

            Func<List<decimal>, decimal> avg = list => list.Count > 0 ? Math.Round(list.Average(), 2) : 0m;

            model.SMP.Yield = avg(smpYield);
            model.SMP.Availability = avg(smpAvailability);
            model.SMP.PowerEAFLF = avg(smpPower);
            model.SMP.TapToTap = avg(smpTapToTap);

            foreach (string key in new[] { "RM1", "RM2" })
            {
                var plant = rm(key);
                plant.Plant = key;
                plant.PowerKwhPerTon = plant.DayProduction > 0m ? Math.Round(rmPower[key] / plant.DayProduction, 2) : 0m;
                plant.PowerTarget = avg(rmPowerTarget[key]);
            }

            return model;
        }

        private static int GetOrdinal(SqlDataReader reader, string columnName)
        {
            for (int index = 0; index < reader.FieldCount; index++)
            {
                if (reader.GetName(index).Equals(
                    columnName,
                    StringComparison.OrdinalIgnoreCase))
                {
                    return index;
                }
            }

            return -1;
        }

        private static string GetString(SqlDataReader reader, string columnName)
        {
            int ordinal = GetOrdinal(reader, columnName);

            if (ordinal < 0 || reader.IsDBNull(ordinal))
            {
                return string.Empty;
            }

            return Convert.ToString(reader.GetValue(ordinal)).Trim();
        }

        private static decimal GetDecimal(SqlDataReader reader, string columnName)
        {
            int ordinal = GetOrdinal(reader, columnName);

            if (ordinal < 0 || reader.IsDBNull(ordinal))
            {
                return 0m;
            }

            decimal value;

            return decimal.TryParse(
                Convert.ToString(reader.GetValue(ordinal)),
                out value)
                ? value
                : 0m;
        }

        private static decimal? GetNullableDecimal(
            SqlDataReader reader,
            string columnName)
        {
            int ordinal = GetOrdinal(reader, columnName);

            if (ordinal < 0 || reader.IsDBNull(ordinal))
            {
                return null;
            }

            decimal value;

            return decimal.TryParse(
                Convert.ToString(reader.GetValue(ordinal)),
                out value)
                ? value
                : (decimal?)null;
        }

        private static bool GetBool(SqlDataReader reader, string columnName)
        {
            int ordinal = GetOrdinal(reader, columnName);

            if (ordinal < 0 || reader.IsDBNull(ordinal))
            {
                return false;
            }

            object rawValue = reader.GetValue(ordinal);

            if (rawValue is bool)
            {
                return (bool)rawValue;
            }

            int intValue;

            return int.TryParse(Convert.ToString(rawValue), out intValue)
                && intValue != 0;
        }

        private static int GetInt(SqlDataReader reader, string columnName)
        {
            int ordinal = GetOrdinal(reader, columnName);

            if (ordinal < 0 || reader.IsDBNull(ordinal))
            {
                return 0;
            }

            int value;

            return int.TryParse(
                Convert.ToString(reader.GetValue(ordinal)),
                out value)
                ? value
                : 0;
        }

        private static DateTime? GetDateTime(
            SqlDataReader reader,
            string columnName)
        {
            int ordinal = GetOrdinal(reader, columnName);

            if (ordinal < 0 || reader.IsDBNull(ordinal))
            {
                return null;
            }

            DateTime value;

            return DateTime.TryParse(
                Convert.ToString(reader.GetValue(ordinal)),
                out value)
                ? value
                : (DateTime?)null;
        }
    }

    public class ExecutiveAlignedMetrics
    {
        public ExecutiveAlignedMetrics()
        {
            Utilities = new List<UtilityComplianceVM>();
        }

        public int SMPProductionDays { get; set; }
        public decimal SMPYield { get; set; }
        public decimal SMPAvailability { get; set; }
        public decimal RMProduction { get; set; }
        public int CounterMeasureTotal { get; set; }
        public int CounterMeasureClosed { get; set; }
        public decimal MaintenanceClosure { get; set; }
        public List<UtilityComplianceVM> Utilities { get; set; }
    }

    // ----- Home dashboard: daily summary per plant -----
    public class PlantDailySummaryVM
    {
        public PlantDailySummaryVM()
        {
            SMP = new PlantDailySMPVM();
            RM1 = new PlantDailyRMVM { Plant = "RM1" };
            RM2 = new PlantDailyRMVM { Plant = "RM2" };
        }

        public DateTime Date { get; set; }
        public DateTime MonthStart { get; set; }

        public PlantDailySMPVM SMP { get; set; }
        public PlantDailyRMVM RM1 { get; set; }
        public PlantDailyRMVM RM2 { get; set; }

        public DateTime? SupplyReportDate { get; set; }
        public decimal DailyDispatch { get; set; }
        public decimal MTDDispatch { get; set; }
        public decimal MTDDispatchTarget { get; set; }
        public decimal FinishedGoodsStock { get; set; }
    }

    public class PlantDailySMPVM
    {
        public bool HasProductionRecord { get; set; }
        public decimal DayProduction { get; set; }
        public decimal DayPlan { get; set; }
        public decimal DayHeats { get; set; }
        public decimal MTDProduction { get; set; }
        public decimal MTDPlan { get; set; }
        public decimal MTDHeats { get; set; }
        public decimal Yield { get; set; }
        public decimal Availability { get; set; }
        public decimal PowerEAFLF { get; set; }
        public decimal TapToTap { get; set; }
        public decimal DayDowntimeMinutes { get; set; }
        public decimal MTDDowntimeMinutes { get; set; }
        public string TopDelay { get; set; }
        public string TopDelayAgency { get; set; }
        public decimal TopDelayMinutes { get; set; }
    }

    public class PlantDailyRMVM
    {
        public string Plant { get; set; }
        public decimal DayProduction { get; set; }
        public decimal MTDProduction { get; set; }
        public decimal DayDowntimeMinutes { get; set; }
        public decimal MTDDowntimeMinutes { get; set; }
        public decimal PowerKwhPerTon { get; set; }
        public decimal PowerTarget { get; set; }
        public string TopDelay { get; set; }
        public string TopDelayAgency { get; set; }
        public decimal TopDelayMinutes { get; set; }
    }
}
