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
    // Medical Clinic monthly report (EHSS)
    public class ClinicLine
    {
        public string Category { get; set; }   // EXT, DEPT, SICK, DIAG, REF, STOCK, IMPR, TRAIN, PLAN
        public int SortNo { get; set; }
        public string Company { get; set; }
        public string ItemName { get; set; }
        public decimal? Num1 { get; set; }
        public decimal? Num2 { get; set; }
        public decimal? Num3 { get; set; }
        public string Text1 { get; set; }
    }

    public class ClinicMonth
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public bool Exists { get; set; }
        public int? Doctors { get; set; }
        public int? MedRecord { get; set; }
        public int? Nurses { get; set; }
        public string FirstAidChecked { get; set; }
        public int? ShiftGeneral { get; set; }
        public int? ShiftLongMorning { get; set; }
        public int? ShiftLongNight { get; set; }
        public string AwarenessCampaign { get; set; }
        public int? PrMonth { get; set; }
        public int? PrYtd { get; set; }
        public int? PrComplete { get; set; }
        public decimal? WasteKg { get; set; }
        public string DisposalFacility { get; set; }
        public int? Referred { get; set; }
        public int? IncidentHigh { get; set; }
        public int? IncidentMedium { get; set; }
        public int? IncidentLow { get; set; }
        public int? IncidentNearMiss { get; set; }
        public int? InjuryBurn { get; set; }
        public int? InjuryWound { get; set; }
        public int? InjuryEye { get; set; }
        public int? InjuryFracture { get; set; }
        public int? InjuryElectric { get; set; }
        public string SpecialNote { get; set; }
        public string UpdatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public List<ClinicLine> Lines { get; set; } = new List<ClinicLine>();

        public List<ClinicLine> Of(string category) =>
            Lines.Where(l => l.Category == category).OrderBy(l => l.SortNo).ToList();

        public decimal Sum(string category, int column) =>
            Of(category).Sum(l => (column == 1 ? l.Num1 : column == 2 ? l.Num2 : l.Num3) ?? 0m);

        public decimal TotalVisits => Sum("EXT", 1) + Sum("DEPT", 1);
        public int? PrIncomplete => PrYtd.HasValue ? PrYtd - (PrComplete ?? 0) : (int?)null;
    }

    public class ClinicReport
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public bool TablesMissing { get; set; }
        public ClinicMonth Current { get; set; }
        public List<ClinicMonth> Months { get; set; } = new List<ClinicMonth>();   // January up to the selected month

        public string MonthName => new DateTime(Year, Month, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture);
        public string MonthShort => new DateTime(Year, Month, 1).ToString("MMM", CultureInfo.InvariantCulture);

        public decimal YtdVisits => Months.Sum(m => m.TotalVisits);
        public decimal YtdExternal => Months.Sum(m => m.Sum("EXT", 1));
        public decimal YtdWaste => Months.Sum(m => m.WasteKg ?? 0m);
        public decimal YtdReferred => Months.Sum(m => (decimal)(m.Referred ?? 0));

        // YTD of a department (same company and name) for column 1 visits, 2 sick employees, 3 sick days.
        public decimal YtdDept(string company, string name, int column) =>
            Months.SelectMany(m => m.Of("DEPT"))
                  .Where(l => Same(l.Company, company) && Same(l.ItemName, name))
                  .Sum(l => (column == 1 ? l.Num1 : column == 2 ? l.Num2 : l.Num3) ?? 0m);

        public decimal YtdDeptTotal(string company, int column) =>
            Months.SelectMany(m => m.Of("DEPT"))
                  .Where(l => company == null || Same(l.Company, company))
                  .Sum(l => (column == 1 ? l.Num1 : column == 2 ? l.Num2 : l.Num3) ?? 0m);

        public decimal YtdDiag(string name) =>
            Months.SelectMany(m => m.Of("DIAG")).Where(l => Same(l.ItemName, name)).Sum(l => l.Num1 ?? 0m);

        private static bool Same(string a, string b) =>
            string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);

        public static string N(decimal? value) =>
            value.HasValue ? value.Value.ToString("#,##0.##", CultureInfo.InvariantCulture) : "-";

        public static string N(int? value) =>
            value.HasValue ? value.Value.ToString("#,##0", CultureInfo.InvariantCulture) : "-";
    }

    public class ClinicMonthlyRepository
    {
        private readonly DBHelper db = new DBHelper();

        public static readonly string[] Categories = { "EXT", "DEPT", "SICK", "DIAG", "REF", "STOCK", "IMPR", "TRAIN", "PLAN" };

        public static bool IsMissingTable(SqlException ex) => ex.Number == 208;

        private const string HeaderColumns =
            "Doctors, MedRecord, Nurses, FirstAidChecked, ShiftGeneral, ShiftLongMorning, ShiftLongNight, AwarenessCampaign, " +
            "PrMonth, PrYtd, PrComplete, WasteKg, DisposalFacility, Referred, IncidentHigh, IncidentMedium, IncidentLow, IncidentNearMiss, " +
            "InjuryBurn, InjuryWound, InjuryEye, InjuryFracture, InjuryElectric, SpecialNote";

        public List<ClinicMonth> GetYear(int year, int upToMonth = 12)
        {
            var header = db.GetTableFromQuery(
                "SELECT PeriodYear, PeriodMonth, " + HeaderColumns + ", CreatedBy, CreatedDate, UpdatedBy, UpdatedDate " +
                "FROM dbo.ClinicMonthly WHERE PeriodYear = @Year AND PeriodMonth <= @Month ORDER BY PeriodMonth;",
                new SqlParameter("@Year", SqlDbType.Int) { Value = year },
                new SqlParameter("@Month", SqlDbType.Int) { Value = upToMonth });

            var months = header.Rows.Cast<DataRow>().Select(ReadMonth).ToList();
            if (months.Count == 0)
                return months;

            var lines = db.GetTableFromQuery(
                "SELECT PeriodMonth, Category, SortNo, Company, ItemName, Num1, Num2, Num3, Text1 FROM dbo.ClinicMonthlyLine " +
                "WHERE PeriodYear = @Year AND PeriodMonth <= @Month ORDER BY PeriodMonth, Category, SortNo, LineID;",
                new SqlParameter("@Year", SqlDbType.Int) { Value = year },
                new SqlParameter("@Month", SqlDbType.Int) { Value = upToMonth });

            var byMonth = months.ToDictionary(m => m.Month);
            foreach (DataRow row in lines.Rows)
            {
                ClinicMonth month;
                if (!byMonth.TryGetValue(Convert.ToInt32(row["PeriodMonth"]), out month))
                    continue;
                month.Lines.Add(new ClinicLine
                {
                    Category = Str(row["Category"]),
                    SortNo = Convert.ToInt32(row["SortNo"]),
                    Company = Str(row["Company"]),
                    ItemName = Str(row["ItemName"]),
                    Num1 = Dec(row["Num1"]),
                    Num2 = Dec(row["Num2"]),
                    Num3 = Dec(row["Num3"]),
                    Text1 = Str(row["Text1"])
                });
            }
            return months;
        }

        public ClinicReport GetReport(int year, int month)
        {
            var report = new ClinicReport { Year = year, Month = month };
            try
            {
                report.Months = GetYear(year, month);
            }
            catch (SqlException ex) when (IsMissingTable(ex))
            {
                report.TablesMissing = true;
                report.Current = new ClinicMonth { Year = year, Month = month };
                return report;
            }
            report.Current = report.Months.FirstOrDefault(m => m.Month == month) ?? new ClinicMonth { Year = year, Month = month };
            return report;
        }

        // The month to edit. A month not saved yet starts with the rows (names only) and staff
        // figures of the latest earlier month, so the user only types the new numbers.
        public ClinicMonth GetForInput(int year, int month)
        {
            var months = GetYear(year, month);
            var current = months.FirstOrDefault(m => m.Month == month);
            if (current != null)
                return current;

            var template = months.Where(m => m.Month < month).OrderByDescending(m => m.Month).FirstOrDefault();
            if (template == null)
            {
                var previousYear = GetYear(year - 1, 12);
                template = previousYear.OrderByDescending(m => m.Month).FirstOrDefault();
            }

            var blank = new ClinicMonth { Year = year, Month = month };
            if (template == null)
                return blank;

            blank.Doctors = template.Doctors;
            blank.MedRecord = template.MedRecord;
            blank.Nurses = template.Nurses;
            blank.ShiftGeneral = template.ShiftGeneral;
            blank.ShiftLongMorning = template.ShiftLongMorning;
            blank.ShiftLongNight = template.ShiftLongNight;
            blank.DisposalFacility = template.DisposalFacility;
            foreach (var category in new[] { "EXT", "DEPT", "DIAG", "STOCK" })
            {
                foreach (var line in template.Of(category))
                {
                    blank.Lines.Add(new ClinicLine
                    {
                        Category = category,
                        SortNo = line.SortNo,
                        Company = line.Company,
                        ItemName = line.ItemName,
                        Text1 = category == "STOCK" ? line.Text1 : null
                    });
                }
            }
            return blank;
        }

        // Saves the month: header row plus all its lines (the month's lines are replaced by the ones on the form).
        public void Save(ClinicMonth data, string user)
        {
            var p = new List<SqlParameter>
            {
                new SqlParameter("@Year", SqlDbType.Int) { Value = data.Year },
                new SqlParameter("@Month", SqlDbType.TinyInt) { Value = data.Month },
                Int("@Doctors", data.Doctors), Int("@MedRecord", data.MedRecord), Int("@Nurses", data.Nurses),
                Text("@FirstAid", data.FirstAidChecked, 50),
                Int("@SGen", data.ShiftGeneral), Int("@SMor", data.ShiftLongMorning), Int("@SNig", data.ShiftLongNight),
                Text("@Aware", data.AwarenessCampaign, 500),
                Int("@PrM", data.PrMonth), Int("@PrY", data.PrYtd), Int("@PrC", data.PrComplete),
                Num("@Waste", data.WasteKg), Text("@Facility", data.DisposalFacility, 300), Int("@Ref", data.Referred),
                Int("@IH", data.IncidentHigh), Int("@IM", data.IncidentMedium), Int("@IL", data.IncidentLow), Int("@INM", data.IncidentNearMiss),
                Int("@JB", data.InjuryBurn), Int("@JW", data.InjuryWound), Int("@JE", data.InjuryEye), Int("@JF", data.InjuryFracture), Int("@JX", data.InjuryElectric),
                Text("@Note", data.SpecialNote, 0), Text("@User", user, 100)
            };

            var sql = new StringBuilder(@"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
UPDATE dbo.ClinicMonthly
SET Doctors = @Doctors, MedRecord = @MedRecord, Nurses = @Nurses, FirstAidChecked = @FirstAid,
    ShiftGeneral = @SGen, ShiftLongMorning = @SMor, ShiftLongNight = @SNig, AwarenessCampaign = @Aware,
    PrMonth = @PrM, PrYtd = @PrY, PrComplete = @PrC, WasteKg = @Waste, DisposalFacility = @Facility, Referred = @Ref,
    IncidentHigh = @IH, IncidentMedium = @IM, IncidentLow = @IL, IncidentNearMiss = @INM,
    InjuryBurn = @JB, InjuryWound = @JW, InjuryEye = @JE, InjuryFracture = @JF, InjuryElectric = @JX,
    SpecialNote = @Note, UpdatedBy = @User, UpdatedDate = GETDATE()
WHERE PeriodYear = @Year AND PeriodMonth = @Month;
IF @@ROWCOUNT = 0
    INSERT dbo.ClinicMonthly (PeriodYear, PeriodMonth, " + HeaderColumns + @", CreatedBy)
    VALUES (@Year, @Month, @Doctors, @MedRecord, @Nurses, @FirstAid, @SGen, @SMor, @SNig, @Aware, @PrM, @PrY, @PrC, @Waste, @Facility, @Ref,
            @IH, @IM, @IL, @INM, @JB, @JW, @JE, @JF, @JX, @Note, @User);
DELETE FROM dbo.ClinicMonthlyLine WHERE PeriodYear = @Year AND PeriodMonth = @Month;
");
            int i = 0;
            foreach (var category in Categories)
            {
                int sort = 0;
                foreach (var line in data.Lines.Where(l => l.Category == category))
                {
                    if (string.IsNullOrWhiteSpace(line.ItemName) && string.IsNullOrWhiteSpace(line.Text1) &&
                        !line.Num1.HasValue && !line.Num2.HasValue && !line.Num3.HasValue)
                        continue;
                    sort++;
                    string k = "@l" + i++ + "_";
                    p.Add(Text(k + "C", category, 10));
                    p.Add(new SqlParameter(k + "S", SqlDbType.Int) { Value = sort });
                    p.Add(Text(k + "Co", line.Company, 50));
                    p.Add(Text(k + "N", line.ItemName, 300));
                    p.Add(Num(k + "1", line.Num1));
                    p.Add(Num(k + "2", line.Num2));
                    p.Add(Num(k + "3", line.Num3));
                    p.Add(Text(k + "T", line.Text1, 1000));
                    sql.AppendFormat(
                        "INSERT dbo.ClinicMonthlyLine (PeriodYear, PeriodMonth, Category, SortNo, Company, ItemName, Num1, Num2, Num3, Text1) " +
                        "VALUES (@Year, @Month, {0}C, {0}S, {0}Co, {0}N, {0}1, {0}2, {0}3, {0}T);\n", k);
                }
            }
            sql.Append("COMMIT TRANSACTION;");
            db.GetTableFromQuery(sql.ToString(), p.ToArray());
        }

        private static ClinicMonth ReadMonth(DataRow r) => new ClinicMonth
        {
            Year = Convert.ToInt32(r["PeriodYear"]),
            Month = Convert.ToInt32(r["PeriodMonth"]),
            Exists = true,
            Doctors = IntOf(r["Doctors"]),
            MedRecord = IntOf(r["MedRecord"]),
            Nurses = IntOf(r["Nurses"]),
            FirstAidChecked = Str(r["FirstAidChecked"]),
            ShiftGeneral = IntOf(r["ShiftGeneral"]),
            ShiftLongMorning = IntOf(r["ShiftLongMorning"]),
            ShiftLongNight = IntOf(r["ShiftLongNight"]),
            AwarenessCampaign = Str(r["AwarenessCampaign"]),
            PrMonth = IntOf(r["PrMonth"]),
            PrYtd = IntOf(r["PrYtd"]),
            PrComplete = IntOf(r["PrComplete"]),
            WasteKg = Dec(r["WasteKg"]),
            DisposalFacility = Str(r["DisposalFacility"]),
            Referred = IntOf(r["Referred"]),
            IncidentHigh = IntOf(r["IncidentHigh"]),
            IncidentMedium = IntOf(r["IncidentMedium"]),
            IncidentLow = IntOf(r["IncidentLow"]),
            IncidentNearMiss = IntOf(r["IncidentNearMiss"]),
            InjuryBurn = IntOf(r["InjuryBurn"]),
            InjuryWound = IntOf(r["InjuryWound"]),
            InjuryEye = IntOf(r["InjuryEye"]),
            InjuryFracture = IntOf(r["InjuryFracture"]),
            InjuryElectric = IntOf(r["InjuryElectric"]),
            SpecialNote = Str(r["SpecialNote"]),
            UpdatedBy = Str(r["UpdatedBy"] == DBNull.Value ? r["CreatedBy"] : r["UpdatedBy"]),
            UpdatedDate = r["UpdatedDate"] != DBNull.Value ? Convert.ToDateTime(r["UpdatedDate"]) :
                r["CreatedDate"] != DBNull.Value ? Convert.ToDateTime(r["CreatedDate"]) : (DateTime?)null
        };

        private static string Str(object v) => v == null || v == DBNull.Value ? null : Convert.ToString(v);
        private static decimal? Dec(object v) => v == null || v == DBNull.Value ? (decimal?)null : Convert.ToDecimal(v);
        private static int? IntOf(object v) => v == null || v == DBNull.Value ? (int?)null : Convert.ToInt32(v);

        private static SqlParameter Int(string name, int? value) =>
            new SqlParameter(name, SqlDbType.Int) { Value = value.HasValue ? (object)value.Value : DBNull.Value };

        private static SqlParameter Num(string name, decimal? value) =>
            new SqlParameter(name, SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = value.HasValue ? (object)value.Value : DBNull.Value };

        private static SqlParameter Text(string name, string value, int max)
        {
            object v = DBNull.Value;
            if (!string.IsNullOrWhiteSpace(value))
            {
                var t = value.Trim();
                v = max > 0 && t.Length > max ? t.Substring(0, max) : t;
            }
            return new SqlParameter(name, SqlDbType.NVarChar, max > 0 ? max : -1) { Value = v };
        }

        public static int? ParseInt(string text)
        {
            decimal? d = ParseDec(text);
            return d.HasValue ? (int?)Math.Round(d.Value) : null;
        }

        public static decimal? ParseDec(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;
            decimal v;
            return decimal.TryParse(text.Trim().Replace(",", "").TrimEnd('%'), NumberStyles.Number, CultureInfo.InvariantCulture, out v)
                ? v : (decimal?)null;
        }
    }
}
