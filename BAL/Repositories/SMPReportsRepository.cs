using DAL.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WebAPICode.Helpers;

namespace BAL.Repositories
{
    public class SMPReportsRepository
    {
        public static DataTable _dt;
        public static DataSet _ds;
        public SMPReportsRepository() : base()
        {
            _dt = new DataTable();
            _ds = new DataSet();
        }

        //public SMPDailyPerformanceReportBLL GetDailyPerformanceReport(DateTime reportDate)
        //{
        //    SqlParameter[] p =
        //    {
        //        new SqlParameter("@ReportDate", SqlDbType.Date)
        //        {
        //            Value = reportDate.Date
        //        }
        //    };

        //    DataTable dt = DBHelper.ExecuteDataTable(
        //        "sp_GetSMPDailyPerformanceReport",
        //        CommandType.StoredProcedure,
        //        p
        //    );

        //    var m = new SMPDailyPerformanceReportBLL
        //    {
        //        ReportDate = reportDate.Date
        //    };

        //    if (dt == null || dt.Rows.Count == 0)
        //        return m;

        //    DataRow r = dt.Rows[0];

        //    m.NumberOfHeats = I(r, "NumberOfHeats");
        //    m.DRI = D(r, "DRI");
        //    m.Scrap = D(r, "Scrap");
        //    m.LiquidSteel = D(r, "LiquidSteel");
        //    m.CastedWeight = D(r, "CastedWeight");
        //    m.TapToTap = D(r, "TapToTap");
        //    m.Availability = D(r, "Availability");
        //    m.Performance = D(r, "Performance");
        //    m.Yield = D(r, "Yield");
        //    m.QualityYield = D(r, "QualityYield");
        //    m.EAFProductivity = D(r, "EAFProductivity");
        //    m.CCMProductivity = D(r, "CCMProductivity");
        //    m.DRIKgPerTon = D(r, "DRIKgPerTon");
        //    m.ScrapKgPerTon = D(r, "ScrapKgPerTon");
        //    m.FeSiKgPerTon = D(r, "FeSiKgPerTon");
        //    m.FeSiMnKgPerTon = D(r, "FeSiMnKgPerTon");
        //    m.FeMnKgPerTon = D(r, "FeMnKgPerTon");
        //    m.RiceHuskKgPerTon = D(r, "RiceHuskKgPerTon");
        //    m.LimeKgPerTon = D(r, "LimeKgPerTon");
        //    m.DoloLimeKgPerTon = D(r, "DoloLimeKgPerTon");
        //    m.ChargeCoalKgPerTon = D(r, "ChargeCoalKgPerTon");
        //    m.FluorsparKgPerTon = D(r, "FluorsparKgPerTon");
        //    m.CalcinedCarbonKgPerTon = D(r, "CalcinedCarbonKgPerTon");
        //    m.AluminiumKgPerTon = D(r, "AluminiumKgPerTon");
        //    m.PowerKwhPerTon = D(r, "PowerKwhPerTon");
        //    m.LPGNm3PerTon = D(r, "LPGNm3PerTon");
        //    m.OxygenNm3PerTon = D(r, "OxygenNm3PerTon");
        //    m.ArgonNm3PerTon = D(r, "ArgonNm3PerTon");
        //    m.NitrogenNm3PerTon = D(r, "NitrogenNm3PerTon");
        //    m.WaterM3 = D(r, "WaterM3");
        //    m.MechanicalDelay = D(r, "MechanicalDelay");
        //    m.ElectricalDelay = D(r, "ElectricalDelay");
        //    m.OperationDelay = D(r, "OperationDelay");
        //    m.RefractoryDelay = D(r, "RefractoryDelay");
        //    m.UtilityDelay = D(r, "UtilityDelay");
        //    m.CraneDelay = D(r, "CraneDelay");
        //    m.Remarks = S(r, "Remarks");

        //    return m;
        //}

        //private static decimal D(DataRow r, string c)
        //{
        //    decimal x;
        //    return r.Table.Columns.Contains(c) &&
        //           r[c] != DBNull.Value &&
        //           decimal.TryParse(Convert.ToString(r[c]), out x)
        //        ? x : 0M;
        //}

