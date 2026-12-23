using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using WebAPICode.Helpers;

namespace BAL.Repositories
{
    // =====================================================================
    // Raw Material Planning & Continuity dashboard
    // Daily use = requirement / daily-use basis days. Stock output = stock / specific use.
    // Cover days = stock / daily use. Reorder point = daily use x reorder cover days.
    // Continuity gap = reorder point - stock - on order (minimum zero).
    // Procurement required = requirement + reorder point - stock - on order (minimum zero).
    // =====================================================================

    public class RawMatYear
    {
        public int Year { get; set; }
        public bool Exists { get; set; }
        public int SelectedQuarter { get; set; } = 1;
        public decimal DriPct { get; set; } = 90m;
        public decimal HbiPct { get; set; }
        public decimal ScrapPct { get; set; } = 10m;
        public decimal MetallicYieldPct { get; set; } = 87m;
        public int DailyUseBasisDays { get; set; } = 365;
        public string PreparedBy { get; set; }
        public decimal[] MonthMT { get; set; } = new decimal[12];
        public int[] MonthDays { get; set; } = new int[12];
        public decimal TotalMT => MonthMT.Sum();
    }

    public class RawMatMaterial
    {
        public int ID { get; set; }
        public string ItemCode { get; set; }
        public string Material { get; set; }
        public string Group { get; set; }
        public string UOM { get; set; } = "MT";
        public decimal? SpecificUse { get; set; }
        public decimal? StockQty { get; set; }
        public DateTime? StockDate { get; set; }
        public decimal? OnOrderQty { get; set; }
        public decimal? ReorderCoverDays { get; set; }
        public string MetallicKind { get; set; }
        public bool UseLiveStock { get; set; }
        public string ActualColumn { get; set; }
        public decimal? UnitPrice { get; set; }
        public int SortOrder { get; set; }
        public bool Active { get; set; } = true;

        // calculated
        public decimal Spec { get; set; }                 // kg (or g for KG items) per ton of billet
        public decimal Stock { get; set; }                // in UOM
        public string StockSource { get; set; }
        public DateTime? StockAsOf { get; set; }
        public decimal Requirement { get; set; }          // in UOM, whole year
        public decimal DailyUse { get; set; }
        public decimal? StockOutput { get; set; }         // MT of billet the stock can make
        public decimal? CoverDays { get; set; }
        public decimal ReorderPoint { get; set; }
        public decimal ContinuityGap { get; set; }
        public decimal Procurement { get; set; }
        public decimal[] MonthProcurement { get; set; } = new decimal[12];
        public decimal? ActualSpec { get; set; }          // actual kg/t from SMP Day Wise Production
        public string Severity { get; set; }
        public string Action { get; set; }
        public decimal ToMT(decimal value) => string.Equals(UOM, "KG", StringComparison.OrdinalIgnoreCase) ? value / 1000m : value;
        public bool Kg => string.Equals(UOM, "KG", StringComparison.OrdinalIgnoreCase);
    }

    public class RawMatGroupTotal
    {
        public string Group { get; set; }
        public decimal MT { get; set; }
    }

    public class RawMatReport
    {
        public bool TablesMissing { get; set; }
        public RawMatYear Year { get; set; }
        public DateTime Today { get; set; }
        public List<RawMatMaterial> Materials { get; set; } = new List<RawMatMaterial>();
        public decimal PlannedProduction { get; set; }
        public decimal RequirementMT { get; set; }
        public decimal StockMT { get; set; }
        public decimal ProcurementMT { get; set; }
        public decimal? BudgetSar { get; set; }
        public decimal[] MonthProcurementMT { get; set; } = new decimal[12];
        public List<RawMatGroupTotal> Groups { get; set; } = new List<RawMatGroupTotal>();
        public List<RawMatMaterial> Queue { get; set; } = new List<RawMatMaterial>();
        public decimal MetallicDriShare { get; set; }
        public int Critical { get; set; }
        public int High { get; set; }
        public int ReadyPct { get; set; }
        public int MissingPrices { get; set; }
        public int MissingCover { get; set; }
        public string TimingText { get; set; }
        public string MixText { get; set; }
        public string ContinuityText { get; set; }
        public string ReadinessText { get; set; }
        public string Recommendation { get; set; }
        public DateTime? LiveStockDate { get; set; }
        public int ActualDays { get; set; }
        public int[] QuarterMonths => Enumerable.Range((Year.SelectedQuarter - 1) * 3 + 1, 3).ToArray();
    }

