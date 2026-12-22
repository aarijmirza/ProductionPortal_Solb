using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using WebAPICode.Helpers;

namespace BAL.Repositories
{
    public class HseField
    {
        public string Key { get; set; }
        public string Label { get; set; }
        public string Group { get; set; }      // Workforce, Injuries, Activities, Ehss
        public string Agg { get; set; }        // Sum, Latest, Avg
        public bool Percent { get; set; }
        public bool Decimals { get; set; }
        public string Hint { get; set; }
    }

    public class HseMonth
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public bool Exists { get; set; }
        private readonly Dictionary<string, decimal?> values = new Dictionary<string, decimal?>();
        public DateTime? LastLtiDate { get; set; }
        public string ScoreInspection { get; set; }
        public string Remarks { get; set; }
        public string UpdatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }

        public decimal? Get(string key)
        {
            decimal? value;
            return values.TryGetValue(key, out value) ? value : null;
        }

        public void Set(string key, decimal? value)
        {
            values[key] = value;
        }
    }

    public class HseTarget
    {
        public int Year { get; set; }
        public bool Exists { get; set; }
        public decimal? RateBaseHours { get; set; }
        public decimal? LtifrTarget { get; set; }
        public decimal? TrifrTarget { get; set; }
        public decimal? PpeTarget { get; set; }
        public decimal? TrainingTarget { get; set; }
        public decimal? CapaTarget { get; set; }
        public decimal? InvestigationTarget { get; set; }
        public decimal? MedicalTarget { get; set; }
        public string Commitment { get; set; }

        public decimal RateBase => RateBaseHours.HasValue && RateBaseHours.Value > 0 ? RateBaseHours.Value : 1000000m;
        public string CommitmentText => string.IsNullOrWhiteSpace(Commitment) ? "ZERO HARM - EVERYONE'S RESPONSIBILITY" : Commitment.Trim();
    }

    public class HseTrendPoint
    {
        public DateTime Month { get; set; }
        public int? DaysWithoutLti { get; set; }
        public decimal? PpeCompliance { get; set; }
    }

    public class HseReport
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public string Mode { get; set; }        // MONTH or YTD
        public string PeriodText { get; set; }
        public bool TablesMissing { get; set; }
        public bool HasData { get; set; }
        public int MonthsWithData { get; set; }
        public HseTarget Target { get; set; } = new HseTarget();
        public List<HseMonth> Months { get; set; } = new List<HseMonth>();
        public decimal?[] Values { get; set; } = new decimal?[HsePerformanceRepository.Fields.Count];
        public decimal? Ltifr { get; set; }
        public decimal? Trifr { get; set; }
        public decimal? CapaClosure { get; set; }
        public decimal? InvestigationClosure { get; set; }
        public decimal? AuditClosure { get; set; }
        public int? DaysWithoutLti { get; set; }
        public DateTime AsOfDate { get; set; }
        public string ScoreQuarter { get; set; }
        public string ScoreStatus { get; set; }
        public string Remarks { get; set; }
        public decimal? ToolboxCompliance { get; set; }
        public decimal? InspectionCompliance { get; set; }
        public List<HseTrendPoint> Trend { get; set; } = new List<HseTrendPoint>();

        public decimal? Value(string key)
        {
            int index = HsePerformanceRepository.Fields.FindIndex(f => f.Key == key);
            return index < 0 ? null : Values[index];
        }

        public string Show(string key)
        {
            return Number(Value(key));
        }

        public static string Number(decimal? value)
        {
            if (!value.HasValue)
                return "-";
            return value.Value == Math.Round(value.Value)
                ? value.Value.ToString("#,##0", CultureInfo.InvariantCulture)
                : value.Value.ToString("#,##0.##", CultureInfo.InvariantCulture);
        }

        public static string Rate(decimal? value)
        {
            return value.HasValue ? value.Value.ToString("0.00", CultureInfo.InvariantCulture) : "-";
        }

        public static string Pct(decimal? value)
        {
            if (!value.HasValue)
                return "-";
            return (value.Value == Math.Round(value.Value)
                ? value.Value.ToString("0", CultureInfo.InvariantCulture)
                : value.Value.ToString("0.#", CultureInfo.InvariantCulture)) + "%";
        }

        // good / bad / "" against a target: lower-is-better when lowerBetter.
        public static string Status(decimal? actual, decimal? target, bool lowerBetter)
        {
            if (!actual.HasValue || !target.HasValue)
                return "";
            bool ok = lowerBetter ? actual.Value <= target.Value : actual.Value >= target.Value;
            return ok ? "good" : "bad";
        }
    }

    public class HsePerformanceRepository
    {
        private readonly DBHelper db = new DBHelper();

        public static readonly List<HseField> Fields = new List<HseField>
        {
            new HseField { Key = "Manpower", Label = "Total manpower (workforce strength)", Group = "Workforce", Agg = "Latest" },
            new HseField { Key = "TotalManhours", Label = "Total man-hours", Group = "Workforce", Agg = "Sum" },
            new HseField { Key = "SafeManhours", Label = "Safe man-hours", Group = "Workforce", Agg = "Sum" },
            new HseField { Key = "NcrOpen", Label = "NCR open (at month end)", Group = "Workforce", Agg = "Latest" },
            new HseField { Key = "DaysWithoutLti", Label = "Days without LTI (only if no last LTI date)", Group = "Workforce", Agg = "Latest",
                Hint = "Leave empty when the last LTI date is entered - the days are then counted automatically." },

            new HseField { Key = "LostTimeInjuries", Label = "Lost time injuries (LTI)", Group = "Injuries", Agg = "Sum" },
            new HseField { Key = "RecordableInjuries", Label = "Total recordable injuries (incl. LTI)", Group = "Injuries", Agg = "Sum" },
            new HseField { Key = "FirstAidCases", Label = "First aid cases", Group = "Injuries", Agg = "Sum" },
            new HseField { Key = "UnsafeConditions", Label = "Unsafe conditions reported", Group = "Injuries", Agg = "Sum" },

            new HseField { Key = "SafetyCampaigns", Label = "Safety campaigns", Group = "Activities", Agg = "Sum" },
            new HseField { Key = "ToolboxTalks", Label = "Toolbox talks", Group = "Activities", Agg = "Sum" },
            new HseField { Key = "ToolboxTalksPlanned", Label = "Toolbox talks planned", Group = "Activities", Agg = "Sum" },
            new HseField { Key = "SafetyInspections", Label = "Safety inspections", Group = "Activities", Agg = "Sum" },
            new HseField { Key = "SafetyInspectionsPlanned", Label = "Safety inspections planned", Group = "Activities", Agg = "Sum" },
            new HseField { Key = "SafetyObservations", Label = "Safety observations", Group = "Activities", Agg = "Sum" },
            new HseField { Key = "NearMisses", Label = "Near misses", Group = "Activities", Agg = "Sum" },
            new HseField { Key = "SafetyWalkthroughs", Label = "Safety walkthroughs", Group = "Activities", Agg = "Sum" },
            new HseField { Key = "CapaRaised", Label = "CAPA raised", Group = "Activities", Agg = "Sum" },
            new HseField { Key = "CapaClosed", Label = "CAPA closed", Group = "Activities", Agg = "Sum" },
            new HseField { Key = "IncidentsReported", Label = "Incidents for investigation", Group = "Activities", Agg = "Sum" },
            new HseField { Key = "InvestigationsClosed", Label = "Investigations closed", Group = "Activities", Agg = "Sum" },

            new HseField { Key = "PpeCompliance", Label = "PPE compliance %", Group = "Ehss", Agg = "Avg", Percent = true, Decimals = true },
            new HseField { Key = "TrainingCompliance", Label = "Training compliance %", Group = "Ehss", Agg = "Avg", Percent = true, Decimals = true },
            new HseField { Key = "EmergencyDrills", Label = "Emergency drills", Group = "Ehss", Agg = "Sum" },
            new HseField { Key = "MedicalExams", Label = "Medical examinations", Group = "Ehss", Agg = "Sum" },
            new HseField { Key = "SafetyViolations", Label = "Safety violations issued", Group = "Ehss", Agg = "Sum" },
            new HseField { Key = "AuditFindings", Label = "Audit findings raised", Group = "Ehss", Agg = "Sum" },
            new HseField { Key = "AuditFindingsClosed", Label = "Audit findings closed", Group = "Ehss", Agg = "Sum" }
        };

        public static readonly string[] ScoreStatuses = { "Completed", "In Progress", "Pending", "Not Due" };

        private static string Columns => string.Join(", ", Fields.Select(f => f.Key));

        public static bool IsMissingTable(SqlException ex) => ex.Number == 208;

        public List<HseMonth> GetYear(int year)
        {
            var table = db.GetTableFromQuery(
                "SELECT PeriodMonth, " + Columns + ", LastLtiDate, ScoreInspection, Remarks, UpdatedBy, UpdatedDate, CreatedBy, CreatedDate " +
                "FROM dbo.HsePerformanceMonthly WHERE PeriodYear = @Year ORDER BY PeriodMonth;",
                new SqlParameter("@Year", SqlDbType.Int) { Value = year });

            var list = new List<HseMonth>();
            foreach (DataRow row in table.Rows)
            {
                var month = new HseMonth
                {
                    Year = year,
                    Month = Convert.ToInt32(row["PeriodMonth"]),
                    Exists = true,
                    LastLtiDate = row["LastLtiDate"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(row["LastLtiDate"]).Date,
                    ScoreInspection = row["ScoreInspection"] == DBNull.Value ? null : Convert.ToString(row["ScoreInspection"]),
                    Remarks = row["Remarks"] == DBNull.Value ? null : Convert.ToString(row["Remarks"]),
                    UpdatedBy = Convert.ToString(row["UpdatedBy"] == DBNull.Value ? row["CreatedBy"] : row["UpdatedBy"]),
                    UpdatedDate = row["UpdatedDate"] != DBNull.Value ? Convert.ToDateTime(row["UpdatedDate"]) :
                        row["CreatedDate"] != DBNull.Value ? Convert.ToDateTime(row["CreatedDate"]) : (DateTime?)null
                };
                foreach (var field in Fields)
                    month.Set(field.Key, row[field.Key] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(row[field.Key]));
                list.Add(month);
            }
            return list;
        }

        public HseMonth GetMonth(int year, int month)
        {
            return GetYear(year).FirstOrDefault(m => m.Month == month)
                ?? new HseMonth { Year = year, Month = month };
        }

        public HseTarget GetTarget(int year)
        {
            var table = db.GetTableFromQuery(
                "SELECT RateBaseHours, LtifrTarget, TrifrTarget, PpeTarget, TrainingTarget, CapaTarget, InvestigationTarget, MedicalTarget, Commitment " +
                "FROM dbo.HsePerformanceTarget WHERE PeriodYear = @Year;",
                new SqlParameter("@Year", SqlDbType.Int) { Value = year });
            var target = new HseTarget { Year = year };
            if (table.Rows.Count == 0)
                return target;
            DataRow row = table.Rows[0];
            Func<string, decimal?> d = c => row[c] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(row[c]);
            target.Exists = true;
            target.RateBaseHours = d("RateBaseHours");
            target.LtifrTarget = d("LtifrTarget");
            target.TrifrTarget = d("TrifrTarget");
            target.PpeTarget = d("PpeTarget");
            target.TrainingTarget = d("TrainingTarget");
            target.CapaTarget = d("CapaTarget");
            target.InvestigationTarget = d("InvestigationTarget");
            target.MedicalTarget = d("MedicalTarget");
            target.Commitment = row["Commitment"] == DBNull.Value ? null : Convert.ToString(row["Commitment"]);
            return target;
        }

        public void Save(HseMonth data, HseTarget target, string user)
        {
            var parameters = new List<SqlParameter>
            {
                new SqlParameter("@Year", SqlDbType.Int) { Value = data.Year },
                new SqlParameter("@Month", SqlDbType.TinyInt) { Value = data.Month },
                new SqlParameter("@LastLtiDate", SqlDbType.Date) { Value = (object)data.LastLtiDate ?? DBNull.Value },
                new SqlParameter("@Score", SqlDbType.NVarChar, 50) { Value = Clean(data.ScoreInspection, 50) },
                new SqlParameter("@Remarks", SqlDbType.NVarChar, -1) { Value = Clean(data.Remarks, 0) },
                new SqlParameter("@User", SqlDbType.NVarChar, 100) { Value = (object)user ?? DBNull.Value },
                Dec("@RateBase", target.RateBaseHours),
                Dec("@Ltifr", target.LtifrTarget),
                Dec("@Trifr", target.TrifrTarget),
                Dec("@Ppe", target.PpeTarget),
                Dec("@Training", target.TrainingTarget),
                Dec("@Capa", target.CapaTarget),
                Dec("@Investigation", target.InvestigationTarget),
                Dec("@Medical", target.MedicalTarget),
                new SqlParameter("@Commitment", SqlDbType.NVarChar, 200) { Value = Clean(target.Commitment, 200) }
            };
            foreach (var field in Fields)
                parameters.Add(Dec("@" + field.Key, data.Get(field.Key)));

            string sets = string.Join(", ", Fields.Select(f => f.Key + " = @" + f.Key));
            string values = string.Join(", ", Fields.Select(f => "@" + f.Key));
            db.GetTableFromQuery(
                "SET XACT_ABORT ON; BEGIN TRANSACTION; " +
                "UPDATE dbo.HsePerformanceMonthly SET " + sets + ", LastLtiDate = @LastLtiDate, ScoreInspection = @Score, Remarks = @Remarks, " +
                "UpdatedBy = @User, UpdatedDate = GETDATE() WHERE PeriodYear = @Year AND PeriodMonth = @Month; " +
                "IF @@ROWCOUNT = 0 INSERT dbo.HsePerformanceMonthly (PeriodYear, PeriodMonth, " + Columns + ", LastLtiDate, ScoreInspection, Remarks, CreatedBy) " +
                "VALUES (@Year, @Month, " + values + ", @LastLtiDate, @Score, @Remarks, @User); " +
                "UPDATE dbo.HsePerformanceTarget SET RateBaseHours = @RateBase, LtifrTarget = @Ltifr, TrifrTarget = @Trifr, PpeTarget = @Ppe, " +
                "TrainingTarget = @Training, CapaTarget = @Capa, InvestigationTarget = @Investigation, MedicalTarget = @Medical, Commitment = @Commitment, " +
                "UpdatedBy = @User, UpdatedDate = GETDATE() WHERE PeriodYear = @Year; " +
                "IF @@ROWCOUNT = 0 INSERT dbo.HsePerformanceTarget (PeriodYear, RateBaseHours, LtifrTarget, TrifrTarget, PpeTarget, TrainingTarget, CapaTarget, InvestigationTarget, MedicalTarget, Commitment, UpdatedBy, UpdatedDate) " +
                "VALUES (@Year, @RateBase, @Ltifr, @Trifr, @Ppe, @Training, @Capa, @Investigation, @Medical, @Commitment, @User, GETDATE()); " +
                "COMMIT TRANSACTION;",
                parameters.ToArray());
        }

        // MONTH = the selected month only; YTD = January up to the selected month.
        public HseReport GetReport(int year, int month, string mode, DateTime today)
        {
            var report = new HseReport
            {
                Year = year,
                Month = month,
                Mode = string.Equals(mode, "YTD", StringComparison.OrdinalIgnoreCase) ? "YTD" : "MONTH"
            };
            string monthName = new DateTime(year, month, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture);
            report.PeriodText = report.Mode == "YTD" ? "January - " + monthName + " (year to date)" : monthName;

            try
            {
                report.Months = GetYear(year);
                report.Target = GetTarget(year);
            }
            catch (SqlException ex) when (IsMissingTable(ex))
            {
                report.TablesMissing = true;
                return report;
            }

            var selected = report.Months
                .Where(m => report.Mode == "YTD" ? m.Month <= month : m.Month == month)
                .OrderBy(m => m.Month)
                .ToList();
            report.MonthsWithData = selected.Count;
            report.HasData = selected.Count > 0;

            for (int i = 0; i < Fields.Count; i++)
            {
                var field = Fields[i];
                var values = selected.Where(m => m.Get(field.Key).HasValue).Select(m => m.Get(field.Key).Value).ToList();
                if (values.Count == 0)
                    report.Values[i] = null;
                else if (field.Agg == "Latest")
                    report.Values[i] = values.Last();
                else if (field.Agg == "Avg")
                    report.Values[i] = Math.Round(values.Average(), 1);
                else
                    report.Values[i] = values.Sum();
            }

            decimal? hours = report.Value("TotalManhours");
            if (hours.HasValue && hours.Value > 0)
            {
                decimal rateBase = report.Target.RateBase;
                decimal? lti = report.Value("LostTimeInjuries");
                decimal? tri = report.Value("RecordableInjuries");
                if (lti.HasValue)
                    report.Ltifr = Math.Round(lti.Value * rateBase / hours.Value, 2);
                if (tri.HasValue)
                    report.Trifr = Math.Round(tri.Value * rateBase / hours.Value, 2);
            }

            report.CapaClosure = Ratio(report.Value("CapaClosed"), report.Value("CapaRaised"));
            report.InvestigationClosure = Ratio(report.Value("InvestigationsClosed"), report.Value("IncidentsReported"));
            report.AuditClosure = Ratio(report.Value("AuditFindingsClosed"), report.Value("AuditFindings"));
            report.ToolboxCompliance = Ratio(report.Value("ToolboxTalks"), report.Value("ToolboxTalksPlanned"));
            report.InspectionCompliance = Ratio(report.Value("SafetyInspections"), report.Value("SafetyInspectionsPlanned"));

            // Days without LTI: counted up to the end of the selected month (or today when earlier),
            // from the latest last-LTI date entered up to that month; otherwise the manual figure.
            DateTime monthEnd = new DateTime(year, month, DateTime.DaysInMonth(year, month));
            report.AsOfDate = today.Date < monthEnd ? today.Date : monthEnd;
            var upToMonth = report.Months.Where(m => m.Month <= month).OrderBy(m => m.Month).ToList();

            // Trend: the six months ending with the selected month (the previous year is read when needed).
            var history = new List<HseMonth>(report.Months);
            if (month < 6)
            {
                try { history.AddRange(GetYear(year - 1)); }
                catch (SqlException ex) when (IsMissingTable(ex)) { }
            }
            report.DaysWithoutLti = DaysWithoutLti(history, year, month, report.AsOfDate);
            for (int back = 5; back >= 0; back--)
            {
                DateTime point = new DateTime(year, month, 1).AddMonths(-back);
                DateTime pointEnd = point.AddMonths(1).AddDays(-1);
                DateTime asOf = today.Date < pointEnd ? today.Date : pointEnd;
                var row = history.FirstOrDefault(m => m.Year == point.Year && m.Month == point.Month);
                report.Trend.Add(new HseTrendPoint
                {
                    Month = point,
                    DaysWithoutLti = row == null || point > today.Date ? (int?)null : DaysWithoutLti(history, point.Year, point.Month, asOf),
                    PpeCompliance = row == null ? null : row.Get("PpeCompliance")
                });
            }

            var score = upToMonth.LastOrDefault(m => !string.IsNullOrWhiteSpace(m.ScoreInspection));
            if (score != null)
            {
                report.ScoreQuarter = "Q" + ((score.Month - 1) / 3 + 1);
                report.ScoreStatus = score.ScoreInspection.Trim();
            }

            report.Remarks = selected.LastOrDefault(m => !string.IsNullOrWhiteSpace(m.Remarks))?.Remarks;
            return report;
        }

        // Days from the latest last-LTI date entered up to the given month (only dates on or before asOf);
        // when no date is entered, the manual "days without LTI" of the latest month that has one.
        private static int? DaysWithoutLti(List<HseMonth> history, int year, int month, DateTime asOf)
        {
            var upTo = history
                .Where(m => m.Year < year || (m.Year == year && m.Month <= month))
                .OrderBy(m => m.Year).ThenBy(m => m.Month)
                .ToList();
            var dates = upTo.Where(m => m.LastLtiDate.HasValue && m.LastLtiDate.Value <= asOf).Select(m => m.LastLtiDate.Value).ToList();
            if (dates.Count > 0)
                return (asOf - dates.Max()).Days;
            var manual = upTo.LastOrDefault(m => m.Get("DaysWithoutLti").HasValue);
            return manual == null ? (int?)null : (int)manual.Get("DaysWithoutLti").Value;
        }

        private static decimal? Ratio(decimal? part, decimal? whole)
        {
            if (!part.HasValue || !whole.HasValue)
                return null;
            if (whole.Value <= 0)
                return null;
            return Math.Round(part.Value * 100m / whole.Value, 1);
        }

        private static SqlParameter Dec(string name, decimal? value)
        {
            return new SqlParameter(name, SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = (object)value ?? DBNull.Value };
        }

        private static object Clean(string text, int max)
        {
            if (string.IsNullOrWhiteSpace(text))
                return DBNull.Value;
            text = text.Trim();
            return max > 0 && text.Length > max ? text.Substring(0, max) : text;
        }
    }
}
