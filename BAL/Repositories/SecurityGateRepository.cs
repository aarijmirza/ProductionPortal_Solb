using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using WebAPICode.Helpers;

namespace BAL.Repositories
{
    public class SecurityGateField
    {
        public string Key { get; set; }
        public string Label { get; set; }
        public string Group { get; set; }     // Headline, Movement, Security
    }

    public class SecurityGateMonth
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public bool Exists { get; set; }
        private readonly Dictionary<string, int?> values = new Dictionary<string, int?>();
        public string KeyHighlight { get; set; }
        public string Remarks { get; set; }
        public string UpdatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }

        public int? Get(string key)
        {
            int? value;
            return values.TryGetValue(key, out value) ? value : null;
        }

        public void Set(string key, int? value)
        {
            values[key] = value;
        }
    }

    public class SecurityGateReport
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public string Mode { get; set; }        // MONTH or YTD
        public string PeriodText { get; set; }
        public bool TablesMissing { get; set; }
        public bool HasData { get; set; }
        public int MonthsWithData { get; set; }
        public List<SecurityGateMonth> Months { get; set; } = new List<SecurityGateMonth>();
        public int?[] Totals { get; set; } = new int?[SecurityGateRepository.Fields.Count];
        public string KeyHighlight { get; set; }
        public string Remarks { get; set; }

        public int? Total(string key)
        {
            int index = SecurityGateRepository.Fields.FindIndex(f => f.Key == key);
            return index < 0 ? null : Totals[index];
        }

        public string Show(string key)
        {
            var value = Total(key);
            return value.HasValue ? value.Value.ToString("#,##0", CultureInfo.InvariantCulture) : "-";
        }
    }

    public class SecurityGateRepository
    {
        private readonly DBHelper db = new DBHelper();

        public static readonly List<SecurityGateField> Fields = new List<SecurityGateField>
        {
            new SecurityGateField { Key = "TrucksDispatched", Label = "Trucks Dispatched", Group = "Headline" },
            new SecurityGateField { Key = "TruckEntries", Label = "Truck Entries", Group = "Headline" },
            new SecurityGateField { Key = "Visitors", Label = "Visitors", Group = "Headline" },
            new SecurityGateField { Key = "Contractors", Label = "Contractors", Group = "Headline" },
            new SecurityGateField { Key = "BilletEntries", Label = "Billet Entries", Group = "Movement" },
            new SecurityGateField { Key = "ScrapEntries", Label = "Scrap Entries", Group = "Movement" },
            new SecurityGateField { Key = "LimeEntries", Label = "Lime Entries", Group = "Movement" },
            new SecurityGateField { Key = "LpgEntries", Label = "LPG Entries", Group = "Movement" },
            new SecurityGateField { Key = "SecurityViolations", Label = "Security violations issued", Group = "Security" },
            new SecurityGateField { Key = "IdCardsIssued", Label = "ID cards issued", Group = "Security" },
            new SecurityGateField { Key = "SecurityPatrols", Label = "Security patrols", Group = "Security" },
            new SecurityGateField { Key = "SecurityIncidents", Label = "Security / traffic incidents", Group = "Security" }
        };

        private static string Columns => string.Join(", ", Fields.Select(f => f.Key));

        public static bool IsMissingTable(SqlException ex) => ex.Number == 208;

        public List<SecurityGateMonth> GetYear(int year)
        {
            var table = db.GetTableFromQuery(
                "SELECT PeriodYear, PeriodMonth, " + Columns + ", KeyHighlight, Remarks, UpdatedBy, UpdatedDate, CreatedBy, CreatedDate " +
                "FROM dbo.SecurityGateMonthly WHERE PeriodYear = @Year ORDER BY PeriodMonth;",
                new SqlParameter("@Year", SqlDbType.Int) { Value = year });

            var list = new List<SecurityGateMonth>();
            foreach (DataRow row in table.Rows)
            {
                var month = new SecurityGateMonth
                {
                    Year = year,
                    Month = Convert.ToInt32(row["PeriodMonth"]),
                    Exists = true,
                    KeyHighlight = row["KeyHighlight"] == DBNull.Value ? null : Convert.ToString(row["KeyHighlight"]),
                    Remarks = row["Remarks"] == DBNull.Value ? null : Convert.ToString(row["Remarks"]),
                    UpdatedBy = Convert.ToString(row["UpdatedBy"] == DBNull.Value ? row["CreatedBy"] : row["UpdatedBy"]),
                    UpdatedDate = row["UpdatedDate"] != DBNull.Value ? Convert.ToDateTime(row["UpdatedDate"]) :
                        row["CreatedDate"] != DBNull.Value ? Convert.ToDateTime(row["CreatedDate"]) : (DateTime?)null
                };
                foreach (var field in Fields)
                    month.Set(field.Key, row[field.Key] == DBNull.Value ? (int?)null : Convert.ToInt32(row[field.Key]));
                list.Add(month);
            }
            return list;
        }

        public SecurityGateMonth GetMonth(int year, int month)
        {
            return GetYear(year).FirstOrDefault(m => m.Month == month)
                ?? new SecurityGateMonth { Year = year, Month = month };
        }

        public void Save(SecurityGateMonth data, string user)
        {
            var parameters = new List<SqlParameter>
            {
                new SqlParameter("@Year", SqlDbType.Int) { Value = data.Year },
                new SqlParameter("@Month", SqlDbType.TinyInt) { Value = data.Month },
                new SqlParameter("@Highlight", SqlDbType.NVarChar, 500) { Value = Clean(data.KeyHighlight, 500) },
                new SqlParameter("@Remarks", SqlDbType.NVarChar, -1) { Value = Clean(data.Remarks, 0) },
                new SqlParameter("@User", SqlDbType.NVarChar, 100) { Value = (object)user ?? DBNull.Value }
            };
            foreach (var field in Fields)
                parameters.Add(new SqlParameter("@" + field.Key, SqlDbType.Int) { Value = (object)data.Get(field.Key) ?? DBNull.Value });

            string sets = string.Join(", ", Fields.Select(f => f.Key + " = @" + f.Key));
            string values = string.Join(", ", Fields.Select(f => "@" + f.Key));
            db.GetTableFromQuery(
                "UPDATE dbo.SecurityGateMonthly SET " + sets + ", KeyHighlight = @Highlight, Remarks = @Remarks, UpdatedBy = @User, UpdatedDate = GETDATE() " +
                "WHERE PeriodYear = @Year AND PeriodMonth = @Month; " +
                "IF @@ROWCOUNT = 0 INSERT dbo.SecurityGateMonthly (PeriodYear, PeriodMonth, " + Columns + ", KeyHighlight, Remarks, CreatedBy) " +
                "VALUES (@Year, @Month, " + values + ", @Highlight, @Remarks, @User);",
                parameters.ToArray());
        }

        // MONTH = the selected month only; YTD = January up to the selected month.
        public SecurityGateReport GetReport(int year, int month, string mode)
        {
            var report = new SecurityGateReport
            {
                Year = year,
                Month = month,
                Mode = string.Equals(mode, "YTD", StringComparison.OrdinalIgnoreCase) ? "YTD" : "MONTH"
            };
            string monthName = new DateTime(year, month, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture);
            report.PeriodText = report.Mode == "YTD"
                ? "January - " + monthName + " (year to date)"
                : monthName;

            try
            {
                report.Months = GetYear(year);
            }
            catch (SqlException ex) when (IsMissingTable(ex))
            {
                report.TablesMissing = true;
                return report;
            }

            var selected = report.Months.Where(m => report.Mode == "YTD" ? m.Month <= month : m.Month == month).ToList();
            report.MonthsWithData = selected.Count;
            report.HasData = selected.Count > 0;
            for (int i = 0; i < Fields.Count; i++)
            {
                var values = selected.Select(m => m.Get(Fields[i].Key)).Where(v => v.HasValue).Select(v => v.Value).ToList();
                report.Totals[i] = values.Count == 0 ? (int?)null : values.Sum();
            }

            var current = selected.FirstOrDefault(m => m.Month == month);
            report.Remarks = current?.Remarks;
            report.KeyHighlight = report.Mode == "MONTH" && !string.IsNullOrWhiteSpace(current?.KeyHighlight)
                ? current.KeyHighlight
                : AutoHighlight(report);
            return report;
        }

        private static string AutoHighlight(SecurityGateReport report)
        {
            if (!report.HasData)
                return "";
            var parts = new List<string>();
            var incidents = report.Total("SecurityIncidents");
            var patrols = report.Total("SecurityPatrols");
            if (incidents.HasValue)
                parts.Add(incidents.Value.ToString("#,##0", CultureInfo.InvariantCulture) + " SECURITY / TRAFFIC INCIDENTS");
            if (patrols.HasValue)
                parts.Add(patrols.Value.ToString("#,##0", CultureInfo.InvariantCulture) + " SECURITY PATROLS");
            return string.Join("  \u2022  ", parts);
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
