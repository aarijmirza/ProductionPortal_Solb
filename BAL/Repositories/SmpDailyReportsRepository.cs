using WebAPICode.Helpers;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;

namespace BAL.Repositories
{
    /* =========================================================
       SMP REPORTS LIST - Daily Performance + Daily Integrated
       Read only. Uses the same tables and rules as the SMP
       Dashboard:
         - SMPDayWiseProduction (StatusID 1) for the daily KPIs
           totals summed, KPIs averaged on production days only
         - ElectricArcFurnace + CCM (+ CCM billet report) per heat
       ========================================================= */

    public class SmpDailyPerformanceVM
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public bool Download { get; set; }
        public int TotalDays { get; set; }
        public int ProductionDays { get; set; }
        public bool HasData { get { return TotalDays > 0; } }

        // totals
        public decimal Heats { get; set; }
        public decimal DriTon { get; set; }
        public decimal ScrapTon { get; set; }
        public decimal LiquidSteelTon { get; set; }
        public decimal CastedTon { get; set; }

        // averages on production days
        public decimal TapToTap { get; set; }
        public decimal Availability { get; set; }
        public decimal Performance { get; set; }
        public decimal Yield { get; set; }
        public decimal QualityYield { get; set; }
        public decimal EafProductivity { get; set; }
        public decimal CcmProductivity { get; set; }

        // kg / ton
        public decimal DriKgT { get; set; }
        public decimal ScrapKgT { get; set; }
        public decimal FeSi { get; set; }
        public decimal SiMn { get; set; }
        public decimal FeMn { get; set; }
        public decimal RiceHusk { get; set; }
        public decimal Lime { get; set; }
        public decimal DoloLime { get; set; }
        public decimal ChargeCoal { get; set; }
        public decimal Fluorspar { get; set; }
        public decimal CalcinedCarbon { get; set; }
        public decimal Aluminium { get; set; }

        // utilities
        public decimal Power { get; set; }
        public decimal LPG { get; set; }
        public decimal Oxygen { get; set; }
        public decimal Argon { get; set; }
        public decimal Nitrogen { get; set; }
        public decimal Water { get; set; }