        //private static int I(DataRow r, string c)
        //{
        //    int x;
        //    return r.Table.Columns.Contains(c) &&
        //           r[c] != DBNull.Value &&
        //           int.TryParse(Convert.ToString(r[c]), out x)
        //        ? x : 0;
        //}

        //private static string S(DataRow r, string c)
        //{
        //    return r.Table.Columns.Contains(c) && r[c] != DBNull.Value
        //        ? Convert.ToString(r[c]).Trim()
        //        : "";
        //}

        public SMPDashboardVM GetSMPDashboard(
                    DateTime fromDate,
                    DateTime toDate)
        {
            var model =
                new SMPDashboardVM
                {
                    FromDate =
                        fromDate.Date,

                    ToDate =
                        toDate.Date
                };


            SqlParameter[] parameters =
            {
           new SqlParameter(
               "@FromDate",
               SqlDbType.Date
           )
           {
               Value =
                   fromDate.Date
           },

           new SqlParameter(
               "@ToDate",
               SqlDbType.Date
           )
           {
               Value =
                   toDate.Date
           }
       };


            DataSet ds =
                new DBHelper()
                    .GetDatasetFromSP(
                        "sp_GetSMPDashboardFromDayWiseProduction",
                        parameters
                    );


            if (
                ds == null ||
                ds.Tables.Count == 0
            )
            {
                return model;
            }


            /* =====================================================
               RESULT SET 1 - SUMMARY
               ===================================================== */

            if (
                ds.Tables.Count > 0 &&
                ds.Tables[0] != null &&
                ds.Tables[0].Rows.Count > 0
            )
            {
                DataRow row =
                    ds.Tables[0].Rows[0];


                model.FromDate =
                    GetDate(
                        row,
                        "FromDate",
                        fromDate.Date
                    );

                model.ToDate =
                    GetDate(
                        row,
                        "ToDate",
                        toDate.Date
                    );


                model.HeatCount =
                    GetDecimal(
                        row,
                        "HeatCount"
                    );

                model.BilletOutput =
                    GetDecimal(
                        row,
                        "BilletOutput"
                    );

                model.Yield =
                    GetDecimal(
                        row,
                        "Yield"
                    );

                model.Productivity =
                    GetDecimal(
                        row,
                        "Productivity"
                    );

                model.PowerConsumption =
                    GetDecimal(
                        row,
                        "PowerConsumption"
                    );

                model.TapToTap =
                    GetDecimal(
                        row,
                        "TapToTap"
                    );

                model.PowerOnTime =
                    GetDecimal(
                        row,
                        "PowerOnTime"
                    );

                model.HeatWeight =
                    GetDecimal(
                        row,
                        "HeatWeight"
                    );


                model.Performance =
                    GetDecimal(
                        row,
                        "Performance"
                    );

                model.Availability =
                    GetDecimal(
                        row,
                        "Availability"
                    );

                model.QualityYield =
                    GetDecimal(
                        row,
                        "QualityYield"
                    );


                model.DailyActual =
                    GetDecimal(
                        row,
                        "DailyActual"
                    );

                model.DailyTarget =
                    GetDecimal(
                        row,
                        "DailyTarget"
                    );

                model.PeriodTarget =
                    GetDecimal(
                        row,
                        "PeriodTarget"
                    );

                model.MTDActual =
                    GetDecimal(
                        row,
                        "MTDActual"
                    );

                model.MTDTarget =
                    GetDecimal(
                        row,
                        "MTDTarget"
                    );

                model.YTDActual =
                    GetDecimal(
                        row,
                        "YTDActual"
                    );

                model.YTDTarget =
                    GetDecimal(
                        row,
                        "YTDTarget"
                    );


                /*
                 * Yearly Achievement =
                 * YTD Actual / 700000 * 100
                 */
                model.YearlyTarget =
                    GetDecimal(
                        row,
                        "YearlyTarget"
                    );

                if (model.YearlyTarget <= 0)
                {
                    model.YearlyTarget =
                        700000m;
                }

                model.YearlyAchievement =
                    model.YearlyTarget > 0
                        ? Math.Round(
                            (
                                model.YTDActual /
                                model.YearlyTarget
                            ) * 100,
                            2
                        )
                        : 0;


                /* Raw Material */
                model.FeSi =
                    GetDecimal(row, "FeSi");

                model.SiMn =
                    GetDecimal(row, "SiMn");

                model.Fluorspar =
                    GetDecimal(row, "Fluorspar");

                model.CalcinedCarbon =
                    GetDecimal(row, "CalcinedCarbon");

                model.ChargeCoal =
                    GetDecimal(row, "ChargeCoal");

                model.RiceHusk =
                    GetDecimal(row, "RiceHusk");

                model.Lime =
                    GetDecimal(row, "Lime");

                model.DoloLime =
                    GetDecimal(row, "DoloLime");


                /* Utilities */
                model.LPG =
                    GetDecimal(row, "LPG");

                model.Oxygen =
                    GetDecimal(row, "Oxygen");

                model.Argon =
                    GetDecimal(row, "Argon");

                model.Nitrogen =
                    GetDecimal(row, "Nitrogen");


                /* ================================================
                   CHARGE MIX %
                   ================================================ */

                decimal driCharge =
                    GetDecimal(
                        row,
                        "DRICharge"
                    );

                decimal hbiCharge =
                    GetDecimal(
                        row,
                        "HBICharge"
                    );

                decimal scrapCharge =
                    GetDecimal(
                        row,
                        "ScrapCharge"
                    );

                decimal totalCharge =
                    driCharge
                    +
                    hbiCharge
                    +
                    scrapCharge;


                if (totalCharge > 0)
                {
                    model.DRIShare =
                        Math.Round(
                            (driCharge / totalCharge) * 100,
                            2
                        );

                    model.HBIShare =
                        Math.Round(
                            (hbiCharge / totalCharge) * 100,
                            2
                        );

                    model.ScrapShare =
                        Math.Round(
                            (scrapCharge / totalCharge) * 100,
                            2
                        );
                }


                /* ================================================
                   AVAILABILITY BREAKDOWN

                   Available part is taken directly from the
                   day-wise Availability KPI.

                   Remaining percentage is distributed between
                   delay categories according to delay minutes.
                   ================================================ */

                decimal operationDelay =
                    GetDecimal(
                        row,
                        "OperationDelayMinutes"
                    );

                decimal mechanicalDelay =
                    GetDecimal(
                        row,
                        "MechanicalDelayMinutes"
                    );

                decimal electricalDelay =
                    GetDecimal(
                        row,
                        "ElectricalDelayMinutes"
                    );

                decimal refractoryDelay =
                    GetDecimal(
                        row,
                        "RefractoryDelayMinutes"
                    );

                decimal otherDelay =
                    GetDecimal(
                        row,
                        "OtherDelayMinutes"
                    );


                decimal totalDelay =
                    operationDelay
                    +
                    mechanicalDelay
                    +
                    electricalDelay
                    +
                    refractoryDelay
                    +
                    otherDelay;


                decimal available =
                    model.Availability;

                if (available < 0)
                    available = 0;

                if (available > 100)
                    available = 100;


                model.AvailableShare =
                    Math.Round(
                        available,
                        2
                    );


                decimal unavailableShare =
                    100 - available;


                if (
                    totalDelay > 0 &&
                    unavailableShare > 0
                )
                {
                    model.OperationShare =
                        Math.Round(
                            unavailableShare
                            *
                            operationDelay
                            /
                            totalDelay,
                            2
                        );

                    model.MechanicalShare =
                        Math.Round(
                            unavailableShare
                            *
                            mechanicalDelay
                            /
                            totalDelay,
                            2
                        );

                    model.ElectricalShare =
                        Math.Round(
                            unavailableShare
                            *
                            electricalDelay
                            /
                            totalDelay,
                            2
                        );

                    model.RefractoryShare =
                        Math.Round(
                            unavailableShare
                            *
                            refractoryDelay
                            /
                            totalDelay,
                            2
                        );

                    model.OtherShare =
                        Math.Round(
                            unavailableShare
                            *
                            otherDelay
                            /
                            totalDelay,
                            2
                        );
                }
                else
                {
                    /*
                     * If there is no delay split,
                     * put the non-available balance under Other.
                     */
                    model.OtherShare =
                        Math.Round(
                            unavailableShare,
                            2
                        );
                }
            }


            /* =====================================================
               RESULT SET 2 - TOP 5 DELAYS
               ===================================================== */

            if (
                ds.Tables.Count > 1 &&
                ds.Tables[1] != null &&
                ds.Tables[1].Rows.Count > 0
            )
            {
                model.TopDelays =
                    JArray
                        .Parse(
                            JsonConvert.SerializeObject(
                                ds.Tables[1]
                            )
                        )
                        .ToObject<
                            List<SMPDelayItemBLL>
                        >();
            }


            /* =====================================================
               RESULT SET 3 - DAILY PRODUCTION
               ===================================================== */

            if (
                ds.Tables.Count > 2 &&
                ds.Tables[2] != null &&
                ds.Tables[2].Rows.Count > 0
            )
            {
                model.DailyProduction =
                    JArray
                        .Parse(
                            JsonConvert.SerializeObject(
                                ds.Tables[2]
                            )
                        )
                        .ToObject<
                            List<SMPDailyProductionPointBLL>
                        >();
            }


            ApplyDayWiseRules(model);

            return model;
        }


