using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text;
using WebAPICode.Helpers;

namespace BAL.Repositories
{
    // One indicator (row) of the EHSS Monthly Performance report.
    public class EhssIndicator
    {
        public string Key { get; set; }
        public string Section { get; set; }        // "SH" = Safety & Health, "SF" = Security, Fire & Emergency, "RT" = Radiation Task Management
        public string Label { get; set; }
        public string Kind { get; set; }           // count | number | rate | text | note
        public bool HigherIsBetter { get; set; }
        public bool ShowVariance { get; set; }
        public bool ShowTarget { get; set; }
        public bool AddsToYtd { get; set; }        // YTD = previous month YTD + current month
        public bool ShowTrend { get; set; }
        public string DefaultTarget { get; set; }
    }

    // What the user enters for one indicator and month.
    public class EhssEntry
    {
        public string Key { get; set; }
        public string Target { get; set; }
        public string Previous { get; set; }       // optional override; normally taken from last month
        public string Current { get; set; }
        public string Ytd { get; set; }            // optional override; normally calculated
        public string Trend { get; set; }          // G, A, R, N (none) or empty = auto
        public string Annual { get; set; }         // G, A, R, N (none) or empty = auto
        public string Remarks { get; set; }
    }

    // One calculated report line.
    public class EhssReportLine
    {
        public EhssIndicator Indicator { get; set; }
        public EhssEntry Entry { get; set; }
        public string Target { get; set; }
        public string Previous { get; set; }
        public string Current { get; set; }
        public string Variance { get; set; }
        public string Ytd { get; set; }
        public string TrendStatus { get; set; }    // G, A, R or empty
        public string AnnualStatus { get; set; }   // G, A, R or empty
        public string AutoPrevious { get; set; }
        public string AutoYtd { get; set; }
        public string AutoTrend { get; set; }
        public string AutoAnnual { get; set; }
        public string Remarks { get; set; }
    }

    public class EhssMonthlyReport
    {
        public DateTime Month { get; set; }
        public bool HasData { get; set; }
        public bool TableMissing { get; set; }
        public string LastUpdatedBy { get; set; }
        public DateTime? LastUpdatedUtc { get; set; }
        public List<EhssReportLine> Lines { get; set; } = new List<EhssReportLine>();
    }

    public class EhssMonthlyRepository
    {
        private readonly DBHelper db = new DBHelper();

        public static readonly IReadOnlyList<EhssIndicator> Indicators = new List<EhssIndicator>
        {
            Count("LTI", "SH", "Lost Time Injuries", false, "0"),
            Count("RWC", "SH", "Restricted Work cases", false, "0"),
            Count("MTC", "SH", "Medical Treatment cases", false, "0"),
            new EhssIndicator { Key = "MANHRS", Section = "SH", Label = "Man-hours worked YTD", Kind = "number", ShowTarget = false, ShowVariance = false, AddsToYtd = false, ShowTrend = false, DefaultTarget = "" },
            new EhssIndicator { Key = "TRIFR", Section = "SH", Label = "TRIFR", Kind = "rate", ShowTarget = true, ShowVariance = false, AddsToYtd = false, ShowTrend = false, DefaultTarget = "0" },
            new EhssIndicator { Key = "LTIFR", Section = "SH", Label = "LTIFR", Kind = "rate", ShowTarget = true, ShowVariance = false, AddsToYtd = false, ShowTrend = false, DefaultTarget = "0" },
            new EhssIndicator { Key = "LWALK", Section = "SH", Label = "Leadership walk attendance (Accommodation)", Kind = "text", HigherIsBetter = true, ShowTarget = true, ShowVariance = false, AddsToYtd = false, ShowTrend = true, DefaultTarget = "100%" },
            Count("LSR", "SH", "LSR Breaches", false, "0"),
            new EhssIndicator { Key = "MED", Section = "SH", Label = "Periodical Medical Examinations", Kind = "note" },

            Count("SEC", "SF", "Security incidents/ breaches", false, "0"),
            Count("FIRE", "SF", "Fire incidents", false, "0"),
            Count("DRILL", "SF", "Emergency drills conducted", true, "25"),
            Count("FSF", "SF", "Fire system failure", false, "0"),

            Count("TLD", "RT", "TLD reading", true, "4"),
            Count("RAD", "RT", "Radiation Survey of workplace around 6 sources", true, "12")
        };