    public class RawMaterialPlanRepository
    {
        private readonly DBHelper db = new DBHelper();

        public static readonly string[] Groups = { "Metallics", "Fluxes", "Carbons", "Deoxidisers", "Ferro Alloys", "Electrodes" };

        // SMP Day Wise Production columns that hold actual kg per ton of billet.
        public static readonly string[] ActualColumns =
        {
            "DRI_HBI", "HBI", "ScrapCharge", "Lime", "LFLime", "DoloLime", "ChargeCoal", "CalcinedCarbon",
            "FeSi", "SiMn", "EAFElectrode", "LRFElectrode", "Flourspar", "RiceHusk"
        };

        public static bool IsMissingTable(SqlException ex) => ex.Number == 208;

        public RawMatYear GetYear(int year)
        {
            var y = new RawMatYear { Year = year };
            var head = db.GetTableFromQuery(
                "SELECT SelectedQuarter, DriPct, HbiPct, ScrapPct, MetallicYieldPct, DailyUseBasisDays, PreparedBy FROM dbo.RawMatPlanYear WHERE PlanYear = @Y;",
                new SqlParameter("@Y", SqlDbType.Int) { Value = year });
            if (head.Rows.Count > 0)
            {
                DataRow r = head.Rows[0];
                y.Exists = true;
                y.SelectedQuarter = Convert.ToInt32(r["SelectedQuarter"]);
                y.DriPct = Convert.ToDecimal(r["DriPct"]);
                y.HbiPct = Convert.ToDecimal(r["HbiPct"]);
                y.ScrapPct = Convert.ToDecimal(r["ScrapPct"]);
                y.MetallicYieldPct = Convert.ToDecimal(r["MetallicYieldPct"]);
                y.DailyUseBasisDays = Convert.ToInt32(r["DailyUseBasisDays"]);
                y.PreparedBy = r["PreparedBy"] == DBNull.Value ? null : Convert.ToString(r["PreparedBy"]);
            }
            var months = db.GetTableFromQuery(
                "SELECT PlanMonth, ProductionMT, ProductionDays FROM dbo.RawMatPlanMonth WHERE PlanYear = @Y;",
                new SqlParameter("@Y", SqlDbType.Int) { Value = year });
            for (int m = 0; m < 12; m++)
                y.MonthDays[m] = DateTime.DaysInMonth(year, m + 1);
            foreach (DataRow r in months.Rows)
            {
                int m = Convert.ToInt32(r["PlanMonth"]) - 1;
                if (m < 0 || m > 11) continue;
                y.MonthMT[m] = Convert.ToDecimal(r["ProductionMT"]);
                y.MonthDays[m] = Convert.ToInt32(r["ProductionDays"]);
            }
            return y;
        }

        public List<int> GetYears()
        {
            var table = db.GetTableFromQuery("SELECT PlanYear FROM dbo.RawMatPlanYear ORDER BY PlanYear DESC;");
            return table.Rows.Cast<DataRow>().Select(r => Convert.ToInt32(r["PlanYear"])).ToList();
        }