        /* =========================================================
           SMP DASHBOARD RULES (C#, directly from the tables)

           1. KPI averages (Yield, Productivity, Power, TTT, POT,
              Heat Weight, Performance, Availability, Quality Yield,
              raw material and utility consumption) are averaged
              ONLY over days with production (TotalCastedTon > 0).
              A day with 0 production is not counted.
           2. Plan / target is counted for EVERY day of the period,
              including days with 0 production.
           3. Availability Breakdown comes from SMPDelayDaywise with the
              same formula as the CMD Dashboard SMP Downtime %
              (see ApplyAvailabilityFromDelayDaywise).
           4. Top 5 delays come from SMPDelayDaywise grouped by
              delay description (not by equipment / category).
           ========================================================= */
        private void ApplyDayWiseRules(SMPDashboardVM model)
        {
            DataTable days =
                new DBHelper().GetTableFromQuery(
                    @"SELECT *
                      FROM   dbo.SMPDayWiseProduction
                      WHERE  ISNULL(StatusID, 1) = 1
                             AND [Date] >= @FromDate
                             AND [Date] <  DATEADD(DAY, 1, @ToDate)",
                    new SqlParameter("@FromDate", SqlDbType.Date) { Value = model.FromDate.Date },
                    new SqlParameter("@ToDate", SqlDbType.Date) { Value = model.ToDate.Date });

            if (days == null)
            {
                return;
            }

            List<DataRow> allDays = days.Rows.Cast<DataRow>().ToList();
            List<DataRow> productionDays =
                allDays.Where(r => (Nd(r, "TotalCastedTon") ?? 0m) > 0m).ToList();

            model.TotalDays = allDays.Count;
            model.ProductionDays = productionDays.Count;

            // keep the stored-procedure values for checking
            model.StoredProcedureValues["Yield"] = model.Yield;
            model.StoredProcedureValues["Productivity"] = model.Productivity;
            model.StoredProcedureValues["PowerConsumption"] = model.PowerConsumption;
            model.StoredProcedureValues["TapToTap"] = model.TapToTap;
            model.StoredProcedureValues["PowerOnTime"] = model.PowerOnTime;
            model.StoredProcedureValues["HeatWeight"] = model.HeatWeight;
            model.StoredProcedureValues["Availability"] = model.Availability;
            model.StoredProcedureValues["HeatCount"] = model.HeatCount;
            model.StoredProcedureValues["BilletOutput"] = model.BilletOutput;
            model.StoredProcedureValues["PeriodTarget"] = model.PeriodTarget;
            model.StoredProcedureValues["FeSi"] = model.FeSi;
            model.StoredProcedureValues["LPG"] = model.LPG;

            Func<string, decimal> avgOnProductionDays = column =>
            {
                var values = productionDays
                    .Select(r => Nd(r, column))
                    .Where(v => v.HasValue)
                    .Select(v => v.Value)
                    .ToList();

                return values.Count > 0 ? Math.Round(values.Average(), 2) : 0m;
            };

            Func<IEnumerable<DataRow>, string, decimal> sum = (rows, column) =>
                rows.Sum(r => Nd(r, column) ?? 0m);

            // ---- totals ----
            model.HeatCount = sum(allDays, "NoOfHeats");
            model.BilletOutput = sum(allDays, "TotalCastedTon");

            // plan counted for every day, also when production = 0
            model.PeriodTarget = sum(allDays, "ProductionPlan");

            // ---- averages over production days only ----
            model.Yield = avgOnProductionDays("SMPMaterialYield");
            model.Productivity = avgOnProductionDays("CCMProductivity");
            model.PowerConsumption = avgOnProductionDays("EAFLF");
            model.TapToTap = avgOnProductionDays("NetTapToTap");
            model.PowerOnTime = avgOnProductionDays("PowerOnTime");
            model.HeatWeight = avgOnProductionDays("AverageHeatWeight");
            model.Performance = avgOnProductionDays("PerformanceRate");
            model.Availability = avgOnProductionDays("Availability");
            model.QualityYield = avgOnProductionDays("QualityYield");

            model.FeSi = avgOnProductionDays("FeSi");
            model.SiMn = avgOnProductionDays("SiMn");
            model.Fluorspar = avgOnProductionDays("Flourspar");
            model.CalcinedCarbon = avgOnProductionDays("CalcinedCarbon");
            model.ChargeCoal = avgOnProductionDays("ChargeCoal");
            model.RiceHusk = avgOnProductionDays("RiceHusk");
            model.Lime = avgOnProductionDays("Lime");
            model.DoloLime = avgOnProductionDays("DoloLime");

            model.LPG = avgOnProductionDays("LPG");
            model.Oxygen = avgOnProductionDays("O2");
            model.Argon = avgOnProductionDays("Argon");
            model.Nitrogen = avgOnProductionDays("N2");

            // ---- availability breakdown: SMPDelayDaywise, same rule as CMD ----
            var productionDates = new HashSet<DateTime>(
                productionDays
                    .Where(r => r["Date"] != DBNull.Value)
                    .Select(r => Convert.ToDateTime(r["Date"]).Date));

            ApplyAvailabilityFromDelayDaywise(model, productionDates);

            // ---- top 5 delays by delay description (SMPDelayDaywise) ----
            DataTable top =
                new DBHelper().GetTableFromQuery(
                    @"SELECT TOP 5
                             D.DelayName,
                             SUM(D.Minutes) AS Minutes,
                             MAX(D.Agency)  AS Area
                      FROM
                      (
                          SELECT COALESCE(NULLIF(LTRIM(RTRIM(S.DelayDescription1)), N''),
                                          NULLIF(LTRIM(RTRIM(S.DelayDescription)), N''),
                                          N'(No description)') AS DelayName,
                                 CAST(ISNULL(S.TotalMinutes, 0) AS DECIMAL(18, 2)) AS Minutes,
                                 ISNULL(S.Agency, N'') AS Agency
                          FROM   dbo.SMPDelayDaywise S
                          WHERE  ISNULL(S.StatusID, 1) = 1
                                 AND S.ProductionDate >= @FromDate
                                 AND S.ProductionDate <  DATEADD(DAY, 1, @ToDate)
                      ) D
                      GROUP BY D.DelayName
                      ORDER BY SUM(D.Minutes) DESC",
                    new SqlParameter("@FromDate", SqlDbType.Date) { Value = model.FromDate.Date },
                    new SqlParameter("@ToDate", SqlDbType.Date) { Value = model.ToDate.Date });

            if (top != null)
            {
                model.TopDelays = top.Rows.Cast<DataRow>()
                    .Select(r => new SMPDelayItemBLL
                    {
                        DelayName = Convert.ToString(r["DelayName"]),
                        Minutes = Nd(r, "Minutes") ?? 0m,
                        Area = Convert.ToString(r["Area"])
                    })
                    .ToList();
            }
        }