        private static EhssIndicator Count(string key, string section, string label, bool higherIsBetter, string target)
        {
            return new EhssIndicator
            {
                Key = key, Section = section, Label = label, Kind = "count", HigherIsBetter = higherIsBetter,
                ShowTarget = true, ShowVariance = true, AddsToYtd = true, ShowTrend = true, DefaultTarget = target
            };
        }

        // ---------------------------------------------------------------- data access

        private Dictionary<DateTime, Dictionary<string, EhssEntry>> Load(DateTime from, DateTime to,
            out string lastUser, out DateTime? lastUtc, DateTime lastMonth)
        {
            const string query = @"
SELECT ReportMonth, IndicatorKey, TargetText, PreviousText, CurrentText, YtdText,
       TrendStatus, AnnualStatus, Remarks, UpdatedBy, UpdatedUtc
FROM dbo.EhssMonthlyInput
WHERE ReportMonth BETWEEN @From AND @To;";

            var table = db.GetTableFromQuery(query,
                new SqlParameter("@From", SqlDbType.Date) { Value = from },
                new SqlParameter("@To", SqlDbType.Date) { Value = to });

            var result = new Dictionary<DateTime, Dictionary<string, EhssEntry>>();
            lastUser = null;
            lastUtc = null;
            foreach (DataRow row in table.Rows)
            {
                var month = ((DateTime)row["ReportMonth"]).Date;
                Dictionary<string, EhssEntry> entries;
                if (!result.TryGetValue(month, out entries))
                    result[month] = entries = new Dictionary<string, EhssEntry>(StringComparer.OrdinalIgnoreCase);

                var key = Convert.ToString(row["IndicatorKey"]).Trim();
                entries[key] = new EhssEntry
                {
                    Key = key,
                    Target = Text(row["TargetText"]),
                    Previous = Text(row["PreviousText"]),
                    Current = Text(row["CurrentText"]),
                    Ytd = Text(row["YtdText"]),
                    Trend = Text(row["TrendStatus"]),
                    Annual = Text(row["AnnualStatus"]),
                    Remarks = Text(row["Remarks"])
                };

                if (month == lastMonth)
                {
                    var updated = (DateTime)row["UpdatedUtc"];
                    if (!lastUtc.HasValue || updated > lastUtc.Value)
                    {
                        lastUtc = updated;
                        lastUser = Convert.ToString(row["UpdatedBy"]);
                    }
                }
            }

            return result;
        }