        // delay minutes (total of the period)
        public decimal MechanicalDelay { get; set; }
        public decimal ElectricalDelay { get; set; }
        public decimal OperationDelay { get; set; }
        public decimal RefractoryDelay { get; set; }
        public decimal UtilityDelay { get; set; }
        public decimal CraneDelay { get; set; }
    }

    public class SmpIntegratedRowVM
    {
        public DateTime? Date { get; set; }
        public string Shift { get; set; }
        public string HeatNo { get; set; }
        public string Grade { get; set; }
        public decimal? TotalCharge { get; set; }
        public decimal? PowerOn { get; set; }
        public decimal? TapToTap { get; set; }
        public decimal? TurnAround { get; set; }
        public decimal? TappingWeight { get; set; }
        public decimal? EafYield { get; set; }
        public decimal? TotalDelay { get; set; }
        public decimal? EafProductivity { get; set; }
        public decimal? CastingTime { get; set; }
        public int? RunningStrands { get; set; }
        public decimal? CcmProductivity { get; set; }
        public decimal? PrimeBillet { get; set; }
        public decimal? ShortBillet { get; set; }
        public decimal? TotalCasted { get; set; }
        public decimal? CcmYield { get; set; }
        public decimal? SmpYield { get; set; }
        public bool HasEaf { get; set; }
        public bool HasCcm { get; set; }

        /* a CCM entry that does not look like tons (e.g. 21039 for one heat) */
        public bool CcmCheck { get; set; }
    }

    public class SmpIntegratedReportVM
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public bool Download { get; set; }
        public List<SmpIntegratedRowVM> Rows { get; set; } = new List<SmpIntegratedRowVM>();
        public int EafHeats { get { return Rows.Count(r => r.HasEaf); } }
        public int CcmHeats { get { return Rows.Count(r => r.HasCcm); } }
        public int CcmCheckHeats { get { return Rows.Count(r => r.CcmCheck); } }
    }

    /* ===== SMP COMBINED SUMMARY (Scrapyard / EAF / LF / CCM) ===== */
    public class SmpSummaryLine
    {
        public string Group { get; set; }
        public string Parameter { get; set; }
        public string Unit { get; set; }
        public decimal? Total { get; set; }
        public decimal? PerHeat { get; set; }
        public decimal? PerTon { get; set; }
        public string PerTonUnit { get; set; }
        public bool AverageOnly { get; set; }
        public int Digits { get; set; }
    }

    public class SmpSummaryKpi
    {
        public string Label { get; set; }
        public string Value { get; set; }
        public string Unit { get; set; }
    }

    public class SmpSummarySection
    {
        public string Code { get; set; }
        public string Title { get; set; }
        public string TonBasis { get; set; }
        public int Heats { get; set; }
        public int Rows { get; set; }
        public List<SmpSummaryKpi> Kpis { get; set; } = new List<SmpSummaryKpi>();
        public List<SmpSummaryLine> Lines { get; set; } = new List<SmpSummaryLine>();
        public List<string> Notes { get; set; } = new List<string>();
        public bool HasData { get { return Rows > 0; } }
    }

    public class SmpCombinedSummaryVM
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public bool Download { get; set; }
        public List<SmpSummarySection> Sections { get; set; } = new List<SmpSummarySection>();
    }

    public class SmpDailyReportsRepository
    {
        /* =====================================================
           DAILY PERFORMANCE REPORT
           ===================================================== */
        public SmpDailyPerformanceVM GetDailyPerformance(DateTime fromDate, DateTime toDate)
        {
            var model = new SmpDailyPerformanceVM { FromDate = fromDate.Date, ToDate = toDate.Date };

            DataTable days =
                new DBHelper().GetTableFromQuery(
                    @"SELECT *
                      FROM   dbo.SMPDayWiseProduction
                      WHERE  ISNULL(StatusID, 1) = 1
                             AND [Date] >= @FromDate
                             AND [Date] <  DATEADD(DAY, 1, @ToDate)",
                    new SqlParameter("@FromDate", SqlDbType.Date) { Value = fromDate.Date },
                    new SqlParameter("@ToDate", SqlDbType.Date) { Value = toDate.Date });

            if (days == null || days.Rows.Count == 0)
            {
                return model;
            }

            List<DataRow> all = days.Rows.Cast<DataRow>().ToList();
            List<DataRow> prod = all.Where(r => (Nd(r, "TotalCastedTon") ?? 0m) > 0m).ToList();

            model.TotalDays = all.Count;
            model.ProductionDays = prod.Count;

            Func<string, decimal> sum = c => all.Sum(r => Nd(r, c) ?? 0m);
            Func<string, decimal> avg = c =>
            {
                var v = prod.Select(r => Nd(r, c)).Where(x => x.HasValue).Select(x => x.Value).ToList();
                return v.Count > 0 ? Math.Round(v.Average(), 2) : 0m;
            };

            // ---- totals ----
            model.Heats = sum("NoOfHeats");
            model.DriTon = sum("DRI_OLD_DRI") + sum("HBI");
            model.ScrapTon = sum("ScrapCharge");
            model.LiquidSteelTon = sum("TLSTon");
            model.CastedTon = sum("TotalCastedTon");

            // ---- KPIs (production days only, same as SMP Dashboard) ----
            model.TapToTap = avg("NetTapToTap");
            model.Availability = avg("Availability");
            model.Performance = avg("PerformanceRate");
            model.Yield = avg("SMPMaterialYield");
            model.QualityYield = avg("QualityYield");
            model.CcmProductivity = avg("CCMProductivity");

            // EAF productivity (TPH) = liquid steel / (heats x tap to tap)
            decimal heatMinutes = prod.Sum(r => (Nd(r, "NoOfHeats") ?? 0m) * (Nd(r, "NetTapToTap") ?? 0m));
            decimal prodTls = prod.Sum(r => Nd(r, "TLSTon") ?? 0m);
            model.EafProductivity = heatMinutes > 0 ? Math.Round(prodTls * 60m / heatMinutes, 2) : 0m;

            // ---- kg / ton ----
            model.DriKgT = avg("DRI_HBI");
            model.ScrapKgT = avg("ScrapConsumption");
            model.FeSi = avg("FeSi");
            model.SiMn = avg("SiMn");
            model.RiceHusk = avg("RiceHusk");
            model.Lime = avg("Lime");
            model.DoloLime = avg("DoloLime");
            model.ChargeCoal = avg("ChargeCoal");
            model.Fluorspar = avg("Flourspar");
            model.CalcinedCarbon = avg("CalcinedCarbon");

            // FeMn / Aluminium / Water: no column in SMPDayWiseProduction -> 0

            // ---- utilities ----
            model.Power = avg("EAFLF");
            model.LPG = avg("LPG");
            model.Oxygen = avg("O2");
            model.Argon = avg("Argon");
            model.Nitrogen = avg("N2");

            // ---- delays (minutes) ----
            model.MechanicalDelay = sum("MechanicalDelayMM");
            model.ElectricalDelay = sum("ElectricalDelayEM");
            model.OperationDelay = sum("OperationDelayO");
            model.RefractoryDelay = sum("RefractoryDelayRF");
            model.UtilityDelay = sum("UtilityDelayU");
            model.CraneDelay = sum("CranesDelayCR");

            return model;
        }

        /* =====================================================
           DAILY INTEGRATED REPORT (one row per heat)
           EAF heat + CCM casting of the same heat number
           ===================================================== */
        public SmpIntegratedReportVM GetIntegratedReport(DateTime fromDate, DateTime toDate)
        {
            var model = new SmpIntegratedReportVM { FromDate = fromDate.Date, ToDate = toDate.Date };

            var from = new SqlParameter("@FromDate", SqlDbType.Date) { Value = fromDate.Date };
            var to = new SqlParameter("@ToDate", SqlDbType.Date) { Value = toDate.Date };

            DataTable eaf =
                new DBHelper().GetTableFromQuery(
                    @"SELECT E.EAFID, E.[Date], E.Shift, LTRIM(RTRIM(E.HeatNo)) AS HeatNo, E.Grade,
                             E.TotalChargeWeight, E.PowerOn, E.TaptoTap, E.TAT,
                             E.TotalTappingWeight, E.Yeild, E.TotalDelay
                      FROM   dbo.ElectricArcFurnace E
                      WHERE  ISNULL(E.StatusID, 1) = 1
                             AND E.[Date] >= @FromDate
                             AND E.[Date] <  DATEADD(DAY, 1, @ToDate)
                      ORDER BY E.[Date], E.HeatNo, E.EAFID",
                    from, to);

            DataTable ccm =
                new DBHelper().GetTableFromQuery(
                    @"SELECT C.ID, C.[Date], C.Shift, LTRIM(RTRIM(C.HeatNo)) AS HeatNo, C.Grade,
                             C.CastingTime, C.Strand1, C.Strand2, C.Strand3, C.Strand4, C.Strand5,
                             C.Productivitytonhr, C.BilletTotalWeight, C.Yeild,
                             B.PrimeBilletWeight, B.ShortBilletWeight
                      FROM   dbo.CCM C
                      OUTER APPLY
                      (
                          SELECT SUM(D.PrimeBilletWeight) AS PrimeBilletWeight,
                                 SUM(D.ShortBilletWeight) AS ShortBilletWeight
                          FROM   dbo.CCMDailyProductionReportDetail D
                          WHERE  ISNULL(D.StatusID, 1) = 1
                                 AND LTRIM(RTRIM(D.HeatNo)) = LTRIM(RTRIM(C.HeatNo))
                      ) B
                      WHERE  ISNULL(C.StatusID, 1) = 1
                             AND C.HeatNo IN
                             (
                                 SELECT C2.HeatNo FROM dbo.CCM C2
                                 WHERE  ISNULL(C2.StatusID, 1) = 1
                                        AND C2.[Date] >= @FromDate
                                        AND C2.[Date] <  DATEADD(DAY, 1, @ToDate)
                                 UNION
                                 SELECT E.HeatNo FROM dbo.ElectricArcFurnace E
                                 WHERE  ISNULL(E.StatusID, 1) = 1
                                        AND E.[Date] >= @FromDate
                                        AND E.[Date] <  DATEADD(DAY, 1, @ToDate)
                             )
                      ORDER BY C.ID",
                    new SqlParameter("@FromDate", SqlDbType.Date) { Value = fromDate.Date },
                    new SqlParameter("@ToDate", SqlDbType.Date) { Value = toDate.Date });

            // latest CCM entry per heat
            var ccmByHeat = new Dictionary<string, DataRow>(StringComparer.OrdinalIgnoreCase);
            if (ccm != null)
            {
                foreach (DataRow r in ccm.Rows)
                {
                    string heat = Convert.ToString(r["HeatNo"]);
                    if (!string.IsNullOrWhiteSpace(heat)) ccmByHeat[heat] = r;
                }
            }

            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (eaf != null)
            {
                foreach (DataRow e in eaf.Rows)
                {
                    string heat = Convert.ToString(e["HeatNo"]);
                    var row = new SmpIntegratedRowVM
                    {
                        HasEaf = true,
                        Date = Dt(e, "Date"),
                        Shift = Convert.ToString(e["Shift"]),
                        HeatNo = heat,
                        Grade = Convert.ToString(e["Grade"]),
                        TotalCharge = Nd(e, "TotalChargeWeight"),
                        PowerOn = Nd(e, "PowerOn"),
                        TapToTap = Nd(e, "TaptoTap"),
                        TurnAround = Nd(e, "TAT"),
                        TappingWeight = Nd(e, "TotalTappingWeight"),
                        EafYield = Nd(e, "Yeild"),
                        TotalDelay = Nd(e, "TotalDelay")
                    };

                    if ((row.TappingWeight ?? 0m) > 0m && (row.TapToTap ?? 0m) > 0m)
                        row.EafProductivity = Math.Round(row.TappingWeight.Value * 60m / row.TapToTap.Value, 2);

                    DataRow c;
                    if (!string.IsNullOrWhiteSpace(heat) && !used.Contains(heat) && ccmByHeat.TryGetValue(heat, out c))
                    {
                        ApplyCcm(row, c);
                        used.Add(heat);
                    }

                    FinishRow(row);
                    model.Rows.Add(row);
                }
            }

            // CCM heats of the period without an EAF entry
            if (ccm != null)
            {
                foreach (var pair in ccmByHeat)
                {
                    if (used.Contains(pair.Key)) continue;
                    DataRow c = pair.Value;
                    DateTime? d = Dt(c, "Date");
                    if (!d.HasValue || d.Value.Date < fromDate.Date || d.Value.Date > toDate.Date) continue;

                    var row = new SmpIntegratedRowVM
                    {
                        Date = d,
                        Shift = Convert.ToString(c["Shift"]),
                        HeatNo = pair.Key,
                        Grade = Convert.ToString(c["Grade"])
                    };
                    ApplyCcm(row, c);
                    FinishRow(row);
                    model.Rows.Add(row);
                }
            }

            model.Rows = model.Rows
                .OrderBy(r => r.Date ?? DateTime.MaxValue)
                .ThenBy(r => r.HeatNo, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return model;
        }

        /* =====================================================
           COMBINED SUMMARY: Scrapyard, EAF, LF, CCM
           Same rows as the heat summary reports
           (StatusID 3 = deleted is left out).
           ===================================================== */
        public SmpCombinedSummaryVM GetCombinedSummary(DateTime fromDate, DateTime toDate)
        {
            var model = new SmpCombinedSummaryVM { FromDate = fromDate.Date, ToDate = toDate.Date };

            Func<string, List<DataRow>> load = table =>
            {
                DataTable dt = new DBHelper().GetTableFromQuery(
                    "SELECT * FROM dbo." + table +
                    " WHERE ISNULL(StatusID, 1) <> 3 AND [Date] >= @FromDate AND [Date] < DATEADD(DAY, 1, @ToDate)",
                    new SqlParameter("@FromDate", SqlDbType.Date) { Value = fromDate.Date },
                    new SqlParameter("@ToDate", SqlDbType.Date) { Value = toDate.Date });
                return dt == null ? new List<DataRow>() : dt.Rows.Cast<DataRow>().ToList();
            };

            model.Sections.Add(BuildScrapyard(load("Scrapyard")));
            model.Sections.Add(BuildEaf(load("ElectricArcFurnace")));
            model.Sections.Add(BuildLf(load("LaddleFurnace")));
            model.Sections.Add(BuildCcm(load("CCM")));

            return model;
        }

        private static int HeatCount(List<DataRow> rows)
        {
            var heats = rows
                .Select(r => r.Table.Columns.Contains("HeatNo") ? Convert.ToString(r["HeatNo"]).Trim() : "")
                .Where(h => h.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();
            return heats > 0 ? heats : rows.Count;
        }

        private static decimal SumOf(List<DataRow> rows, string column)
        {
            return rows.Sum(r => Nd(r, column) ?? 0m);
        }

        private static decimal? AvgOf(List<DataRow> rows, string column)
        {
            var v = rows.Select(r => Nd(r, column)).Where(x => x.HasValue && x.Value != 0m).Select(x => x.Value).ToList();
            return v.Count > 0 ? v.Average() : (decimal?)null;
        }

        /* total + per heat + per ton (kg/t for t and kg, unit/t for the rest) */
        private static void AddSum(SmpSummarySection s, List<DataRow> rows, string group, string parameter, string column, string unit, decimal tons, int digits = 0, bool perTon = true)
        {
            if (rows.Count == 0 || !rows[0].Table.Columns.Contains(column)) return;

            decimal total = SumOf(rows, column);
            var line = new SmpSummaryLine
            {
                Group = group,
                Parameter = parameter,
                Unit = unit,
                Total = total,
                PerHeat = s.Heats > 0 ? total / s.Heats : (decimal?)null,
                Digits = digits
            };

            if (perTon && tons > 0)
            {
                if (unit == "t") { line.PerTon = total * 1000m / tons; line.PerTonUnit = "kg/t"; }
                else if (unit == "kg") { line.PerTon = total / tons; line.PerTonUnit = "kg/t"; }
                else if (unit != "pcs") { line.PerTon = total / tons; line.PerTonUnit = unit + "/t"; }
            }

            s.Lines.Add(line);
            CheckEntries(s, rows, parameter, column);
        }

        private static void AddAvg(SmpSummarySection s, List<DataRow> rows, string group, string parameter, string column, string unit, int digits = 1)
        {
            if (rows.Count == 0 || !rows[0].Table.Columns.Contains(column)) return;
            s.Lines.Add(new SmpSummaryLine
            {
                Group = group,
                Parameter = parameter,
                Unit = unit,
                PerHeat = AvgOf(rows, column),
                AverageOnly = true,
                Digits = digits
            });
        }

        /* a value 10x bigger than the usual heat is most likely a wrong unit */
        private static void CheckEntries(SmpSummarySection s, List<DataRow> rows, string parameter, string column)
        {
            // a consumption can never be minus
            var negative = rows
                .Where(r => (Nd(r, column) ?? 0m) < 0m)
                .Select(r => (r.Table.Columns.Contains("HeatNo") ? Convert.ToString(r["HeatNo"]).Trim() : "?") +
                             " (" + Math.Round(Nd(r, column) ?? 0m, 2).ToString("#,##0.##", System.Globalization.CultureInfo.InvariantCulture) + ")")
                .ToList();
            if (negative.Count > 0)
                s.Notes.Add("Minus value - " + parameter + ": " + string.Join(", ", negative));

            var values = rows.Select(r => Nd(r, column) ?? 0m).Where(v => v > 0m).OrderBy(v => v).ToList();
            if (values.Count < 3) return;

            decimal median = values[values.Count / 2];
            if (median <= 0m) return;

            var bad = rows
                .Where(r => (Nd(r, column) ?? 0m) > median * 10m)
                .Select(r => (r.Table.Columns.Contains("HeatNo") ? Convert.ToString(r["HeatNo"]).Trim() : "?") +
                             " (" + Math.Round(Nd(r, column) ?? 0m, 2).ToString("#,##0.##", System.Globalization.CultureInfo.InvariantCulture) + ")")
                .ToList();

            if (bad.Count > 0)
                s.Notes.Add("Check entry - " + parameter + ": " + string.Join(", ", bad) +
                            " (usual heat about " + Math.Round(median, 2).ToString("#,##0.##", System.Globalization.CultureInfo.InvariantCulture) + ")");
        }

        private static string Fmt(decimal? v, int digits)
        {
            if (!v.HasValue) return "-";
            return Math.Round(v.Value, digits).ToString(digits > 0 ? "#,##0." + new string('0', digits) : "#,##0", System.Globalization.CultureInfo.InvariantCulture);
        }

        private SmpSummarySection BuildScrapyard(List<DataRow> rows)
        {
            var s = new SmpSummarySection { Code = "SCRAP", Title = "SCRAPYARD", Rows = rows.Count, Heats = HeatCount(rows), TonBasis = "" };
            if (rows.Count == 0) return s;

            var items = new[]
            {
                new[] { "Light Scrap", "LightScrap" }, new[] { "HMS", "HMS" }, new[] { "Return Metal", "ReturnMetal" },
                new[] { "Return Bar", "ReturnBar" }, new[] { "Metal Skull", "MetalSkull" }, new[] { "DRI", "DRI" },
                new[] { "Coal", "Coal" }, new[] { "Lime", "Lime" }, new[] { "Dololime", "Dololime" }
            };

            decimal metallic = 0m;
            foreach (var i in items)
            {
                AddSum(s, rows, i[1] == "Coal" || i[1] == "Lime" || i[1] == "Dololime" ? "Additives" : "Metallic Charge", i[0], i[1], "", 0m, 2, false);
                if (i[1] != "Coal" && i[1] != "Lime" && i[1] != "Dololime") metallic += SumOf(rows, i[1]);
            }

            int buckets = rows.Count;
            s.Kpis.Add(new SmpSummaryKpi { Label = "Heats", Value = Fmt(s.Heats, 0) });
            s.Kpis.Add(new SmpSummaryKpi { Label = "Buckets", Value = Fmt(buckets, 0) });
            s.Kpis.Add(new SmpSummaryKpi { Label = "Metallic Charge", Value = Fmt(metallic, 2) });
            s.Kpis.Add(new SmpSummaryKpi { Label = "Buckets / Heat", Value = Fmt(s.Heats > 0 ? (decimal)buckets / s.Heats : 0m, 1) });
            return s;
        }

        private SmpSummarySection BuildEaf(List<DataRow> rows)
        {
            var s = new SmpSummarySection { Code = "EAF", Title = "ELECTRIC ARC FURNACE [EAF]", Rows = rows.Count, Heats = HeatCount(rows), TonBasis = "per t tapped" };
            if (rows.Count == 0) return s;

            decimal tapped = SumOf(rows, "TotalTappingWeight");
            decimal charge = SumOf(rows, "TotalChargeWeight");
            decimal t2tMin = rows.Sum(r => Nd(r, "TaptoTap") ?? 0m);

            s.Kpis.Add(new SmpSummaryKpi { Label = "Heats", Value = Fmt(s.Heats, 0) });
            s.Kpis.Add(new SmpSummaryKpi { Label = "Total Charge", Value = Fmt(charge, 1), Unit = "t" });
            s.Kpis.Add(new SmpSummaryKpi { Label = "Tapping Weight", Value = Fmt(tapped, 1), Unit = "t" });
            s.Kpis.Add(new SmpSummaryKpi { Label = "Yield", Value = Fmt(charge > 0 ? tapped / charge * 100m : (decimal?)null, 1), Unit = "%" });
            s.Kpis.Add(new SmpSummaryKpi { Label = "Productivity", Value = Fmt(t2tMin > 0 ? tapped * 60m / t2tMin : (decimal?)null, 1), Unit = "TPH" });
            s.Kpis.Add(new SmpSummaryKpi { Label = "Energy", Value = Fmt(tapped > 0 ? SumOf(rows, "EnergyKWH") / tapped : (decimal?)null, 0), Unit = "kWh/t" });

            AddSum(s, rows, "Metallic Charge", "Scrap", "Scrap", "t", tapped, 1);
            AddSum(s, rows, "Metallic Charge", "DRI", "DRI", "t", tapped, 1);
            AddSum(s, rows, "Metallic Charge", "Old HBI / DRI", "OldHBIDRI", "t", tapped, 1);
            AddSum(s, rows, "Metallic Charge", "HBI", "HBI", "t", tapped, 1);
            AddSum(s, rows, "Metallic Charge", "Pig / PB", "PB", "t", tapped, 1);
            AddSum(s, rows, "Metallic Charge", "Total Charge", "TotalChargeWeight", "t", tapped, 1);
            AddSum(s, rows, "Production", "Tapping Weight", "TotalTappingWeight", "t", 0m, 1, false);
            AddAvg(s, rows, "Production", "Yield", "Yeild", "%");
            AddAvg(s, rows, "Production", "Power On Time", "PowerOn", "min");
            AddAvg(s, rows, "Production", "Tap to Tap", "TaptoTap", "min");
            AddAvg(s, rows, "Production", "Turn Around Time", "TAT", "min");
            AddSum(s, rows, "Production", "Total Delay", "TotalDelay", "min", 0m, 0, false);
            AddAvg(s, rows, "Production", "Tapping Temperature", "TapTemp", "C", 0);
            AddSum(s, rows, "Additives", "Lime", "Lime", "kg", tapped);
            AddSum(s, rows, "Additives", "Dololime", "Dololime", "kg", tapped);
            AddSum(s, rows, "Additives", "Charge Coal", "ChargeCoal", "kg", tapped);
            AddSum(s, rows, "Additives", "Injected Carbon", "InjCarbon", "kg", tapped);
            AddSum(s, rows, "Additives", "Fluorspar (CaF2)", "FlourSpar", "kg", tapped);
            AddSum(s, rows, "Alloys", "FeMn", "FeMn", "kg", tapped);
            AddSum(s, rows, "Alloys", "FeSi", "FeSi", "kg", tapped);
            AddSum(s, rows, "Alloys", "FeSiMn", "SiMn", "kg", tapped);
            AddSum(s, rows, "Utilities", "Energy", "EnergyKWH", "kWh", tapped);
            AddSum(s, rows, "Utilities", "Oxygen", "Oxygen", "Nm3", tapped);
            AddSum(s, rows, "Utilities", "LPG", "LPG", "Nm3", tapped, 1);
            return s;
        }

        private SmpSummarySection BuildLf(List<DataRow> rows)
        {
            var s = new SmpSummarySection { Code = "LF", Title = "LADDLE FURNACE [LF]", Rows = rows.Count, Heats = HeatCount(rows), TonBasis = "per t liquid steel" };
            if (rows.Count == 0) return s;

            decimal liquid = SumOf(rows, "LMForCasting");

            s.Kpis.Add(new SmpSummaryKpi { Label = "Heats", Value = Fmt(s.Heats, 0) });
            s.Kpis.Add(new SmpSummaryKpi { Label = "Liquid Steel", Value = Fmt(liquid, 1), Unit = "t" });
            s.Kpis.Add(new SmpSummaryKpi { Label = "Total Alloys", Value = Fmt(liquid > 0 ? SumOf(rows, "TotalAlloys") / liquid : (decimal?)null, 2), Unit = "kg/t" });
            s.Kpis.Add(new SmpSummaryKpi { Label = "Energy", Value = Fmt(liquid > 0 ? SumOf(rows, "KWH") / liquid : (decimal?)null, 1), Unit = "kWh/t" });

            AddSum(s, rows, "Production", "Liquid Steel", "LMForCasting", "t", 0m, 1, false);
            AddSum(s, rows, "Recarburizer", "Silo", "RecarburizerSilo", "kg", liquid);
            AddSum(s, rows, "Recarburizer", "Small Bags", "RecarburizerBags", "kg", liquid);
            AddSum(s, rows, "Alloys", "FeSi", "FeSi", "kg", liquid);
            AddSum(s, rows, "Alloys", "FeMn", "FeMn", "kg", liquid);
            AddSum(s, rows, "Alloys", "SiMn", "SiMn", "kg", liquid);
            AddSum(s, rows, "Alloys", "Total Alloys", "TotalAlloys", "kg", liquid);
            AddSum(s, rows, "Fluxes", "Lime (3-12)", "Lime312mm", "kg", liquid);
            AddSum(s, rows, "Fluxes", "Dololime", "Dololime", "kg", liquid);
            AddSum(s, rows, "Fluxes", "MgO", "MgO", "kg", liquid);
            AddSum(s, rows, "Fluxes", "Fluorspar", "FlourSpar", "kg", liquid);
            AddSum(s, rows, "Fluxes", "Rice Husk", "RiceHusk", "kg", liquid);
            AddSum(s, rows, "Wire / Others", "CaSi Wire", "CaSi", "m", liquid, 1);
            AddSum(s, rows, "Wire / Others", "CaFe Wire", "CafeWire", "m", liquid, 1);
            AddSum(s, rows, "Wire / Others", "CaC2", "Cac2", "kg", liquid);
            AddSum(s, rows, "Wire / Others", "Synthetic Slag", "SynSlag", "kg", liquid);
            AddSum(s, rows, "Wire / Others", "Electrode", "Electrode", "pcs", liquid);
            AddSum(s, rows, "Utilities", "Energy", "KWH", "kWh", liquid, 1);
            AddSum(s, rows, "Utilities", "Nitrogen", "Nitrogen", "Nm3", liquid, 1);
            AddSum(s, rows, "Utilities", "Argon", "Argon", "Nm3", liquid, 2);
            return s;
        }

        private SmpSummarySection BuildCcm(List<DataRow> rows)
        {
            var s = new SmpSummarySection { Code = "CCM", Title = "CONTINUOUS CASTING MACHINE [CCM]", Rows = rows.Count, Heats = HeatCount(rows), TonBasis = "" };
            if (rows.Count == 0) return s;

            // one heat is ~130-160 t; bigger entries are left out of the totals
            Func<DataRow, bool> wrong = r =>
                (Nd(r, "BilletTotalWeight") ?? 0m) > 400m ||
                (Nd(r, "Yeild") ?? 0m) > 150m ||
                (Nd(r, "Productivitytonhr") ?? 0m) > 400m;

            var bad = rows.Where(wrong).ToList();
            var good = rows.Where(r => !wrong(r)).ToList();

            if (bad.Count > 0)
                s.Notes.Add("Left out of CCM totals (entry looks wrong, please correct in CCM entry): " +
                            string.Join(", ", bad.Select(r => Convert.ToString(r["HeatNo"]).Trim() + " (" + Fmt(Nd(r, "BilletTotalWeight"), 0) + " t)")));

            decimal casted = SumOf(good, "BilletTotalWeight");
            decimal molten = SumOf(good, "MoltenSteel");
            decimal castMin = good.Sum(r => Nd(r, "CastingTime") ?? 0m);

            int strandCount = 0, strandHeats = 0;
            foreach (var r in good)
            {
                int n = new[] { "Strand1", "Strand2", "Strand3", "Strand4", "Strand5" }
                    .Count(c => r.Table.Columns.Contains(c) && r[c] != DBNull.Value && !string.IsNullOrWhiteSpace(Convert.ToString(r[c])));
                if (n > 0) { strandCount += n; strandHeats++; }
            }

            s.Kpis.Add(new SmpSummaryKpi { Label = "Heats", Value = Fmt(s.Heats, 0) });
            s.Kpis.Add(new SmpSummaryKpi { Label = "Casted Billets", Value = Fmt(casted, 1), Unit = "t" });
            s.Kpis.Add(new SmpSummaryKpi { Label = "Yield", Value = Fmt(molten > 0 ? casted / molten * 100m : (decimal?)null, 1), Unit = "%" });
            s.Kpis.Add(new SmpSummaryKpi { Label = "Productivity", Value = Fmt(castMin > 0 ? casted * 60m / castMin : (decimal?)null, 1), Unit = "TPH" });

            int heats = good.Count;
            Action<string, string, string, string, int> sum = (g, p, c, u, d) =>
            {
                if (!rows[0].Table.Columns.Contains(c)) return;
                decimal t = SumOf(good, c);
                s.Lines.Add(new SmpSummaryLine { Group = g, Parameter = p, Unit = u, Total = t, PerHeat = heats > 0 ? t / heats : (decimal?)null, Digits = d });
            };

            sum("Production", "Molten Steel", "MoltenSteel", "t", 1);
            sum("Production", "Casted Billets", "BilletTotalWeight", "t", 1);
            sum("Production", "Billets", "BilletNumber", "pcs", 0);
            sum("Production", "Casting Time", "CastingTime", "min", 0);
            AddAvg(s, good, "Performance", "Yield", "Yeild", "%");
            AddAvg(s, good, "Performance", "Productivity", "Productivitytonhr", "TPH");
            s.Lines.Add(new SmpSummaryLine { Group = "Performance", Parameter = "Running Strands", Unit = "nos", PerHeat = strandHeats > 0 ? (decimal)strandCount / strandHeats : (decimal?)null, AverageOnly = true, Digits = 1 });
            AddAvg(s, good, "Performance", "Ladle Temperature", "LadleTemperature", "C", 0);
            AddAvg(s, good, "Performance", "Steel Temperature (Tundish)", "SteelTemperature1", "C", 0);
            AddAvg(s, good, "Life", "Tundish Life", "TundishLife", "heats", 0);
            AddAvg(s, good, "Life", "Plate Life", "PlateLife", "heats", 0);
            AddAvg(s, good, "Life", "Shroud Life", "ShroudLife", "heats", 0);
            return s;
        }

        private static void ApplyCcm(SmpIntegratedRowVM row, DataRow c)
        {
            row.HasCcm = true;
            row.CastingTime = Nd(c, "CastingTime");
            row.CcmProductivity = Nd(c, "Productivitytonhr");
            row.TotalCasted = Nd(c, "BilletTotalWeight");
            row.CcmYield = Nd(c, "Yeild");
            row.PrimeBillet = Nd(c, "PrimeBilletWeight");
            row.ShortBillet = Nd(c, "ShortBilletWeight");

            int strands = 0;
            foreach (var s in new[] { "Strand1", "Strand2", "Strand3", "Strand4", "Strand5" })
            {
                if (c.Table.Columns.Contains(s) && c[s] != DBNull.Value && !string.IsNullOrWhiteSpace(Convert.ToString(c[s])))
                    strands++;
            }
            row.RunningStrands = strands;

            if (string.IsNullOrWhiteSpace(row.Grade))
                row.Grade = Convert.ToString(c["Grade"]);
        }

        private static void FinishRow(SmpIntegratedRowVM row)
        {
            if (row.HasCcm && (row.TotalCharge ?? 0m) > 0m && row.TotalCasted.HasValue)
                row.SmpYield = Math.Round(row.TotalCasted.Value / row.TotalCharge.Value * 100m, 2);

            // one heat is ~130-160 t; a much bigger casted weight or yield means a wrong entry
            row.CcmCheck = row.HasCcm &&
                           ((row.TotalCasted ?? 0m) > 400m ||
                            (row.CcmYield ?? 0m) > 150m ||
                            (row.CcmProductivity ?? 0m) > 400m);
        }

        private static decimal? Nd(DataRow row, string column)
        {
            if (row == null || !row.Table.Columns.Contains(column) || row[column] == DBNull.Value)
                return null;

            decimal value;
            return decimal.TryParse(Convert.ToString(row[column]), out value) ? value : (decimal?)null;
        }

        private static DateTime? Dt(DataRow row, string column)
        {
            if (row == null || !row.Table.Columns.Contains(column) || row[column] == DBNull.Value)
                return null;

            if (row[column] is DateTime)
                return (DateTime)row[column];

            DateTime value;
            return DateTime.TryParse(Convert.ToString(row[column]), out value) ? value : (DateTime?)null;
        }
    }
}