        /* =========================================================
           AVAILABILITY BREAKDOWN (SMP Dashboard)
             Available = SMPDayWiseProduction.Availability
             100 - Available is split over Operation / Mechanical /
             Electrical / Refractory / Other by SMPDelayDaywise minutes
             (production days only, scheduled delays left out).
           The CMD Dashboard uses its own formula (min / 1440).
           ========================================================= */
        private void ApplyAvailabilityFromDelayDaywise(SMPDashboardVM model, HashSet<DateTime> productionDates)
        {
            DateTime fromDate = model.FromDate.Date;
            DateTime toDate = model.ToDate.Date;
            if (fromDate > toDate) { DateTime tmp = fromDate; fromDate = toDate; toDate = tmp; }

            DataTable rows =
                new DBHelper().GetTableFromQuery(
                    @"SELECT CAST(S.ProductionDate AS DATE) AS DelayDay,
                             ISNULL(S.Agency, N'')     AS Agency,
                             ISNULL(S.AgencyCode, N'') AS AgencyCode,
                             ISNULL(A.DelayType, N'')  AS DelayType,
                             SUM(CAST(ISNULL(S.TotalMinutes, 0) AS DECIMAL(18, 4))) AS Minutes
                      FROM   dbo.SMPDelayDaywise S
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
                      WHERE  ISNULL(S.StatusID, 1) = 1
                             AND S.ProductionDate >= @FromDate
                             AND S.ProductionDate <  DATEADD(DAY, 1, @ToDate)
                      GROUP BY CAST(S.ProductionDate AS DATE), ISNULL(S.Agency, N''), ISNULL(S.AgencyCode, N''), ISNULL(A.DelayType, N'')",
                    new SqlParameter("@FromDate", SqlDbType.Date) { Value = fromDate },
                    new SqlParameter("@ToDate", SqlDbType.Date) { Value = toDate });

            if (rows == null)
            {
                return;
            }

            decimal operation = 0m, mechanical = 0m, electrical = 0m, refractory = 0m, scheduled = 0m;
            var other = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

            // Same rule as CMD: production days only; if the period has
            // no production day at all, calendar days are used.
            bool useAllDays = productionDates == null || productionDates.Count == 0;

            foreach (DataRow r in rows.Rows)
            {
                if (!useAllDays && !productionDates.Contains(Convert.ToDateTime(r["DelayDay"]).Date))
                {
                    continue;
                }

                string agencyName = Convert.ToString(r["Agency"]).Trim();
                string agency = agencyName.ToUpperInvariant();
                string code = Convert.ToString(r["AgencyCode"]).Trim().ToUpperInvariant();
                string delayType = new string(Convert.ToString(r["DelayType"]).Where(char.IsLetter).ToArray()).ToUpperInvariant();
                decimal minutes = Nd(r, "Minutes") ?? 0m;

                bool isScheduled = !delayType.Contains("UNSCHEDULED") &&
                                   (delayType.Contains("SCHEDULED") || delayType.Contains("PLANNED"));

                bool isFourAgencies =
                    agency.Contains("MECHAN") || agency.Contains("ELECTR") ||
                    agency.Contains("CRANE") || agency.Contains("UTILIT");

                if (isScheduled)
                {
                    // same base as CMD: only scheduled minutes of the 4 agencies
                    if (isFourAgencies) scheduled += minutes;
                }
                else if (agency.Contains("MECHAN") || code == "MM")
                {
                    mechanical += minutes;
                }
                else if (agency.Contains("ELECTR") || code == "EM")
                {
                    electrical += minutes;
                }
                else if (agency.Contains("REFRACT") || code == "RF")
                {
                    refractory += minutes;
                }
                else if (agency.Contains("OPERAT") || agency.Contains("PRODUC") || code == "O")
                {
                    operation += minutes;
                }
                else
                {
                    string key = agencyName.Length > 0 ? agencyName : "Not specified";
                    decimal current;
                    other.TryGetValue(key, out current);
                    other[key] = current + minutes;
                }
            }

            // SMP Dashboard rule (different from CMD on purpose):
            //   Available   = SMPDayWiseProduction.Availability (avg of production days)
            //   Unavailable = 100 - Available, split over the delay categories
            //                 by their SMPDelayDaywise minutes.
            decimal availablePct = Math.Max(0m, Math.Min(100m, model.Availability));
            decimal unavailablePct = 100m - availablePct;
            decimal totalDelay = operation + mechanical + electrical + refractory + other.Values.Sum();

            Func<decimal, decimal> pct = mins =>
                totalDelay > 0m ? Math.Round(unavailablePct * mins / totalDelay, 2) : 0m;

            model.OperationDelayMinutes = operation;
            model.MechanicalDelayMinutes = mechanical;
            model.ElectricalDelayMinutes = electrical;
            model.RefractoryDelayMinutes = refractory;
            model.OtherDelayMinutes = other.Values.Sum();
            model.OtherDelayDetails = other
                .Where(x => x.Value > 0m)
                .OrderByDescending(x => x.Value)
                .Select(x => new SMPDelayItemBLL { DelayName = x.Key, Minutes = x.Value })
                .ToList();

            model.OperationShare = pct(operation);
            model.MechanicalShare = pct(mechanical);
            model.ElectricalShare = pct(electrical);
            model.RefractoryShare = pct(refractory);
            model.OtherShare = pct(model.OtherDelayMinutes);

            model.AvailableShare = Math.Round(availablePct, 2);

            // no delay rows but availability below 100: keep the gap visible as Other
            if (totalDelay <= 0m && unavailablePct > 0m && model.ProductionDays > 0)
            {
                model.OtherShare = Math.Round(unavailablePct, 2);
            }
        }

