using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using WebAPICode.Helpers;

namespace BAL.Repositories
{
    /* =========================================================
       ENVIRONMENT DASHBOARD (EHSS)
       Monthly Target / Actual per parameter, as in Env_dashboard.xlsx
       Table: dbo.EnvironmentMonthly (one row per year + month)
       ========================================================= */

    public class EnvField
    {
        public string Key { get; set; }
        public string Label { get; set; }
        public string Short { get; set; }
        public string Unit { get; set; }
        public string Icon { get; set; }
        public string Group { get; set; }       // Production, Intensity, ByProduct
        public bool Specific { get; set; }      // per tcs: total = weighted by crude steel
        public int Better { get; set; }         // 1 = higher is better, -1 = lower is better, 0 = no status
        public int Digits { get; set; }
    }

    public class EnvMonth
    {
        public int Month { get; set; }
        public bool Exists { get; set; }
        public Dictionary<string, decimal?> Target { get; } = new Dictionary<string, decimal?>();
        public Dictionary<string, decimal?> Actual { get; } = new Dictionary<string, decimal?>();
        public string Remarks { get; set; }
        public string UpdatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }

        public decimal? T(string key) { decimal? v; return Target.TryGetValue(key, out v) ? v : null; }
        public decimal? A(string key) { decimal? v; return Actual.TryGetValue(key, out v) ? v : null; }