        public List<RawMatMaterial> GetMaterials(bool includeInactive)
        {
            var table = db.GetTableFromQuery(
                "SELECT ID, ItemCode, Material, MaterialGroup, UOM, SpecificUse, StockQty, StockDate, OnOrderQty, ReorderCoverDays, MetallicKind, " +
                "UseLiveStock, ActualColumn, UnitPrice, SortOrder, StatusID FROM dbo.RawMatMaterial " +
                (includeInactive ? "" : "WHERE StatusID = 1 ") + "ORDER BY SortOrder, ID;");
            Func<DataRow, string, decimal?> d = (r, c) => r[c] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(r[c]);
            Func<DataRow, string, string> s = (r, c) => r[c] == DBNull.Value ? null : Convert.ToString(r[c]);
            return table.Rows.Cast<DataRow>().Select(r => new RawMatMaterial
            {
                ID = Convert.ToInt32(r["ID"]),
                ItemCode = s(r, "ItemCode"),
                Material = s(r, "Material"),
                Group = s(r, "MaterialGroup"),
                UOM = s(r, "UOM") ?? "MT",
                SpecificUse = d(r, "SpecificUse"),
                StockQty = d(r, "StockQty"),
                StockDate = r["StockDate"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(r["StockDate"]).Date,
                OnOrderQty = d(r, "OnOrderQty"),
                ReorderCoverDays = d(r, "ReorderCoverDays"),
                MetallicKind = s(r, "MetallicKind"),
                UseLiveStock = r["UseLiveStock"] != DBNull.Value && Convert.ToBoolean(r["UseLiveStock"]),
                ActualColumn = s(r, "ActualColumn"),
                UnitPrice = d(r, "UnitPrice"),
                SortOrder = Convert.ToInt32(r["SortOrder"]),
                Active = Convert.ToInt32(r["StatusID"]) == 1
            }).ToList();
        }

        public void Save(RawMatYear year, List<RawMatMaterial> materials, string user)
        {
            var parameters = new List<SqlParameter>
            {
                new SqlParameter("@Y", SqlDbType.Int) { Value = year.Year },
                new SqlParameter("@Q", SqlDbType.TinyInt) { Value = year.SelectedQuarter },
                PlanningRepository.Dec("@Dri", year.DriPct, 3),
                PlanningRepository.Dec("@Hbi", year.HbiPct, 3),
                PlanningRepository.Dec("@Scrap", year.ScrapPct, 3),
                PlanningRepository.Dec("@Yield", year.MetallicYieldPct, 3),
                new SqlParameter("@Basis", SqlDbType.Int) { Value = year.DailyUseBasisDays },
                new SqlParameter("@Prepared", SqlDbType.NVarChar, 100) { Value = string.IsNullOrWhiteSpace(year.PreparedBy) ? (object)DBNull.Value : year.PreparedBy.Trim() },
                new SqlParameter("@User", SqlDbType.NVarChar, 100) { Value = (object)user ?? DBNull.Value }
            };
            var sql = new System.Text.StringBuilder();
            sql.Append("SET XACT_ABORT ON; BEGIN TRANSACTION; ");
            sql.Append("UPDATE dbo.RawMatPlanYear SET SelectedQuarter = @Q, DriPct = @Dri, HbiPct = @Hbi, ScrapPct = @Scrap, MetallicYieldPct = @Yield, DailyUseBasisDays = @Basis, PreparedBy = @Prepared, UpdatedBy = @User, UpdatedDate = GETDATE() WHERE PlanYear = @Y; ");
            sql.Append("IF @@ROWCOUNT = 0 INSERT dbo.RawMatPlanYear (PlanYear, SelectedQuarter, DriPct, HbiPct, ScrapPct, MetallicYieldPct, DailyUseBasisDays, PreparedBy, UpdatedBy, UpdatedDate) VALUES (@Y, @Q, @Dri, @Hbi, @Scrap, @Yield, @Basis, @Prepared, @User, GETDATE()); ");
            for (int m = 0; m < 12; m++)
            {
                sql.Append("UPDATE dbo.RawMatPlanMonth SET ProductionMT = @mt" + m + ", ProductionDays = @md" + m + " WHERE PlanYear = @Y AND PlanMonth = " + (m + 1) + "; ");
                sql.Append("IF @@ROWCOUNT = 0 INSERT dbo.RawMatPlanMonth (PlanYear, PlanMonth, ProductionMT, ProductionDays) VALUES (@Y, " + (m + 1) + ", @mt" + m + ", @md" + m + "); ");
                parameters.Add(PlanningRepository.Dec("@mt" + m, year.MonthMT[m], 3));
                parameters.Add(new SqlParameter("@md" + m, SqlDbType.Int) { Value = year.MonthDays[m] });
            }
            for (int i = 0; i < materials.Count; i++)
            {
                var x = materials[i];
                string p = "@m" + i + "_";
                if (x.ID > 0)
                    sql.Append("UPDATE dbo.RawMatMaterial SET ItemCode = " + p + "code, Material = " + p + "name, MaterialGroup = " + p + "grp, UOM = " + p + "uom, SpecificUse = " + p + "spec, " +
                        "StockQty = " + p + "stock, StockDate = " + p + "sdate, OnOrderQty = " + p + "order, ReorderCoverDays = " + p + "rop, MetallicKind = " + p + "kind, UseLiveStock = " + p + "live, " +
                        "ActualColumn = " + p + "col, UnitPrice = " + p + "price, SortOrder = " + p + "sort, StatusID = " + p + "status, UpdatedBy = @User, UpdatedDate = GETDATE() WHERE ID = " + p + "id; ");
                else
                    sql.Append("INSERT dbo.RawMatMaterial (ItemCode, Material, MaterialGroup, UOM, SpecificUse, StockQty, StockDate, OnOrderQty, ReorderCoverDays, MetallicKind, UseLiveStock, ActualColumn, UnitPrice, SortOrder, StatusID, UpdatedBy, UpdatedDate) " +
                        "VALUES (" + p + "code, " + p + "name, " + p + "grp, " + p + "uom, " + p + "spec, " + p + "stock, " + p + "sdate, " + p + "order, " + p + "rop, " + p + "kind, " + p + "live, " + p + "col, " + p + "price, " + p + "sort, " + p + "status, @User, GETDATE()); ");
                parameters.Add(new SqlParameter(p + "id", SqlDbType.Int) { Value = x.ID });
                parameters.Add(new SqlParameter(p + "code", SqlDbType.NVarChar, 30) { Value = (object)x.ItemCode ?? DBNull.Value });
                parameters.Add(new SqlParameter(p + "name", SqlDbType.NVarChar, 100) { Value = x.Material });
                parameters.Add(new SqlParameter(p + "grp", SqlDbType.NVarChar, 50) { Value = x.Group });
                parameters.Add(new SqlParameter(p + "uom", SqlDbType.NVarChar, 10) { Value = x.UOM });
                parameters.Add(PlanningRepository.Dec(p + "spec", x.SpecificUse, 4));
                parameters.Add(PlanningRepository.Dec(p + "stock", x.StockQty, 3));
                parameters.Add(new SqlParameter(p + "sdate", SqlDbType.Date) { Value = (object)x.StockDate ?? DBNull.Value });
                parameters.Add(PlanningRepository.Dec(p + "order", x.OnOrderQty, 3));
                parameters.Add(new SqlParameter(p + "rop", SqlDbType.Decimal) { Precision = 9, Scale = 2, Value = (object)x.ReorderCoverDays ?? DBNull.Value });
                parameters.Add(new SqlParameter(p + "kind", SqlDbType.NVarChar, 10) { Value = (object)x.MetallicKind ?? DBNull.Value });
                parameters.Add(new SqlParameter(p + "live", SqlDbType.Bit) { Value = x.UseLiveStock });
                parameters.Add(new SqlParameter(p + "col", SqlDbType.NVarChar, 50) { Value = (object)x.ActualColumn ?? DBNull.Value });
                parameters.Add(PlanningRepository.Dec(p + "price", x.UnitPrice, 2));
                parameters.Add(new SqlParameter(p + "sort", SqlDbType.Int) { Value = x.SortOrder });
                parameters.Add(new SqlParameter(p + "status", SqlDbType.Int) { Value = x.Active ? 1 : 0 });
            }
            sql.Append("COMMIT TRANSACTION;");
            db.GetTableFromQuery(sql.ToString(), parameters.ToArray());
        }

        public RawMatReport GetReport(int year, int? quarter, DateTime today)
        {
            var report = new RawMatReport { Today = today };
            try
            {
                report.Year = GetYear(year);
                report.Materials = GetMaterials(false);
            }
            catch (SqlException ex) when (IsMissingTable(ex))
            {
                report.TablesMissing = true;
                report.Year = new RawMatYear { Year = year };
                return report;
            }
            if (quarter.HasValue && quarter.Value >= 1 && quarter.Value <= 4)
                report.Year.SelectedQuarter = quarter.Value;

            var y = report.Year;
            report.PlannedProduction = y.TotalMT;

            // Live stock of metallics from the latest Supply Chain daily report.
            var live = new Dictionary<string, decimal>();
            try
            {
                var sc = db.GetTableFromQuery(
                    "SELECT TOP 1 CAST(ReportDate AS date) AS D, DRI, HBI, Scrap FROM dbo.SupplyChainDaily WHERE ISNULL(StatusID, 1) = 1 AND ReportDate < DATEADD(DAY, 1, @T) ORDER BY ReportDate DESC, ID DESC;",
                    new SqlParameter("@T", SqlDbType.Date) { Value = today });
                if (sc.Rows.Count > 0)
                {
                    DataRow r = sc.Rows[0];
                    report.LiveStockDate = Convert.ToDateTime(r["D"]);
                    if (r["DRI"] != DBNull.Value) live["DRI"] = Convert.ToDecimal(r["DRI"]);
                    if (r["HBI"] != DBNull.Value) live["HBI"] = Convert.ToDecimal(r["HBI"]);
                    if (r["Scrap"] != DBNull.Value) live["SCRAP"] = Convert.ToDecimal(r["Scrap"]);
                }
            }
            catch (SqlException) { }

            // Actual specific consumption (kg/t) over the last 30 days, weighted by casted tons.
            var actual = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            var cols = report.Materials.Select(m => m.ActualColumn)
                .Where(c => c != null && ActualColumns.Contains(c, StringComparer.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (cols.Count > 0)
            {
                try
                {
                    string select = string.Join(", ", cols.Select(c =>
                        "SUM(CASE WHEN [" + c + "] > 0 THEN [" + c + "] * TotalCastedTon END) / NULLIF(SUM(CASE WHEN [" + c + "] > 0 THEN TotalCastedTon END), 0) AS [" + c + "]"));
                    var t = db.GetTableFromQuery(
                        "SELECT COUNT(CASE WHEN TotalCastedTon > 0 THEN 1 END) AS Days, " + select + " FROM dbo.SMPDayWiseProduction " +
                        "WHERE StatusID = 1 AND TotalCastedTon > 0 AND [Date] > DATEADD(DAY, -30, @T) AND [Date] <= @T;",
                        new SqlParameter("@T", SqlDbType.Date) { Value = today });
                    if (t.Rows.Count > 0)
                    {
                        report.ActualDays = t.Rows[0]["Days"] == DBNull.Value ? 0 : Convert.ToInt32(t.Rows[0]["Days"]);
                        foreach (var c in cols)
                            if (t.Rows[0][c] != DBNull.Value)
                                actual[c] = Convert.ToDecimal(t.Rows[0][c]);
                    }
                }
                catch (SqlException) { }
            }

            decimal yield = y.MetallicYieldPct > 0 ? y.MetallicYieldPct : 100m;
            int basis = y.DailyUseBasisDays > 0 ? y.DailyUseBasisDays : 365;
            foreach (var m in report.Materials)
            {
                // Specific use: metallics follow the charge mix, the others use the entered kg/t.
                switch ((m.MetallicKind ?? "").ToUpperInvariant())
                {
                    case "DRI": m.Spec = y.DriPct * 1000m / yield; break;
                    case "HBI": m.Spec = y.HbiPct * 1000m / yield; break;
                    case "SCRAP": m.Spec = y.ScrapPct * 1000m / yield; break;
                    default: m.Spec = m.SpecificUse ?? 0m; break;
                }
                decimal liveValue;
                if (m.UseLiveStock && m.MetallicKind != null && live.TryGetValue(m.MetallicKind.ToUpperInvariant(), out liveValue))
                {
                    m.Stock = liveValue;
                    m.StockSource = "Supply Chain";
                    m.StockAsOf = report.LiveStockDate;
                }
                else
                {
                    m.Stock = m.StockQty ?? 0m;
                    m.StockSource = m.StockQty.HasValue ? "Entered" : "Missing";
                    m.StockAsOf = m.StockDate;
                }
                decimal perTon = m.Kg ? m.Spec : m.Spec / 1000m;      // UOM per ton of billet
                m.Requirement = y.TotalMT * perTon;
                m.DailyUse = m.Requirement / basis;
                m.StockOutput = m.Spec > 0 ? m.Stock / perTon : (decimal?)null;
                m.CoverDays = m.DailyUse > 0 ? m.Stock / m.DailyUse : (decimal?)null;
                m.ReorderPoint = m.DailyUse * (m.ReorderCoverDays ?? 0m);
                decimal onOrder = m.OnOrderQty ?? 0m;
                m.ContinuityGap = Math.Max(0m, m.ReorderPoint - m.Stock - onOrder);
                m.Procurement = Math.Max(0m, m.Requirement + m.ReorderPoint - m.Stock - onOrder);

                // Month by month: stock and orders above the reorder point are used first.
                decimal available = m.Stock + onOrder - m.ReorderPoint;
                for (int i = 0; i < 12; i++)
                {
                    decimal need = y.MonthMT[i] * perTon;
                    if (available >= need)
                    {
                        available -= need;
                        m.MonthProcurement[i] = 0m;
                    }
                    else
                    {
                        m.MonthProcurement[i] = need - available;
                        available = 0m;
                    }
                }

                decimal a;
                if (m.ActualColumn != null && actual.TryGetValue(m.ActualColumn, out a))
                    m.ActualSpec = a;

                if (m.Spec <= 0 || y.TotalMT <= 0)
                {
                    m.Severity = "NO DEMAND"; m.Action = "MONITOR";
                }
                else if (m.ContinuityGap > 0 && (m.CoverDays ?? 0) < (m.ReorderCoverDays ?? 0) / 2m)
                {
                    m.Severity = "CRITICAL"; m.Action = "EXPEDITE NOW";
                }
                else if (m.ContinuityGap > 0)
                {
                    m.Severity = "HIGH"; m.Action = "ORDER NOW";
                }
                else if (m.Stock < m.ReorderPoint * 1.5m)
                {
                    m.Severity = "MEDIUM"; m.Action = "PLAN ORDER";
                }
                else
                {
                    m.Severity = "LOW"; m.Action = "MONITOR";
                }
            }

            var mats = report.Materials;
            report.RequirementMT = mats.Sum(m => m.ToMT(m.Requirement));
            report.StockMT = mats.Sum(m => m.ToMT(m.Stock));
            report.ProcurementMT = mats.Sum(m => m.ToMT(m.Procurement));
            for (int i = 0; i < 12; i++)
                report.MonthProcurementMT[i] = mats.Sum(m => m.ToMT(m.MonthProcurement[i]));
            if (mats.Any(m => m.UnitPrice.HasValue && m.Procurement > 0))
                report.BudgetSar = mats.Where(m => m.UnitPrice.HasValue).Sum(m => m.Procurement * m.UnitPrice.Value);

            report.Groups = Groups.Concat(mats.Select(m => m.Group).Where(g => !Groups.Contains(g)).Distinct())
                .Select(g => new RawMatGroupTotal { Group = g, MT = mats.Where(m => m.Group == g).Sum(m => m.ToMT(m.Procurement)) })
                .ToList();
            report.Queue = mats.Where(m => m.Procurement > 0).OrderByDescending(m => m.ToMT(m.Procurement)).Take(7).ToList();

            decimal metallic = mats.Where(m => m.Group == "Metallics").Sum(m => m.ToMT(m.Requirement));
            decimal dri = mats.Where(m => string.Equals(m.MetallicKind, "DRI", StringComparison.OrdinalIgnoreCase)).Sum(m => m.ToMT(m.Requirement));
            report.MetallicDriShare = metallic > 0 ? Math.Round(dri * 100m / metallic, 1) : 0m;
            report.Critical = mats.Count(m => m.Severity == "CRITICAL");
            report.High = mats.Count(m => m.Severity == "HIGH");
            report.MissingPrices = mats.Count(m => !m.UnitPrice.HasValue && m.Spec > 0);
            report.MissingCover = mats.Count(m => !m.ReorderCoverDays.HasValue && m.Spec > 0);
            int ready = mats.Count(m => m.Spec <= 0 || (m.ReorderCoverDays.HasValue && m.StockSource != "Missing"));
            report.ReadyPct = mats.Count > 0 ? (int)Math.Round(ready * 100m / mats.Count) : 0;

            var inv = CultureInfo.InvariantCulture;
            int peak = Array.IndexOf(report.MonthProcurementMT, report.MonthProcurementMT.Max());
            report.TimingText = report.ProcurementMT > 0
                ? Math.Round(report.MonthProcurementMT[peak] * 100m / report.ProcurementMT, 0).ToString("0", inv) + "% of procurement falls in " +
                  new DateTime(y.Year, peak + 1, 1).ToString("MMM yyyy", inv) + "; phase orders against confirmed deliveries."
                : "No procurement needed for the planned production of " + y.Year + ".";
            report.MixText = "DRI drives " + report.MetallicDriShare.ToString("0.0", inv) + "% of metallic demand; retain the approved DRI/HBI/Scrap ratios.";
            report.ContinuityText = report.Critical + " critical and " + report.High + " high-severity materials require supplier action.";
            report.ReadinessText = report.ReadyPct + "% decision-ready \u00b7 " + report.MissingPrices + " current prices missing \u00b7 " + report.MissingCover + " lead times missing.";

            var top = mats.Where(m => m.Severity == "CRITICAL").OrderBy(m => m.CoverDays ?? 0).FirstOrDefault()
                   ?? mats.Where(m => m.Severity == "HIGH").OrderBy(m => m.CoverDays ?? 0).FirstOrDefault();
            if (top != null)
            {
                DateTime from = top.StockAsOf ?? today;
                DateTime by = from.AddDays((double)Math.Floor(top.CoverDays ?? 0));
                report.Recommendation = (top.Severity == "CRITICAL" ? "Expedite " : "Order ") + top.Material + ": secure " +
                    top.Procurement.ToString("#,##0.00", inv) + " " + top.UOM + "; only " + (top.CoverDays ?? 0).ToString("0.0", inv) +
                    " days of stock cover remain. Confirm supplier delivery before " + by.ToString("yyyy-MM-dd", inv) + ".";
            }
            else
            {
                report.Recommendation = "All materials are above their reorder points. Keep monitoring cover days and confirmed deliveries.";
            }
            return report;
        }
    }
}