        private static decimal? Nd(DataRow row, string column)
        {
            if (row == null || !row.Table.Columns.Contains(column) || row[column] == DBNull.Value)
                return null;

            decimal value;
            return decimal.TryParse(Convert.ToString(row[column]), out value) ? value : (decimal?)null;
        }


        private decimal GetDecimal(
            DataRow row,
            string columnName)
        {
            if (
                row == null ||
                row.Table == null ||
                !row.Table.Columns.Contains(columnName) ||
                row[columnName] == DBNull.Value
            )
            {
                return 0;
            }

            decimal value;

            if (
                decimal.TryParse(
                    Convert.ToString(
                        row[columnName]
                    ),
                    out value
                )
            )
            {
                return value;
            }

            return 0;
        }


        private DateTime GetDate(
            DataRow row,
            string columnName,
            DateTime defaultValue)
        {
            if (
                row == null ||
                row.Table == null ||
                !row.Table.Columns.Contains(columnName) ||
                row[columnName] == DBNull.Value
            )
            {
                return defaultValue;
            }

            DateTime value;

            if (
                DateTime.TryParse(
                    Convert.ToString(
                        row[columnName]
                    ),
                    out value
                )
            )
            {
                return value;
            }

            return defaultValue;
        }




        /* ============================================================
           HELPERS
           ============================================================ */