        public bool HasActual { get { return Actual.Values.Any(v => v.HasValue); } }
    }

    public class EnvPortalActual
    {
        public int Month { get; set; }
        public decimal? CrudeSteel { get; set; }
        public decimal? Rebars { get; set; }
        public decimal? Wirerods { get; set; }
    }

    public class EnvUpload
    {
        public string FileName { get; set; }
        public int MonthsSaved { get; set; }
        public int ValuesSaved { get; set; }
        public string UploadedBy { get; set; }
        public DateTime UploadedDate { get; set; }
    }

    /* waterfall: Target -> month by month gap -> Actual */
    public class EnvBridge
    {
        public decimal? Start { get; set; }
        public decimal? End { get; set; }
        public List<KeyValuePair<string, decimal>> Steps { get; set; } = new List<KeyValuePair<string, decimal>>();
        public int Months { get { return Steps.Count; } }
    }

    public class EnvReport
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public string Mode { get; set; }            // MONTH or YTD
        public bool TablesMissing { get; set; }
        public List<EnvMonth> Months { get; set; } = new List<EnvMonth>();
        public List<EnvPortalActual> Portal { get; set; } = new List<EnvPortalActual>();
        public List<EnvUpload> Uploads { get; set; } = new List<EnvUpload>();
        public bool UploadLogMissing { get; set; }

        /* Jan .. selected month, only months that have both target and actual */
        public EnvBridge Bridge(string key)
        {
            var field = EnvironmentRepository.Fields.First(f => f.Key == key);
            var months = Months
                .Where(m => m.Month <= Month && m.A(key).HasValue && m.T(key).HasValue)
                .OrderBy(m => m.Month)
                .ToList();
            var bridge = new EnvBridge();
            if (months.Count == 0) return bridge;

            Func<EnvMonth, bool, decimal> weight = (m, target) =>
            {
                if (!field.Specific) return 1m;
                decimal? w = target ? m.T("CrudeSteel") : m.A("CrudeSteel");
                return w.HasValue && w.Value > 0m ? w.Value : 0m;
            };

            decimal wa = months.Sum(m => weight(m, false));
            decimal wt = months.Sum(m => weight(m, true));
            bool useWeights = !field.Specific || (wa > 0m && wt > 0m);
            if (!useWeights) { wa = months.Count; wt = months.Count; }

            decimal start = 0m, end = 0m;
            foreach (var m in months)
            {
                decimal ca = m.A(key).Value * (field.Specific ? (useWeights ? weight(m, false) / wa : 1m / wa) : 1m);
                decimal ct = m.T(key).Value * (field.Specific ? (useWeights ? weight(m, true) / wt : 1m / wt) : 1m);
                start += ct;
                end += ca;
                bridge.Steps.Add(new KeyValuePair<string, decimal>(
                    new DateTime(2000, m.Month, 1).ToString("MMM", CultureInfo.InvariantCulture), ca - ct));
            }
            bridge.Start = start;
            bridge.End = end;
            return bridge;
        }
        public string LastUpdated { get; set; }

        public EnvMonth Get(int month) { return Months.FirstOrDefault(m => m.Month == month) ?? new EnvMonth { Month = month }; }

        public int MonthsWithActual { get { return Months.Count(m => m.Month <= Month && m.HasActual); } }

        /* period value: the selected month, or Jan..month (YTD) */
        public decimal? Period(string key, bool target)
        {
            var field = EnvironmentRepository.Fields.First(f => f.Key == key);
            var months = Mode == "YTD"
                ? Months.Where(m => m.Month <= Month).ToList()
                : Months.Where(m => m.Month == Month).ToList();
            return EnvironmentRepository.Aggregate(field, months, target);
        }

        public decimal? Year12(string key, bool target)
        {
            var field = EnvironmentRepository.Fields.First(f => f.Key == key);
            return EnvironmentRepository.Aggregate(field, Months, target);
        }

        public static string Num(decimal? value, int digits)
        {
            if (!value.HasValue) return "-";
            return Math.Round(value.Value, digits).ToString(digits > 0 ? "#,##0." + new string('0', digits) : "#,##0", CultureInfo.InvariantCulture);
        }

        /* "good" / "bad" / "" for actual vs target */
        public static string Status(EnvField field, decimal? actual, decimal? target)
        {
            if (field.Better == 0 || !actual.HasValue || !target.HasValue || target.Value == 0m) return "";
            bool ok = field.Better > 0 ? actual.Value >= target.Value : actual.Value <= target.Value;
            return ok ? "good" : "bad";
        }

        /* % achievement (actual / target) */
        public static decimal? Achievement(decimal? actual, decimal? target)
        {
            if (!actual.HasValue || !target.HasValue || target.Value == 0m) return null;
            return Math.Round(actual.Value / target.Value * 100m, 1);
        }
    }

    public class EnvironmentRepository
    {
        private readonly DBHelper db = new DBHelper();

        public static readonly List<EnvField> Fields = new List<EnvField>
        {
            new EnvField { Key = "CrudeSteel",       Label = "Crude Steel Production",   Short = "Crude Steel",       Unit = "MT",          Icon = "fa fa-industry",        Group = "Production", Better = 1,  Digits = 0 },
            new EnvField { Key = "PurchasedBillets", Label = "Purchased Billets",        Short = "Purchased Billets", Unit = "MT",          Icon = "fa fa-cubes",           Group = "Production", Better = 0,  Digits = 0 },
            new EnvField { Key = "Rebars",           Label = "Rebars",                   Short = "Rebars",            Unit = "MT",          Icon = "fa fa-bars",            Group = "Production", Better = 1,  Digits = 0 },
            new EnvField { Key = "Wirerods",         Label = "Wirerods",                 Short = "Wirerods",          Unit = "MT",          Icon = "fa fa-circle-o-notch",  Group = "Production", Better = 1,  Digits = 0 },
            new EnvField { Key = "GhgIntensity",     Label = "Sp. GHG Emissions",        Short = "GHG Emissions",     Unit = "tCO2e/tcs",   Icon = "fa fa-cloud",           Group = "Intensity",  Better = -1, Digits = 3, Specific = true },
            new EnvField { Key = "ParticulateIntensity", Label = "Sp. Particulate Emissions", Short = "Particulate Emissions", Unit = "per tcs", Icon = "fa fa-braille", Group = "Intensity", Better = -1, Digits = 3, Specific = true },
            new EnvField { Key = "EnergyIntensity",  Label = "Sp. Energy Consumption",   Short = "Energy",            Unit = "GJ/tcs",      Icon = "fa fa-bolt",            Group = "Intensity",  Better = -1, Digits = 3, Specific = true },
            new EnvField { Key = "WaterIntensity",   Label = "Specific Water Consumption", Short = "Water",           Unit = "m3/tcs",      Icon = "fa fa-tint",            Group = "Intensity",  Better = -1, Digits = 3, Specific = true },
            new EnvField { Key = "ByProductGeneration", Label = "By Product Generation", Short = "By Product Generation", Unit = "MT",      Icon = "fa fa-recycle",         Group = "ByProduct",  Better = 0,  Digits = 0 },
            new EnvField { Key = "ByProductSales",   Label = "By Product Sales",         Short = "By Product Sales",  Unit = "MT",          Icon = "fa fa-truck",           Group = "ByProduct",  Better = 1,  Digits = 0 }
        };

        public static bool IsMissingTable(SqlException ex) { return ex.Number == 208; }

        private static string Col(string key, bool target) { return key + (target ? "Target" : "Actual"); }

        /* totals: tons are summed; per-tcs values are weighted by crude steel (simple average when no tonnage) */
        public static decimal? Aggregate(EnvField field, IEnumerable<EnvMonth> months, bool target)
        {
            var list = months.ToList();
            Func<EnvMonth, decimal?> value = m => target ? m.T(field.Key) : m.A(field.Key);
            var withValue = list.Where(m => value(m).HasValue).ToList();
            if (withValue.Count == 0) return null;

            if (!field.Specific)
                return withValue.Sum(m => value(m).Value);

            decimal weight = 0m, sum = 0m;
            foreach (var m in withValue)
            {
                decimal? tons = target ? m.T("CrudeSteel") : m.A("CrudeSteel");
                if (tons.HasValue && tons.Value > 0m)
                {
                    weight += tons.Value;
                    sum += tons.Value * value(m).Value;
                }
            }
            if (weight > 0m) return sum / weight;
            return withValue.Average(m => value(m).Value);
        }

        public List<EnvMonth> GetYear(int year)
        {
            var cols = string.Join(", ", Fields.SelectMany(f => new[] { Col(f.Key, true), Col(f.Key, false) }));
            var table = db.GetTableFromQuery(
                "SELECT PeriodMonth, " + cols + ", Remarks, UpdatedBy, UpdatedDate, CreatedBy, CreatedDate " +
                "FROM dbo.EnvironmentMonthly WHERE PeriodYear = @Year ORDER BY PeriodMonth;",
                new SqlParameter("@Year", SqlDbType.Int) { Value = year });

            var list = new List<EnvMonth>();
            for (int m = 1; m <= 12; m++) list.Add(new EnvMonth { Month = m });

            if (table == null) return list;

            foreach (DataRow row in table.Rows)
            {
                int month = Convert.ToInt32(row["PeriodMonth"]);
                if (month < 1 || month > 12) continue;
                var item = list[month - 1];
                item.Exists = true;
                foreach (var f in Fields)
                {
                    item.Target[f.Key] = Dec(row, Col(f.Key, true));
                    item.Actual[f.Key] = Dec(row, Col(f.Key, false));
                }
                item.Remarks = row["Remarks"] == DBNull.Value ? null : Convert.ToString(row["Remarks"]);
                item.UpdatedBy = row["UpdatedBy"] != DBNull.Value ? Convert.ToString(row["UpdatedBy"])
                               : row["CreatedBy"] != DBNull.Value ? Convert.ToString(row["CreatedBy"]) : null;
                item.UpdatedDate = row["UpdatedDate"] != DBNull.Value ? (DateTime?)Convert.ToDateTime(row["UpdatedDate"])
                                 : row["CreatedDate"] != DBNull.Value ? (DateTime?)Convert.ToDateTime(row["CreatedDate"]) : null;
            }
            return list;
        }

        /* Saves the whole year. A month with no value at all is not written (existing rows are only updated). */
        public void SaveYear(int year, List<EnvMonth> months, string user)
        {
            var colNames = Fields.SelectMany(f => new[] { Col(f.Key, true), Col(f.Key, false) }).ToList();
            string sets = string.Join(", ", colNames.Select(c => c + " = @" + c));
            string sql =
                "UPDATE dbo.EnvironmentMonthly SET " + sets + ", Remarks = @Remarks, UpdatedBy = @User, UpdatedDate = GETDATE() " +
                "WHERE PeriodYear = @Year AND PeriodMonth = @Month; " +
                "IF @@ROWCOUNT = 0 AND @HasValue = 1 " +
                "INSERT dbo.EnvironmentMonthly (PeriodYear, PeriodMonth, " + string.Join(", ", colNames) + ", Remarks, CreatedBy) " +
                "VALUES (@Year, @Month, " + string.Join(", ", colNames.Select(c => "@" + c)) + ", @Remarks, @User);";

            foreach (var m in months)
            {
                var p = new List<SqlParameter>
                {
                    new SqlParameter("@Year", SqlDbType.Int) { Value = year },
                    new SqlParameter("@Month", SqlDbType.Int) { Value = m.Month },
                    new SqlParameter("@Remarks", SqlDbType.NVarChar, 1000) { Value = string.IsNullOrWhiteSpace(m.Remarks) ? (object)DBNull.Value : m.Remarks.Trim() },
                    new SqlParameter("@User", SqlDbType.NVarChar, 100) { Value = (object)user ?? DBNull.Value }
                };
                bool hasValue = !string.IsNullOrWhiteSpace(m.Remarks);
                foreach (var f in Fields)
                {
                    decimal? t = m.T(f.Key), a = m.A(f.Key);
                    hasValue = hasValue || t.HasValue || a.HasValue;
                    p.Add(new SqlParameter("@" + Col(f.Key, true), SqlDbType.Decimal) { Precision = 18, Scale = 4, Value = t.HasValue ? (object)t.Value : DBNull.Value });
                    p.Add(new SqlParameter("@" + Col(f.Key, false), SqlDbType.Decimal) { Precision = 18, Scale = 4, Value = a.HasValue ? (object)a.Value : DBNull.Value });
                }
                p.Add(new SqlParameter("@HasValue", SqlDbType.Bit) { Value = hasValue });
                db.GetTableFromQuery(sql, p.ToArray());
            }
        }

        public void LogUpload(int year, string fileName, int monthsSaved, int valuesSaved, string user)
        {
            db.GetTableFromQuery(
                "INSERT dbo.EnvironmentUploadLog (PeriodYear, FileName, MonthsSaved, ValuesSaved, UploadedBy) " +
                "VALUES (@Year, @File, @Months, @Values, @User);",
                new SqlParameter("@Year", SqlDbType.Int) { Value = year },
                new SqlParameter("@File", SqlDbType.NVarChar, 260) { Value = (object)fileName ?? DBNull.Value },
                new SqlParameter("@Months", SqlDbType.Int) { Value = monthsSaved },
                new SqlParameter("@Values", SqlDbType.Int) { Value = valuesSaved },
                new SqlParameter("@User", SqlDbType.NVarChar, 100) { Value = (object)user ?? DBNull.Value });
        }

        public List<EnvUpload> GetUploads(int year)
        {
            var table = db.GetTableFromQuery(
                "SELECT TOP 20 FileName, MonthsSaved, ValuesSaved, UploadedBy, UploadedDate " +
                "FROM dbo.EnvironmentUploadLog WHERE PeriodYear = @Year ORDER BY UploadedDate DESC, ID DESC;",
                new SqlParameter("@Year", SqlDbType.Int) { Value = year });
            var list = new List<EnvUpload>();
            if (table == null) return list;
            foreach (DataRow r in table.Rows)
            {
                list.Add(new EnvUpload
                {
                    FileName = r["FileName"] == DBNull.Value ? "" : Convert.ToString(r["FileName"]),
                    MonthsSaved = r["MonthsSaved"] == DBNull.Value ? 0 : Convert.ToInt32(r["MonthsSaved"]),
                    ValuesSaved = r["ValuesSaved"] == DBNull.Value ? 0 : Convert.ToInt32(r["ValuesSaved"]),
                    UploadedBy = r["UploadedBy"] == DBNull.Value ? "" : Convert.ToString(r["UploadedBy"]),
                    UploadedDate = Convert.ToDateTime(r["UploadedDate"])
                });
            }
            return list;
        }

        /* Figures the portal already has, shown as a help next to the Actual boxes:
           crude steel = SMP casted tons, rebars = RB + RC bundles, wirerods = WR bundles */
        public List<EnvPortalActual> GetPortalActuals(int year)
        {
            var list = new List<EnvPortalActual>();
            for (int m = 1; m <= 12; m++) list.Add(new EnvPortalActual { Month = m });

            var from = new DateTime(year, 1, 1);
            var to = from.AddYears(1);

            try
            {
                var smp = db.GetTableFromQuery(
                    "SELECT MONTH([Date]) AS M, SUM(TotalCastedTon) AS T FROM dbo.SMPDayWiseProduction " +
                    "WHERE ISNULL(StatusID, 1) = 1 AND [Date] >= @From AND [Date] < @To GROUP BY MONTH([Date]);",
                    new SqlParameter("@From", SqlDbType.Date) { Value = from },
                    new SqlParameter("@To", SqlDbType.Date) { Value = to });
                if (smp != null)
                    foreach (DataRow r in smp.Rows)
                        list[Convert.ToInt32(r["M"]) - 1].CrudeSteel = Dec(r, "T");
            }
            catch (SqlException) { }

            try
            {
                var rm = db.GetTableFromQuery(
                    "SELECT MONTH([Date]) AS M, " +
                    "SUM(CASE WHEN UPPER(LTRIM(RTRIM(Profile))) IN ('RB', 'RC') THEN TheoriticalWeight ELSE 0 END) AS Rebar, " +
                    "SUM(CASE WHEN UPPER(LTRIM(RTRIM(Profile))) = 'WR' THEN TheoriticalWeight ELSE 0 END) AS WireRod " +
                    "FROM dbo.BundlingSection WHERE ISNULL(StatusID, 1) = 1 AND [Date] >= @From AND [Date] < @To GROUP BY MONTH([Date]);",
                    new SqlParameter("@From", SqlDbType.Date) { Value = from },
                    new SqlParameter("@To", SqlDbType.Date) { Value = to });
                if (rm != null)
                    foreach (DataRow r in rm.Rows)
                    {
                        var item = list[Convert.ToInt32(r["M"]) - 1];
                        item.Rebars = Dec(r, "Rebar");
                        item.Wirerods = Dec(r, "WireRod");
                    }
            }
            catch (SqlException) { }

            return list;
        }

        public EnvReport GetReport(int year, int month, string mode)
        {
            var report = new EnvReport
            {
                Year = year,
                Month = month,
                Mode = string.Equals(mode, "YTD", StringComparison.OrdinalIgnoreCase) ? "YTD" : "MONTH"
            };
            try
            {
                report.Months = GetYear(year);
            }
            catch (SqlException ex) when (IsMissingTable(ex))
            {
                report.TablesMissing = true;
                return report;
            }

            var last = report.Months.Where(m => m.UpdatedDate.HasValue).OrderByDescending(m => m.UpdatedDate).FirstOrDefault();
            if (last != null)
                report.LastUpdated = last.UpdatedDate.Value.ToString("dd-MM-yyyy HH:mm", CultureInfo.InvariantCulture) +
                                     (string.IsNullOrWhiteSpace(last.UpdatedBy) ? "" : " by " + last.UpdatedBy);
            return report;
        }

        private static decimal? Dec(DataRow row, string column)
        {
            if (!row.Table.Columns.Contains(column) || row[column] == DBNull.Value) return null;
            decimal v;
            return decimal.TryParse(Convert.ToString(row[column], CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out v) ? v : (decimal?)null;
        }
    }
}