        public void Save(DateTime month, IEnumerable<EhssEntry> entries, string userName)
        {
            var list = entries.Where(e => Indicators.Any(i => i.Key == e.Key)).ToList();
            if (list.Count == 0)
                return;

            var sql = new StringBuilder("SET XACT_ABORT ON;\nBEGIN TRANSACTION;\n");
            var parameters = new List<SqlParameter>
            {
                new SqlParameter("@Month", SqlDbType.Date) { Value = month },
                new SqlParameter("@User", SqlDbType.NVarChar, 256) { Value = userName ?? "" }
            };

            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                string p = "@p" + i + "_";
                sql.AppendFormat(@"
UPDATE dbo.EhssMonthlyInput WITH (UPDLOCK, SERIALIZABLE)
SET TargetText = {0}T, PreviousText = {0}P, CurrentText = {0}C, YtdText = {0}Y,
    TrendStatus = {0}TS, AnnualStatus = {0}AS, Remarks = {0}R, UpdatedBy = @User, UpdatedUtc = SYSUTCDATETIME()
WHERE ReportMonth = @Month AND IndicatorKey = {0}K;
IF @@ROWCOUNT = 0
    INSERT dbo.EhssMonthlyInput (ReportMonth, IndicatorKey, TargetText, PreviousText, CurrentText, YtdText,
        TrendStatus, AnnualStatus, Remarks, UpdatedBy, UpdatedUtc)
    VALUES (@Month, {0}K, {0}T, {0}P, {0}C, {0}Y, {0}TS, {0}AS, {0}R, @User, SYSUTCDATETIME());
", p);

                parameters.Add(new SqlParameter(p + "K", SqlDbType.VarChar, 20) { Value = e.Key });
                parameters.Add(Param(p + "T", e.Target, 100));
                parameters.Add(Param(p + "P", e.Previous, 100));
                parameters.Add(Param(p + "C", e.Current, 200));
                parameters.Add(Param(p + "Y", e.Ytd, 100));
                parameters.Add(Param(p + "TS", Status(e.Trend), 1));
                parameters.Add(Param(p + "AS", Status(e.Annual), 1));
                parameters.Add(Param(p + "R", e.Remarks, 2000));
            }

            sql.Append("\nCOMMIT TRANSACTION;");
            db.GetTableFromQuery(sql.ToString(), parameters.ToArray());
        }

        private static SqlParameter Param(string name, string value, int size)
        {
            value = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            if (value != null && value.Length > size)
                value = value.Substring(0, size);
            return new SqlParameter(name, SqlDbType.NVarChar, size) { Value = (object)value ?? DBNull.Value };
        }

        private static string Status(string value)
        {
            value = (value ?? "").Trim().ToUpperInvariant();
            return value == "G" || value == "A" || value == "R" || value == "N" ? value : null;
        }

        private static string Text(object value)
        {
            return value == null || value == DBNull.Value ? null : Convert.ToString(value);
        }

        // ---------------------------------------------------------------- report

        public EhssMonthlyReport GetReport(DateTime month)
        {
            month = new DateTime(month.Year, month.Month, 1);
            var report = new EhssMonthlyReport { Month = month };

            Dictionary<DateTime, Dictionary<string, EhssEntry>> data;
            string lastUser;
            DateTime? lastUtc;
            try
            {
                // previous December is needed for January's "previous month"
                data = Load(new DateTime(month.Year - 1, 12, 1), month, out lastUser, out lastUtc, month);
            }
            catch (SqlException ex) when (ex.Number == 208) // invalid object name: table not created yet
            {
                report.TableMissing = true;
                data = new Dictionary<DateTime, Dictionary<string, EhssEntry>>();
                lastUser = null;
                lastUtc = null;
            }

            report.LastUpdatedBy = lastUser;
            report.LastUpdatedUtc = lastUtc;
            report.HasData = data.ContainsKey(month);

            // effective YTD per indicator, month by month from January
            var ytdByKey = new Dictionary<string, decimal?>(StringComparer.OrdinalIgnoreCase);
            var currentByKey = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var prevDecember = Entries(data, new DateTime(month.Year - 1, 12, 1));
            foreach (var indicator in Indicators)
                currentByKey[indicator.Key] = Get(prevDecember, indicator.Key)?.Current;

            for (var m = new DateTime(month.Year, 1, 1); m <= month; m = m.AddMonths(1))
            {
                var entries = Entries(data, m);
                bool isReportMonth = m == month;

                foreach (var indicator in Indicators)
                {
                    var entry = Get(entries, indicator.Key);
                    string previousCurrent;
                    currentByKey.TryGetValue(indicator.Key, out previousCurrent);
                    decimal? previousYtd;
                    ytdByKey.TryGetValue(indicator.Key, out previousYtd);

                    decimal? currentNumber = Number(entry?.Current);
                    decimal? autoYtd = null;
                    if (indicator.AddsToYtd && currentNumber.HasValue)
                        autoYtd = m.Month == 1 ? currentNumber : (previousYtd.HasValue ? previousYtd + currentNumber : (decimal?)null);

                    decimal? effectiveYtd = Number(entry?.Ytd) ?? autoYtd;

                    if (isReportMonth)
                        report.Lines.Add(BuildLine(indicator, entry, previousCurrent, autoYtd, effectiveYtd, month));

                    ytdByKey[indicator.Key] = effectiveYtd;
                    currentByKey[indicator.Key] = entry?.Current;
                }
            }

            return report;
        }

