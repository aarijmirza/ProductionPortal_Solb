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
        AND (UPPER(ISNULL(d.Agency, N'')) LIKE N'%MECHAN%' OR UPPER(ISNULL(d.Agency, N'')) LIKE N'%ELECTR%'
             OR UPPER(ISNULL(d.Agency, N'')) LIKE N'%CRANE%' OR UPPER(ISNULL(d.Agency, N'')) LIKE N'%UTILIT%')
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
        AND (UPPER(ISNULL(pd.AgencyName, N'')) LIKE N'%MECHAN%' OR UPPER(ISNULL(pd.AgencyName, N'')) LIKE N'%ELECTR%'
             OR UPPER(ISNULL(pd.AgencyName, N'')) LIKE N'%CRANE%' OR UPPER(ISNULL(pd.AgencyName, N'')) LIKE N'%UTILIT%')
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


        // Use the same date, plant, shift and heat grouping as Finished Product Shift Summary.
        public List<KeyValuePair<DateTime, KeyValuePair<string, decimal>>> GetRollingMillFinishedByDay(
            DateTime fromDate,
            DateTime toDate)
        {
            var rows = new RollingMillRepository().GetFinishedProductShiftSummary(fromDate, toDate, null, null);
            return rows.Where(row => row.Date.HasValue).Select(row => new
                {
                    Date = row.Date.Value.Date,
                    Plant = new string((row.Plant ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant(),
                    Weight = row.FinishedProductWeight
                })
                .Select(row => new
                {
                    row.Date,
                    Plant = row.Plant == "RM2" || row.Plant == "RM02" ||
                        row.Plant == "ROLLINGMILL2" || row.Plant == "ROLLINGMILL02" ? "RM2" :
                        row.Plant == "RM1" || row.Plant == "RM01" || row.Plant == "ROLLINGMILL1" ||
                        row.Plant == "ROLLINGMILL01" || row.Plant == "ROLLINGMILL" ? "RM1" : null,
                    row.Weight
                })
                .Where(row => row.Plant != null)
                .GroupBy(row => new { row.Date, row.Plant })
                .Select(group => new KeyValuePair<DateTime, KeyValuePair<string, decimal>>(
                    group.Key.Date,
                    new KeyValuePair<string, decimal>(group.Key.Plant, group.Sum(row => row.Weight))))
                .ToList();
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

            // ---- production days ----
            // DTD / MTD are calculated on production days only:
            // SMP = SMPDayWiseProduction.TotalCastedTon > 0,
            // RM1 / RM2 = finished production > 0.
            // Delays of a day without production are not counted.
            // If a period has no production day at all, calendar days are used.
            // SMP: day-wise Availability (SMPDayWiseProduction) and all
            // unscheduled SMP delay minutes, for the SMP Dashboard formula.
            var smpAvailability = new List<KeyValuePair<DateTime, decimal>>();
            decimal smpAllDelayDtd = 0m, smpAllDelayMtd = 0m;

            var productionDays = new Dictionary<string, HashSet<DateTime>>
            {
                { "SMP", new HashSet<DateTime>() },
                { "RM1", new HashSet<DateTime>() },
                { "RM2", new HashSet<DateTime>() }
            };

            using (SqlConnection connection = new SqlConnection(connectionString))
            using (SqlCommand command = new SqlCommand(@"
SELECT CAST(P.[Date] AS DATE) AS ProductionDay,
       P.Availability
FROM   dbo.SMPDayWiseProduction P
WHERE  ISNULL(P.StatusID, 1) = 1
       AND ISNULL(P.TotalCastedTon, 0) > 0
       AND P.[Date] >= @FromDate
       AND P.[Date] <  DATEADD(DAY, 1, @ToDate);", connection))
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
                        DateTime pday = Convert.ToDateTime(reader["ProductionDay"]).Date;
                        productionDays["SMP"].Add(pday);

                        decimal availabilityValue;
                        if (reader["Availability"] != DBNull.Value &&
                            decimal.TryParse(Convert.ToString(reader["Availability"]), out availabilityValue))
                        {
                            smpAvailability.Add(new KeyValuePair<DateTime, decimal>(pday, availabilityValue));
                        }
                    }
                }
            }

            try
            {
                foreach (var rm in GetRollingMillFinishedByDay(queryFrom, toDate))
                {
                    if (rm.Value.Value > 0m && productionDays.ContainsKey(rm.Value.Key))
                        productionDays[rm.Value.Key].Add(rm.Key.Date);
                }
            }
            catch
            {
                // RM production not available: RM1 / RM2 fall back to calendar days.
            }

            Func<string, DateTime, int> prodDayCount = (plantKey, start) =>
                productionDays[plantKey].Count(d => d >= start && d <= toDate);

            var dtdAllDays = new Dictionary<string, bool>();
            var mtdAllDays = new Dictionary<string, bool>();
            foreach (string plantKey in productionDays.Keys)
            {
                dtdAllDays[plantKey] = prodDayCount(plantKey, fromDate) == 0;
                mtdAllDays[plantKey] = prodDayCount(plantKey, mtdStart) == 0;
            }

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
                        bool isProductionDay = productionDays[plant].Contains(day);

                        // SMP: total of ALL unscheduled delays (every agency),
                        // same total the SMP Dashboard splits the downtime over.
                        if (plant == "SMP" && !scheduled)
                        {
                            if (day >= mtdStart && (mtdAllDays[plant] || isProductionDay))
                                smpAllDelayMtd += minutes;
                            if (day >= fromDate && day <= toDate && (dtdAllDays[plant] || isProductionDay))
                                smpAllDelayDtd += minutes;
                        }

                        // Only Mechanical, Electrical, Cranes and Utility are used.
                        if (category < 0)
                            continue;

                        decimal[] t = totals[plant];

                        // MTD
                        if (day >= mtdStart && (mtdAllDays[plant] || isProductionDay))
                        {
                            if (scheduled) t[9] += minutes;
                            else if (category >= 0) t[5 + category] += minutes;
                        }

                        // Selected period (From..To)
                        if (day >= fromDate && day <= toDate && (dtdAllDays[plant] || isProductionDay))
                        {
                            if (scheduled) t[4] += minutes;
                            else if (category >= 0) t[category] += minutes;
                        }
                    }
                }
            }

            int dtdCalendarDays = (toDate - fromDate).Days + 1;
            int mtdCalendarDays = (toDate - mtdStart).Days + 1;

            Func<decimal, decimal, decimal> pct = (mins, available) =>
                available > 0m ? Math.Round(mins * 100m / available, 2) : 0m;

            var result = new List<DowntimeSummaryVM>();

            foreach (string plant in new[] { "SMP", "RM1", "RM2" })
            {
                decimal[] t = totals[plant];
                decimal dtdBase = (dtdAllDays[plant] ? dtdCalendarDays : prodDayCount(plant, fromDate)) * 1440m;
                decimal mtdBase = (mtdAllDays[plant] ? mtdCalendarDays : prodDayCount(plant, mtdStart)) * 1440m;
                decimal dtdAvailable = dtdBase - t[4];
                decimal mtdAvailable = mtdBase - t[9];

                if (plant == "SMP")
                {
                    // Same formula as the SMP Daily Dashboard:
                    //   downtime = 100 - average Availability of the production days
                    //   split over the delays by their minutes.
                    Func<DateTime, decimal> avgAvailability = start =>
                    {
                        var values = smpAvailability
                            .Where(x => x.Key >= start && x.Key <= toDate)
                            .Select(x => x.Value)
                            .ToList();
                        decimal avg = values.Count > 0 ? Math.Round(values.Average(), 2) : 100m;
                        return Math.Max(0m, Math.Min(100m, avg));
                    };

                    decimal dtdDown = 100m - avgAvailability(fromDate);
                    decimal mtdDown = 100m - avgAvailability(mtdStart);

                    Func<decimal, decimal, decimal, decimal> share = (mins, down, total) =>
                        total > 0m ? Math.Round(down * mins / total, 2) : 0m;

                    result.Add(new DowntimeSummaryVM
                    {
                        Plant = plant,
                        DTDMechanical = share(t[0], dtdDown, smpAllDelayDtd),
                        DTDElectrical = share(t[1], dtdDown, smpAllDelayDtd),
                        DTDCranes = share(t[2], dtdDown, smpAllDelayDtd),
                        DTDUtilities = share(t[3], dtdDown, smpAllDelayDtd),
                        MTDMechanical = share(t[5], mtdDown, smpAllDelayMtd),
                        MTDElectrical = share(t[6], mtdDown, smpAllDelayMtd),
                        MTDCranes = share(t[7], mtdDown, smpAllDelayMtd),
                        MTDUtilities = share(t[8], mtdDown, smpAllDelayMtd)
                    });
                    continue;
                }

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


        // =============================================================
        // CMD tables: SMP from SMPDelayDaywise, RM1/RM2 from PlantDelay.
        // Scheduled / planned delays are left out (same rule as the
        // SMP Downtime % section and the SMP Daily Dashboard).
        // =============================================================
        private const string CmdScheduledDelayTypeSql =
            "(UPPER(REPLACE({0}, N' ', N'')) NOT LIKE N'%UNSCHEDULED%' AND " +
            "(UPPER(REPLACE({0}, N' ', N'')) LIKE N'%SCHEDULED%' OR UPPER(REPLACE({0}, N' ', N'')) LIKE N'%PLANNED%'))";

        // Only the 4 maintenance agencies are used on the CMD Dashboard.
        private const string CmdFourAgenciesSql =
            "(UPPER({0}) LIKE N'%MECHAN%' OR UPPER({0}) LIKE N'%ELECTR%' OR UPPER({0}) LIKE N'%CRANE%' OR UPPER({0}) LIKE N'%UTILIT%')";

        private const string CmdSmpAgencyApplySql = @"
        OUTER APPLY
        (
            SELECT TOP 1 DA.DelayType
            FROM   dbo.DelayAgency DA
            WHERE  ISNULL(DA.StatusID, 1) = 1
                   AND UPPER(REPLACE(ISNULL(DA.Area, N''), N' ', N'')) LIKE N'%STEEL%'
                   AND (LTRIM(RTRIM(DA.AgencyCode)) = LTRIM(RTRIM(S.AgencyCode))
                        OR LTRIM(RTRIM(DA.AgencyName)) = LTRIM(RTRIM(S.Agency)))
            ORDER BY CASE WHEN LTRIM(RTRIM(DA.AgencyCode)) = LTRIM(RTRIM(S.AgencyCode)) THEN 0 ELSE 1 END
        ) A";

        private static string CmdTablePlant(string rawPlant, bool fromSmpTable)
        {
            if (fromSmpTable)
                return "SMP";

            string compact = new string((rawPlant ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

            if (compact.Contains("RM2") || compact.Contains("ROLLINGMILL2"))
                return "RM2";

            if (compact.Contains("RM1") || compact.Contains("ROLLINGMILL1") || compact == "ROLLINGMILL" || compact == "RM")
                return "RM1";

            return null; // SMP rows in PlantDelay are ignored
        }

        public List<TopFailureVM> GetEquipmentFailuresFromTables(DateTime fromDate, DateTime toDate)
        {
            fromDate = fromDate.Date;
            toDate = toDate.Date;
            if (fromDate > toDate) { DateTime tmp = fromDate; fromDate = toDate; toDate = tmp; }

            string sql = @"
SELECT  'SMPDelayDaywise' AS Src,
        'SMP' AS Plant,
        LTRIM(RTRIM(ISNULL(S.Equipment, N''))) AS Name,
        CAST(SUM(CAST(ISNULL(S.TotalMinutes, 0) AS DECIMAL(18, 4))) / 60.0 AS DECIMAL(18, 2)) AS DelayHours
FROM    dbo.SMPDelayDaywise S" + CmdSmpAgencyApplySql + @"
WHERE   ISNULL(S.StatusID, 1) = 1
        AND S.ProductionDate >= @FromDate
        AND S.ProductionDate <  DATEADD(DAY, 1, @ToDate)
        AND NOT " + string.Format(CmdScheduledDelayTypeSql, "ISNULL(A.DelayType, N'')") + @"
        AND " + string.Format(CmdFourAgenciesSql, "ISNULL(S.Agency, N'')") + @"
GROUP BY LTRIM(RTRIM(ISNULL(S.Equipment, N'')))

UNION ALL

SELECT  'PlantDelay' AS Src,
        LTRIM(RTRIM(ISNULL(PD.Plant, N''))) AS Plant,
        LTRIM(RTRIM(ISNULL(PD.Equipments, N''))) AS Name,
        CAST(SUM(CAST(ISNULL(PD.TotalDuration, 0) AS DECIMAL(18, 4))) / 60.0 AS DECIMAL(18, 2)) AS DelayHours
FROM    dbo.PlantDelay PD
WHERE   ISNULL(PD.StatusID, 1) = 1
        AND PD.[Date] >= @FromDate
        AND PD.[Date] <  DATEADD(DAY, 1, @ToDate)
        AND NOT " + string.Format(CmdScheduledDelayTypeSql, "ISNULL(PD.DelayType, N'')") + @"
        AND " + string.Format(CmdFourAgenciesSql, "ISNULL(PD.AgencyName, N'')") + @"
GROUP BY LTRIM(RTRIM(ISNULL(PD.Plant, N''))), LTRIM(RTRIM(ISNULL(PD.Equipments, N'')));";

            var list = new List<TopFailureVM>();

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
                        string plant = CmdTablePlant(GetString(reader, "Plant"), GetString(reader, "Src") == "SMPDelayDaywise");
                        if (plant == null)
                            continue;

                        list.Add(new TopFailureVM
                        {
                            Plant = plant,
                            Name = GetString(reader, "Name"),
                            DelayHours = GetDecimal(reader, "DelayHours"),
                            FailureType = "Equipment"
                        });
                    }
                }
            }

            return list;
        }

        public List<CMDTopDelayVM> GetTopDelaysFromTables(DateTime fromDate, DateTime toDate)
        {
            fromDate = fromDate.Date;
            toDate = toDate.Date;
            if (fromDate > toDate) { DateTime tmp = fromDate; fromDate = toDate; toDate = tmp; }

            string sql = @"
SELECT TOP 20
        'SMPDelayDaywise' AS Src,
        S.ProductionDate AS DelayDate,
        'SMP' AS Plant,
        ISNULL(S.ShiftGroup, N'') AS Shift,
        ISNULL(S.Agency, N'') AS AgencyName,
        CAST(ISNULL(S.TotalMinutes, 0) AS DECIMAL(18, 2)) AS TotalDuration,
        ISNULL(S.DelayCode, N'') AS DelayCode,
        ISNULL(S.Equipment, N'') AS EquipmentCode,
        ISNULL(S.DelayDescription, N'') AS Description,
        ISNULL(S.ReasonForOccurrence, N'') AS ReasonForOccurrence,
        ISNULL(S.ActionTaken, N'') AS ActionTaken
FROM    dbo.SMPDelayDaywise S" + CmdSmpAgencyApplySql + @"
WHERE   ISNULL(S.StatusID, 1) = 1
        AND S.ProductionDate >= @FromDate
        AND S.ProductionDate <  DATEADD(DAY, 1, @ToDate)
        AND NOT " + string.Format(CmdScheduledDelayTypeSql, "ISNULL(A.DelayType, N'')") + @"
        AND " + string.Format(CmdFourAgenciesSql, "ISNULL(S.Agency, N'')") + @"
ORDER BY ISNULL(S.TotalMinutes, 0) DESC;

SELECT TOP 60
        'PlantDelay' AS Src,
        PD.[Date] AS DelayDate,
        LTRIM(RTRIM(ISNULL(PD.Plant, N''))) AS Plant,
        ISNULL(PD.Shift, N'') AS Shift,
        ISNULL(PD.AgencyName, N'') AS AgencyName,
        CAST(ISNULL(PD.TotalDuration, 0) AS DECIMAL(18, 2)) AS TotalDuration,
        ISNULL(PD.Delaycode, N'') AS DelayCode,
        ISNULL(PD.Equipments, N'') AS EquipmentCode,
        COALESCE(NULLIF(LTRIM(RTRIM(PD.DelayDescription1)), N''), PD.DelayDescription, N'') AS Description,
        COALESCE(NULLIF(LTRIM(RTRIM(PD.ReasonForOccurence1)), N''), PD.ReasonForOccurence, N'') AS ReasonForOccurrence,
        COALESCE(NULLIF(LTRIM(RTRIM(PD.ActionTaken1)), N''), PD.ActionTaken, N'') AS ActionTaken
FROM    dbo.PlantDelay PD
WHERE   ISNULL(PD.StatusID, 1) = 1
        AND PD.[Date] >= @FromDate
        AND PD.[Date] <  DATEADD(DAY, 1, @ToDate)
        AND NOT " + string.Format(CmdScheduledDelayTypeSql, "ISNULL(PD.DelayType, N'')") + @"
        AND " + string.Format(CmdFourAgenciesSql, "ISNULL(PD.AgencyName, N'')") + @"
ORDER BY ISNULL(PD.TotalDuration, 0) DESC;";

            var list = new List<CMDTopDelayVM>();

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
                    do
                    {
                        while (reader.Read())
                        {
                            string plant = CmdTablePlant(GetString(reader, "Plant"), GetString(reader, "Src") == "SMPDelayDaywise");
                            if (plant == null)
                                continue;

                            list.Add(new CMDTopDelayVM
                            {
                                DelayDate = GetNullableDateTime(reader, "DelayDate"),
                                Plant = plant,
                                Shift = GetString(reader, "Shift"),
                                AgencyName = GetString(reader, "AgencyName"),
                                TotalDuration = GetDecimal(reader, "TotalDuration"),
                                DelayCode = GetString(reader, "DelayCode"),
                                EquipmentCode = GetString(reader, "EquipmentCode"),
                                Description = GetString(reader, "Description"),
                                ReasonForOccurrence = GetString(reader, "ReasonForOccurrence"),
                                ActionTaken = GetString(reader, "ActionTaken")
                            });
                        }
                    }
                    while (reader.NextResult());
                }
            }

            return list
                .OrderByDescending(x => x.TotalDuration)
                .Take(5)
                .ToList();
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