        private int GetInt(
            DataRow row,
            string columnName)
        {
            if (
                row == null ||
                !row.Table.Columns.Contains(
                    columnName
                ) ||
                row[columnName] == DBNull.Value ||
                row[columnName] == null
            )
            {
                return 0;
            }


            int value;

            if (
                int.TryParse(
                    Convert.ToString(
                        row[columnName]
                    ),
                    out value
                )
            )
            {
                return value;
            }


            return 0;
        }



        private string GetString(
            DataRow row,
            string columnName)
        {
            if (
                row == null ||
                !row.Table.Columns.Contains(
                    columnName
                ) ||
                row[columnName] == DBNull.Value ||
                row[columnName] == null
            )
            {
                return "";
            }


            return Convert.ToString(
                row[columnName]
            );
        }



        private DateTime GetDateTime(
            DataRow row,
            string columnName,
            DateTime defaultValue)
        {
            if (
                row == null ||
                !row.Table.Columns.Contains(
                    columnName
                ) ||
                row[columnName] == DBNull.Value ||
                row[columnName] == null
            )
            {
                return defaultValue;
            }


            DateTime value;

            if (
                DateTime.TryParse(
                    Convert.ToString(
                        row[columnName]
                    ),
                    out value
                )
            )
            {
                return value;
            }


            return defaultValue;
        }



        private static decimal D(DataRow r, string c)
        {
            decimal x;
            return r.Table.Columns.Contains(c) &&
                   r[c] != DBNull.Value &&
                   decimal.TryParse(Convert.ToString(r[c]), out x)
                ? x : 0M;
        }

        private static int I(DataRow r, string c)
        {
            int x;
            return r.Table.Columns.Contains(c) &&
                   r[c] != DBNull.Value &&
                   int.TryParse(Convert.ToString(r[c]), out x)
                ? x : 0;
        }

        private static string S(DataRow r, string c)
        {
            return r.Table.Columns.Contains(c) && r[c] != DBNull.Value
                ? Convert.ToString(r[c]).Trim()
                : "";
        }

        private static DateTime DT(DataRow r, string c)
        {
            DateTime x;

            return r.Table.Columns.Contains(c) &&
                   r[c] != DBNull.Value &&
                   DateTime.TryParse(Convert.ToString(r[c]), out x)
                ? x
                : DateTime.MinValue;
        }
    }
}