        private static EhssReportLine BuildLine(EhssIndicator indicator, EhssEntry entry, string previousCurrent,
            decimal? autoYtd, decimal? effectiveYtd, DateTime month)
        {
            entry = entry ?? new EhssEntry { Key = indicator.Key };
            var line = new EhssReportLine
            {
                Indicator = indicator,
                Entry = entry,
                Target = string.IsNullOrWhiteSpace(entry.Target) ? indicator.DefaultTarget : entry.Target,
                AutoPrevious = previousCurrent,
                Current = entry.Current,
                AutoYtd = autoYtd.HasValue ? Format(autoYtd.Value) : null,
                Remarks = entry.Remarks
            };

            line.Previous = string.IsNullOrWhiteSpace(entry.Previous) ? previousCurrent : entry.Previous;
            line.Ytd = string.IsNullOrWhiteSpace(entry.Ytd) ? line.AutoYtd : entry.Ytd;

            decimal? previous = Number(line.Previous);
            decimal? current = Number(line.Current);
            if (indicator.ShowVariance)
                line.Variance = previous.HasValue && current.HasValue ? Format(current.Value - previous.Value) : "-";

            // automatic traffic lights (can be overridden on the input page)
            if (indicator.ShowTrend && previous.HasValue && current.HasValue)
            {
                bool better = indicator.HigherIsBetter ? current >= previous : current <= previous;
                line.AutoTrend = better ? "G" : "R";
            }

            decimal? target = Number(line.Target);
            if (indicator.Kind == "count" && target.HasValue && effectiveYtd.HasValue)
            {
                if (indicator.HigherIsBetter)
                {
                    decimal dueByNow = target.Value * month.Month / 12m;
                    line.AutoAnnual = effectiveYtd >= dueByNow ? "G" : (effectiveYtd >= dueByNow * 0.8m ? "A" : "R");
                }
                else
                {
                    line.AutoAnnual = effectiveYtd <= target ? "G" : "R";
                }
            }
            else if (indicator.Kind == "rate" && target.HasValue && Number(line.Ytd).HasValue)
            {
                line.AutoAnnual = Number(line.Ytd) <= target ? "G" : "R";
            }

            line.TrendStatus = Resolve(entry.Trend, line.AutoTrend);
            line.AnnualStatus = Resolve(entry.Annual, line.AutoAnnual);
            return line;
        }

        private static string Resolve(string chosen, string auto)
        {
            chosen = Status(chosen);
            if (chosen == "N")
                return "";
            return chosen ?? auto ?? "";
        }

        private static Dictionary<string, EhssEntry> Entries(Dictionary<DateTime, Dictionary<string, EhssEntry>> data, DateTime month)
        {
            Dictionary<string, EhssEntry> entries;
            return data.TryGetValue(month, out entries) ? entries : null;
        }

        private static EhssEntry Get(Dictionary<string, EhssEntry> entries, string key)
        {
            EhssEntry entry;
            return entries != null && entries.TryGetValue(key, out entry) ? entry : null;
        }

        public static decimal? Number(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;
            decimal value;
            var cleaned = text.Trim().Replace(",", "");
            return decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out value) ? value : (decimal?)null;
        }

        public static string Format(decimal value)
        {
            return value == decimal.Truncate(value)
                ? value.ToString("#,##0", CultureInfo.InvariantCulture)
                : value.ToString("#,##0.##", CultureInfo.InvariantCulture);
        }
    }
}
