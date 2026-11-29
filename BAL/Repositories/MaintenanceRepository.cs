using DAL.Models;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BAL.Repositories
{
    public class MaintenanceRepository
    {
        private static readonly string connectionString = "data source=10.1.10.115\\PROD01;initial catalog=Production_Solb;persist security info=True;user id=WebReportViewer;password=WebReportViewer;";

        public CMDPerformanceDashboardVM GetDashboard(
            DateTime fromDate,
            DateTime toDate)
        {
            fromDate = fromDate.Date;
            toDate = toDate.Date;

            if (fromDate > toDate)
            {
                DateTime temp = fromDate;
                fromDate = toDate;
                toDate = temp;
            }

            CMDPerformanceDashboardVM model =
                new CMDPerformanceDashboardVM
                {
                    FromDate = fromDate,
                    ToDate = toDate,

                    DailyProduction =
                        new ProductionSummaryVM(),

                    MTDProduction =
                        new ProductionSummaryVM(),

                    YTDProduction =
                        new ProductionSummaryVM(),

                    Downtime =
                        new List<DowntimeSummaryVM>(),

                    EquipmentFailures =
                        new List<TopFailureVM>(),

                    RCAFailures =
                        new List<TopFailureVM>(),

                    ClosureRates =
                        new List<ClosureRateVM>(),

                    TopDelays =
                        new List<CMDTopDelayVM>()
                };

            using (
                SqlConnection connection =
                    new SqlConnection(
                        connectionString
                    )
            )
            using (
                SqlCommand command =
                    new SqlCommand(
                        "dbo.sp_GetCMDPerformanceDashboard",
                        connection
                    )
            )
            {
                command.CommandType =
                    CommandType.StoredProcedure;

                command.CommandTimeout =
                    120;

                command.Parameters.Add(
                    "@FromDate",
                    SqlDbType.Date
                ).Value = fromDate;

                command.Parameters.Add(
                    "@ToDate",
                    SqlDbType.Date
                ).Value = toDate;

                connection.Open();

                using (
                    SqlDataReader reader =
                        command.ExecuteReader()
                )
                {
                    // 1 - Selected Date / Selected Period Production
                    if (reader.Read())
                    {
                        model.DailyProduction =
                            ReadProductionSummary(
                                reader
                            );
                    }

                    // 2 - MTD Production
                    if (reader.NextResult())
                    {
                        if (reader.Read())
                        {
                            model.MTDProduction =
                                ReadProductionSummary(
                                    reader
                                );
                        }
                    }

                    // 3 - YTD Production
                    if (reader.NextResult())
                    {
                        if (reader.Read())
                        {
                            model.YTDProduction =
                                ReadProductionSummary(
                                    reader
                                );
                        }
                    }

                    // 4 - Downtime %
                    if (reader.NextResult())
                    {
                        while (reader.Read())
                        {
                            model.Downtime.Add(
                                new DowntimeSummaryVM
                                {
                                    Plant =
                                        NormalizeCMDPlant(
                                            GetString(
                                                reader,
                                                "Plant"
                                            )
                                        ),

                                    DTDMechanical =
                                        GetDecimal(
                                            reader,
                                            "DTDMechanical"
                                        ),

                                    DTDElectrical =
                                        GetDecimal(
                                            reader,
                                            "DTDElectrical"
                                        ),

                                    DTDCranes =
                                        GetDecimal(
                                            reader,
                                            "DTDCranes"
                                        ),

                                    DTDUtilities =
                                        GetDecimal(
                                            reader,
                                            "DTDUtilities"
                                        ),

                                    MTDMechanical =
                                        GetDecimal(
                                            reader,
                                            "MTDMechanical"
                                        ),

                                    MTDElectrical =
                                        GetDecimal(
                                            reader,
                                            "MTDElectrical"
                                        ),

                                    MTDCranes =
                                        GetDecimal(
                                            reader,
                                            "MTDCranes"
                                        ),

                                    MTDUtilities =
                                        GetDecimal(
                                            reader,
                                            "MTDUtilities"
                                        )
                                }
                            );
                        }
                    }

                    // 5 - Equipment Failures
                    if (reader.NextResult())
                    {
                        while (reader.Read())
                        {
                            model.EquipmentFailures.Add(
                                new TopFailureVM
                                {
                                    Plant =
                                        NormalizeCMDPlant(
                                            GetString(
                                                reader,
                                                "Plant"
                                            )
                                        ),

                                    Name =
                                        GetString(
                                            reader,
                                            "Name"
                                        ),

                                    DelayHours =
                                        GetDecimal(
                                            reader,
                                            "DelayHours"
                                        ),

                                    FailureType =
                                        GetString(
                                            reader,
                                            "FailureType"
                                        )
                                }
                            );
                        }
                    }

                    // 6 - RCA Failures
                    if (reader.NextResult())
                    {
                        while (reader.Read())
                        {
                            model.RCAFailures.Add(
                                new TopFailureVM
                                {
                                    Plant =
                                        NormalizeCMDPlant(
                                            GetString(
                                                reader,
                                                "Plant"
                                            )
                                        ),

                                    Name =
                                        GetString(
                                            reader,
                                            "Name"
                                        ),

                                    DelayHours =
                                        GetDecimal(
                                            reader,
                                            "DelayHours"
                                        ),

                                    FailureType =
                                        GetString(
                                            reader,
                                            "FailureType"
                                        )
                                }
                            );
                        }
                    }

                    // 7 - Closure Rates
                    if (reader.NextResult())
                    {
                        while (reader.Read())
                        {
                            model.ClosureRates.Add(
                                new ClosureRateVM
                                {
                                    Plant =
                                        NormalizeCMDPlant(
                                            GetString(
                                                reader,
                                                "Plant"
                                            )
                                        ),

                                    Department =
                                        GetString(
                                            reader,
                                            "Department"
                                        ),

                                    MonthName =
                                        GetString(
                                            reader,
                                            "MonthName"
                                        ),

                                    MonthNumber =
                                        GetInt(
                                            reader,
                                            "MonthNumber"
                                        ),

                                    TotalCounterMeasures = GetInt(reader, "TotalCounterMeasures"),
                                    ClosurePercentage =
                                        GetDecimal(
                                            reader,
                                            "ClosurePercentage"
                                        )
                                }
                            );
                        }
                    }

                    // 8 - Top Delays
                    if (reader.NextResult())
                    {
                        while (reader.Read())
                        {
                            model.TopDelays.Add(
                                new CMDTopDelayVM
                                {
                                    DelayDate =
                                        GetNullableDateTime(
                                            reader,
                                            "DelayDate"
                                        ),

                                    Plant =
                                        NormalizeCMDPlant(
                                            GetString(
                                                reader,
                                                "Plant"
                                            )
                                        ),

                                    Shift =
                                        GetString(
                                            reader,
                                            "Shift"
                                        ),

                                    AgencyName =
                                        GetString(
                                            reader,
                                            "AgencyName"
                                        ),

                                    TotalDuration =
                                        GetDecimal(
                                            reader,
                                            "TotalDuration"
                                        ),

                                    DelayCode =
                                        GetString(
                                            reader,
                                            "DelayCode"
                                        ),

                                    EquipmentCode =
                                        GetString(
                                            reader,
                                            "EquipmentCode"
                                        ),

                                    Description =
                                        GetString(
                                            reader,
                                            "Description"
                                        ),

                                    ReasonForOccurrence =
                                        GetString(
                                            reader,
                                            "ReasonForOccurrence"
                                        ),

                                    ActionTaken =
                                        GetString(
                                            reader,
                                            "ActionTaken"
                                        )
                                }
                            );
                        }
                    }
                }
            }

            return model;
        }


        // =============================================================
        // DAILY PRODUCTION ONLY
        // Executes the existing dashboard SP with one date and reads only
        // its first result set. No selected-period accumulation is returned.
        // =============================================================
        public ProductionSummaryVM GetDailyProduction(
            DateTime productionDate)
        {
            productionDate =
                productionDate.Date;

            using (
                SqlConnection connection =
                    new SqlConnection(
                        connectionString
                    )
            )
            using (
                SqlCommand command =
                    new SqlCommand(
                        "dbo.sp_GetCMDPerformanceDashboard",
                        connection
                    )
            )
            {
                command.CommandType =
                    CommandType.StoredProcedure;

                command.CommandTimeout =
                    120;

                command.Parameters.Add(
                    "@FromDate",
                    SqlDbType.Date
                ).Value = productionDate;

                command.Parameters.Add(
                    "@ToDate",
                    SqlDbType.Date
                ).Value = productionDate;

                connection.Open();

                using (
                    SqlDataReader reader =
                        command.ExecuteReader(
                            CommandBehavior.SingleResult
                        )
                )
                {
                    if (reader.Read())
                    {
                        return ReadProductionSummary(
                            reader
                        );
                    }
                }
            }

            return new ProductionSummaryVM();
        }


        // =============================================================
        // RCA (ROOT CAUSE) FAILURES FOR THE SELECTED DATE RANGE
        // SMP  -> dbo.SMPDelayDaywise (root cause lives on the delay row)
        // RM   -> dbo.PlantDelay + dbo.FailureAnalysis (FailureAnalysis.DelayID = PlantDelay.ID)
        // Hours = SUM(minutes) / 60. Only active rows (StatusID = 1).
        // =============================================================
        public List<TopFailureVM> GetRCAFailuresFromTables(
            DateTime fromDate,
            DateTime toDate)
        {
            fromDate = fromDate.Date;
            toDate = toDate.Date;

            if (fromDate > toDate)
            {
                DateTime temp = fromDate;
                fromDate = toDate;
                toDate = temp;
            }

            const string sql = @"
SELECT  'SMPDelayDaywise' AS Src,
        'SMP' AS Plant,
        LTRIM(RTRIM(d.FailureCategory2RootCause)) AS Name,
        CAST(SUM(ISNULL(d.TotalMinutes, 0)) / 60.0 AS DECIMAL(18, 2)) AS DelayHours
FROM    dbo.SMPDelayDaywise d
WHERE   d.StatusID = 1
        AND d.ProductionDate >= @FromDate
        AND d.ProductionDate <  DATEADD(DAY, 1, @ToDate)
        AND NULLIF(LTRIM(RTRIM(d.FailureCategory2RootCause)), '') IS NOT NULL
GROUP BY LTRIM(RTRIM(d.FailureCategory2RootCause))

UNION ALL

SELECT  'PlantDelay' AS Src,
        LTRIM(RTRIM(pd.Plant)) AS Plant,
        LTRIM(RTRIM(fa.FailureCategory2RootCause)) AS Name,
        CAST(SUM(ISNULL(pd.TotalDuration, 0)) / 60.0 AS DECIMAL(18, 2)) AS DelayHours
FROM    dbo.PlantDelay pd
        INNER JOIN dbo.FailureAnalysis fa
            ON fa.DelayID = pd.ID
           AND ISNULL(fa.StatusID, 1) = 1
WHERE   pd.StatusID = 1
        AND pd.[Date] >= @FromDate
        AND pd.[Date] <  DATEADD(DAY, 1, @ToDate)
        AND NULLIF(LTRIM(RTRIM(fa.FailureCategory2RootCause)), '') IS NOT NULL
GROUP BY LTRIM(RTRIM(pd.Plant)), LTRIM(RTRIM(fa.FailureCategory2RootCause));";

            List<TopFailureVM> list = new List<TopFailureVM>();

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
                        string plant = NormalizeCMDPlant(GetString(reader, "Plant"));

                        // PlantDelay may also hold SMP rows created by the SMP import.
                        // SMP RCA must come only from SMPDelayDaywise, so skip them here.
                        bool fromPlantDelay = GetString(reader, "Src") == "PlantDelay";

                        if ((fromPlantDelay && plant == "SMP") ||
                            (plant != "SMP" && plant != "RM1" && plant != "RM2"))
                        {
                            continue;
                        }

                        list.Add(new TopFailureVM
                        {
                            Plant = plant,
                            Name = GetString(reader, "Name"),
                            DelayHours = GetDecimal(reader, "DelayHours"),
                            FailureType = "RCA"
                        });
                    }
                }
            }

            return list;
        }


        // =============================================================
        // RM1 / RM2 FINISHED PRODUCT - SAME RULE AS RM PRODUCTION DASHBOARD
        // sp_GetDichargedHeat: every active BilletDischarging row takes the
        // latest active BundlingSection row with the same HeatNo, same day
        // and same shift, and its TheoriticalWeight is summed.
        // Returned per day + plant (RM1 / RM2) so Daily, MTD and YTD can be
        // summed in the controller.
        // =============================================================
        public List<KeyValuePair<DateTime, KeyValuePair<string, decimal>>> GetRollingMillFinishedByDay(
            DateTime fromDate,
            DateTime toDate)
        {
            const string sql = @"
SELECT  CAST(bd.[Date] AS DATE) AS ProductionDate,
        LTRIM(RTRIM(ISNULL(bd.Plant, N''))) AS Plant,
        SUM(ISNULL(bs.TheoriticalWeight, 0)) AS FinishedTon
FROM    dbo.BilletDischarging bd
        OUTER APPLY
        (
            SELECT TOP 1 bs1.TheoriticalWeight
            FROM   dbo.BundlingSection bs1
            WHERE  LTRIM(RTRIM(bs1.HeatNo)) = LTRIM(RTRIM(bd.HeatNo))
                   AND bs1.[Date] >= CONVERT(DATE, bd.[Date])
                   AND bs1.[Date] <  DATEADD(DAY, 1, CONVERT(DATE, bd.[Date]))
                   AND LTRIM(RTRIM(bs1.[Shift])) = LTRIM(RTRIM(bd.[Shift]))
                   AND bs1.StatusID = 1
            ORDER BY bs1.ID DESC
        ) bs
WHERE   bd.StatusID = 1
        AND bd.[Date] >= @FromDate
        AND bd.[Date] <  DATEADD(DAY, 1, @ToDate)
GROUP BY CAST(bd.[Date] AS DATE), LTRIM(RTRIM(ISNULL(bd.Plant, N'')));";

            var list = new List<KeyValuePair<DateTime, KeyValuePair<string, decimal>>>();

            using (SqlConnection connection = new SqlConnection(connectionString))
            using (SqlCommand command = new SqlCommand(sql, connection))
            {
                command.CommandType = CommandType.Text;
                command.CommandTimeout = 120;
                command.Parameters.Add("@FromDate", SqlDbType.Date).Value = fromDate.Date;
                command.Parameters.Add("@ToDate", SqlDbType.Date).Value = toDate.Date;

                connection.Open();

                using (SqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        string compact = new string(
                            GetString(reader, "Plant").Where(char.IsLetterOrDigit).ToArray()
                        ).ToUpperInvariant();

                        string plant =
                            compact == "RM2" || compact == "RM02" || compact == "ROLLINGMILL2" || compact == "ROLLINGMILL02"
                                ? "RM2"
                                : compact == "RM1" || compact == "RM01" || compact == "ROLLINGMILL1" ||
                                  compact == "ROLLINGMILL01" || compact == "ROLLINGMILL"
                                    ? "RM1"
                                    : null;

                        if (plant == null)
                        {
                            continue;
                        }

                        DateTime day = Convert.ToDateTime(reader["ProductionDate"]).Date;

                        list.Add(new KeyValuePair<DateTime, KeyValuePair<string, decimal>>(
                            day,
                            new KeyValuePair<string, decimal>(plant, GetDecimal(reader, "FinishedTon"))));
                    }
                }
            }

            return list;
        }


        // =============================================================
        // SMP ACTUAL + PLAN FOR ANY DATE RANGE
        // Source: dbo.SMPDayWiseProduction (TotalCastedTon / ProductionPlan),
        // the same table the SMP dashboard and sp_GetCMDPerformanceDashboard use.
        // =============================================================
        public KeyValuePair<decimal, decimal> GetSMPDayWiseProductionTotals(
            DateTime fromDate,
            DateTime toDate)
        {
            const string sql = @"
SELECT  ISNULL(SUM(ISNULL(S.TotalCastedTon, 0)), 0) AS ActualTon,
        ISNULL(SUM(ISNULL(S.ProductionPlan, 0)), 0) AS PlanTon
FROM    dbo.SMPDayWiseProduction S
WHERE   ISNULL(S.StatusID, 1) = 1
        AND S.[Date] >= @FromDate
        AND S.[Date] <  DATEADD(DAY, 1, @ToDate);";

            using (SqlConnection connection = new SqlConnection(connectionString))
            using (SqlCommand command = new SqlCommand(sql, connection))
            {
                command.CommandType = CommandType.Text;
                command.CommandTimeout = 120;
                command.Parameters.Add("@FromDate", SqlDbType.Date).Value = fromDate.Date;
                command.Parameters.Add("@ToDate", SqlDbType.Date).Value = toDate.Date;

                connection.Open();

                using (SqlDataReader reader = command.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        return new KeyValuePair<decimal, decimal>(
                            GetDecimal(reader, "ActualTon"),
                            GetDecimal(reader, "PlanTon"));
                    }
                }
            }

            return new KeyValuePair<decimal, decimal>(0m, 0m);
        }


        // =============================================================
        // DTD / MTD AGENCY DOWNTIME %
        // SMP      -> dbo.SMPDelayDaywise (Scheduled/Unscheduled from
        //             dbo.DelayAgency.DelayType of the SMP agency)
        // RM1/RM2  -> dbo.PlantDelay (DelayType on the delay row)
        // Formula (same as sp_GetCMDPerformanceDashboard):
        //   Downtime % = Unscheduled agency minutes /
        //                (Base minutes - Scheduled minutes) * 100
        //   Selected base = selected days * 1440, MTD base = elapsed days * 1440
        // =============================================================
        public List<DowntimeSummaryVM> GetDowntimeFromTables(DateTime fromDate, DateTime toDate)
        {
            // "DTD" box = selected From..To (one day when From = To),
            // "MTD" box = month start..To Date.
            fromDate = fromDate.Date;
            toDate = toDate.Date;
            if (fromDate > toDate) { DateTime tmp = fromDate; fromDate = toDate; toDate = tmp; }
            DateTime mtdStart = new DateTime(toDate.Year, toDate.Month, 1);
            DateTime queryFrom = fromDate < mtdStart ? fromDate : mtdStart;

            const string sql = @"
SELECT  'SMP' AS Plant,
        CAST(S.ProductionDate AS DATE) AS DelayDate,
        ISNULL(S.Agency, N'') AS Agency,
        ISNULL(A.DelayType, N'') AS DelayType,
        SUM(CAST(ISNULL(S.TotalMinutes, 0) AS DECIMAL(18, 4))) AS Minutes
FROM    dbo.SMPDelayDaywise S
        OUTER APPLY
        (
            SELECT TOP 1 DA.DelayType
            FROM   dbo.DelayAgency DA
            WHERE  ISNULL(DA.StatusID, 1) = 1
                   AND UPPER(REPLACE(ISNULL(DA.Area, N''), N' ', N'')) LIKE N'%STEEL%'
                   AND (LTRIM(RTRIM(DA.AgencyCode)) = LTRIM(RTRIM(S.AgencyCode))
                        OR LTRIM(RTRIM(DA.AgencyName)) = LTRIM(RTRIM(S.Agency)))
            ORDER BY CASE WHEN LTRIM(RTRIM(DA.AgencyCode)) = LTRIM(RTRIM(S.AgencyCode)) THEN 0 ELSE 1 END
        ) A
WHERE   ISNULL(S.StatusID, 1) = 1
        AND S.ProductionDate >= @FromDate
        AND S.ProductionDate <  DATEADD(DAY, 1, @ToDate)
GROUP BY CAST(S.ProductionDate AS DATE), ISNULL(S.Agency, N''), ISNULL(A.DelayType, N'')

UNION ALL

SELECT  LTRIM(RTRIM(ISNULL(PD.Plant, N''))) AS Plant,
        CAST(PD.[Date] AS DATE) AS DelayDate,
        ISNULL(PD.AgencyName, N'') AS Agency,
        ISNULL(PD.DelayType, N'') AS DelayType,
        SUM(CAST(ISNULL(PD.TotalDuration, 0) AS DECIMAL(18, 4))) AS Minutes
FROM    dbo.PlantDelay PD
WHERE   ISNULL(PD.StatusID, 1) = 1
        AND PD.[Date] >= @FromDate
        AND PD.[Date] <  DATEADD(DAY, 1, @ToDate)
GROUP BY LTRIM(RTRIM(ISNULL(PD.Plant, N''))), CAST(PD.[Date] AS DATE), ISNULL(PD.AgencyName, N''), ISNULL(PD.DelayType, N'');";

            // plant -> [dtdMech, dtdElec, dtdCrane, dtdUtil, dtdSched, mtdMech, mtdElec, mtdCrane, mtdUtil, mtdSched]
            var totals = new Dictionary<string, decimal[]>
            {
                { "SMP", new decimal[10] },
                { "RM1", new decimal[10] },
                { "RM2", new decimal[10] }
            };

            using (SqlConnection connection = new SqlConnection(connectionString))
            using (SqlCommand command = new SqlCommand(sql, connection))
            {
                command.CommandType = CommandType.Text;
                command.CommandTimeout = 120;
                command.Parameters.Add("@FromDate", SqlDbType.Date).Value = queryFrom;
                command.Parameters.Add("@ToDate", SqlDbType.Date).Value = toDate;

                connection.Open();

                using (SqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        string rawPlant = GetString(reader, "Plant");
                        string compact = new string(rawPlant.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

                        string plant;
                        if (rawPlant == "SMP")
                            plant = "SMP";                       // only from SMPDelayDaywise
                        else if (compact.Contains("RM2") || compact.Contains("ROLLINGMILL2"))
                            plant = "RM2";
                        else if (compact.Contains("RM1") || compact.Contains("ROLLINGMILL1") || compact == "ROLLINGMILL" || compact == "RM")
                            plant = "RM1";
                        else
                            continue;                            // SMP rows in PlantDelay are ignored

                        string agency = GetString(reader, "Agency").ToUpperInvariant();
                        string delayType = new string(GetString(reader, "DelayType").Where(char.IsLetter).ToArray()).ToUpperInvariant();
                        bool scheduled = !delayType.Contains("UNSCHEDULED") &&
                                         (delayType.Contains("SCHEDULED") || delayType.Contains("PLANNED"));

                        int category =
                            agency.Contains("MECHAN") ? 0 :
                            agency.Contains("ELECTR") ? 1 :
                            agency.Contains("CRANE") ? 2 :
                            agency.Contains("UTILIT") ? 3 : -1;

                        DateTime day = Convert.ToDateTime(reader["DelayDate"]).Date;
                        decimal minutes = GetDecimal(reader, "Minutes");
                        decimal[] t = totals[plant];

                        // MTD
                        if (day >= mtdStart)
                        {
                            if (scheduled) t[9] += minutes;
                            else if (category >= 0) t[5 + category] += minutes;
                        }

                        // Selected period (From..To)
                        if (day >= fromDate && day <= toDate)
                        {
                            if (scheduled) t[4] += minutes;
                            else if (category >= 0) t[category] += minutes;
                        }
                    }
                }
            }

            decimal dtdBase = ((toDate - fromDate).Days + 1) * 1440m;
            decimal mtdBase = ((toDate - mtdStart).Days + 1) * 1440m;

            Func<decimal, decimal, decimal> pct = (mins, available) =>
                available > 0m ? Math.Round(mins * 100m / available, 2) : 0m;

            var result = new List<DowntimeSummaryVM>();

            foreach (string plant in new[] { "SMP", "RM1", "RM2" })
            {
                decimal[] t = totals[plant];
                decimal dtdAvailable = dtdBase - t[4];
                decimal mtdAvailable = mtdBase - t[9];

                result.Add(new DowntimeSummaryVM
                {
                    Plant = plant,
                    DTDMechanical = pct(t[0], dtdAvailable),
                    DTDElectrical = pct(t[1], dtdAvailable),
                    DTDCranes = pct(t[2], dtdAvailable),
                    DTDUtilities = pct(t[3], dtdAvailable),
                    MTDMechanical = pct(t[5], mtdAvailable),
                    MTDElectrical = pct(t[6], mtdAvailable),
                    MTDCranes = pct(t[7], mtdAvailable),
                    MTDUtilities = pct(t[8], mtdAvailable)
                });
            }

            return result;
        }


        private ProductionSummaryVM ReadProductionSummary(
            SqlDataReader reader)
        {
            return new ProductionSummaryVM
            {
                SMP =
                    GetDecimal(
                        reader,
                        "SMP"
                    ),

                RM1 =
                    GetDecimal(
                        reader,
                        "RM1"
                    ),

                RM2 =
                    GetDecimal(
                        reader,
                        "RM2"
                    ),

                ComparisonPercentage =
                    GetDecimal(
                        reader,
                        "ComparisonPercentage"
                    )
            };
        }
        private string NormalizeCMDPlant(
            string plant)
        {
            string value =
                (plant ?? "")
                    .Trim()
                    .ToUpper();

            if (
                value == "SMP" ||
                value == "STEEL MAKING" ||
                value == "STEEL MAKING PLANT" ||
                value == "MELT SHOP" ||
                value == "EAF" ||
                value == "LF" ||
                value == "CCM"
            )
            {
                return "SMP";
            }

            if (
                value == "RM1" ||
                value == "ROLLING MILL 1" ||
                value == "ROLLING MILL1"
            )
            {
                return "RM1";
            }

            if (
                value == "RM2" ||
                value == "ROLLING MILL 2" ||
                value == "ROLLING MILL2"
            )
            {
                return "RM2";
            }

            return value;
        }

        private static string GetString(
            IDataRecord reader,
            string columnName)
        {
            int ordinal;

            try
            {
                ordinal = reader.GetOrdinal(columnName);
            }
            catch (IndexOutOfRangeException)
            {
                return string.Empty;
            }

            if (reader.IsDBNull(ordinal))
            {
                return string.Empty;
            }

            return Convert.ToString(reader.GetValue(ordinal));
        }

        private static DateTime? GetNullableDateTime(
            IDataRecord reader,
            string columnName)
        {
            int ordinal;

            try
            {
                ordinal = reader.GetOrdinal(columnName);
            }
            catch (IndexOutOfRangeException)
            {
                return null;
            }

            if (reader.IsDBNull(ordinal))
            {
                return null;
            }

            DateTime value;

            return DateTime.TryParse(
                Convert.ToString(reader.GetValue(ordinal)),
                out value
            )
                ? value
                : (DateTime?)null;
        }


        private static decimal GetDecimal(
            IDataRecord reader,
            string columnName)
        {
            int ordinal;

            try
            {
                ordinal = reader.GetOrdinal(columnName);
            }
            catch (IndexOutOfRangeException)
            {
                return 0;
            }

            if (reader.IsDBNull(ordinal))
            {
                return 0;
            }

            decimal value;

            return decimal.TryParse(
                Convert.ToString(reader.GetValue(ordinal)),
                out value
            )
                ? value
                : 0;
        }

        private static int GetInt(
            IDataRecord reader,
            string columnName)
        {
            int ordinal;

            try
            {
                ordinal = reader.GetOrdinal(columnName);
            }
            catch (IndexOutOfRangeException)
            {
                return 0;
            }

            if (reader.IsDBNull(ordinal))
            {
                return 0;
            }

            int value;

            return int.TryParse(
                Convert.ToString(reader.GetValue(ordinal)),
                out value
            )
                ? value
                : 0;
        }
    }
}
