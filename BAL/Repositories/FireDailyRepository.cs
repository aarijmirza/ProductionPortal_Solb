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
    // Fire & Emergency Services daily log (EHSS)
    public class FireDay
    {
        public DateTime Date { get; set; }
        public bool Exists { get; set; }
        public int? GenuineAlarms { get; set; }
        public int? FalseAlarms { get; set; }
        public int? SystemFaults { get; set; }
        public int? EmergencyCalls { get; set; }
        public int? IncidentsAttended { get; set; }
        public int? Patrols { get; set; }
        public int? Drills { get; set; }
        public string TruckStatus { get; set; } = "Ready";
        public string Manpower { get; set; } = "Available";
        public string CommsSystem { get; set; } = "Operational";
        public string PumpStatus { get; set; } = "Available";
        public int? TrainingSessions { get; set; }
        public int? Participants { get; set; }
        public string Remarks { get; set; }

        // Total alarms = genuine + false + faults (empty when none of them is entered).
        public int? TotalAlarms =>
            GenuineAlarms.HasValue || FalseAlarms.HasValue || SystemFaults.HasValue
                ? (GenuineAlarms ?? 0) + (FalseAlarms ?? 0) + (SystemFaults ?? 0) : (int?)null;

        // Readiness % = truck ready 40 % + crew available 40 % + comms operational 20 % (same as the Excel sheet).
        public decimal? Readiness =>
            string.IsNullOrWhiteSpace(TruckStatus) ? (decimal?)null :
            (TruckStatus == "Ready" ? 0.4m : 0m) + (Manpower == "Available" ? 0.4m : 0m) + (CommsSystem == "Operational" ? 0.2m : 0m);

        public bool HasFigures =>
            GenuineAlarms.HasValue || FalseAlarms.HasValue || SystemFaults.HasValue || EmergencyCalls.HasValue ||
            IncidentsAttended.HasValue || Patrols.HasValue || Drills.HasValue || TrainingSessions.HasValue ||
            Participants.HasValue || !string.IsNullOrWhiteSpace(Remarks);
    }

    public class FireMonth
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public bool TablesMissing { get; set; }
        public List<FireDay> Days { get; set; } = new List<FireDay>();   // every calendar day of the month

        public string MonthName => new DateTime(Year, Month, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture);
        public List<FireDay> Logged => Days.Where(d => d.Exists).ToList();

        // "Today" on the dashboard = the latest day that has alarm figures (as in the Excel sheet).
        public FireDay Latest => Days.Where(d => d.Exists && d.TotalAlarms.HasValue).OrderByDescending(d => d.Date).FirstOrDefault()
                                 ?? Days.Where(d => d.Exists).OrderByDescending(d => d.Date).FirstOrDefault();

        public int Sum(Func<FireDay, int?> pick) => Days.Where(d => d.Exists).Sum(d => pick(d) ?? 0);

        public decimal? AvgReadiness
        {
            get
            {
                var values = Days.Where(d => d.Exists && d.Readiness.HasValue).Select(d => d.Readiness.Value).ToList();
                return values.Count == 0 ? (decimal?)null : values.Average();
            }
        }
    }

    public class FireDailyRepository
    {
        private readonly DBHelper db = new DBHelper();

        public static readonly string[] TruckOptions = { "Ready", "Not Ready" };
        public static readonly string[] ManpowerOptions = { "Available", "Shortage" };
        public static readonly string[] CommsOptions = { "Operational", "Not Operational" };
        public static readonly string[] PumpOptions = { "Available", "Unavailable" };

        public static bool IsMissingTable(SqlException ex) => ex.Number == 208;

        public FireMonth GetMonth(int year, int month)
        {
            var result = new FireMonth { Year = year, Month = month };
            var first = new DateTime(year, month, 1);
            int days = DateTime.DaysInMonth(year, month);
            for (int i = 0; i < days; i++)
                result.Days.Add(new FireDay { Date = first.AddDays(i) });

            DataTable table;
            try
            {
                table = db.GetTableFromQuery(@"
SELECT LogDate, GenuineAlarms, FalseAlarms, SystemFaults, EmergencyCalls, IncidentsAttended, Patrols, Drills,
       TruckStatus, Manpower, CommsSystem, PumpStatus, TrainingSessions, Participants, Remarks
FROM dbo.FireDailyLog WHERE LogDate >= @From AND LogDate < @To ORDER BY LogDate;",
                    new SqlParameter("@From", SqlDbType.Date) { Value = first },
                    new SqlParameter("@To", SqlDbType.Date) { Value = first.AddMonths(1) });
            }
            catch (SqlException ex) when (IsMissingTable(ex))
            {
                result.TablesMissing = true;
                return result;
            }

            foreach (DataRow r in table.Rows)
            {
                var date = Convert.ToDateTime(r["LogDate"]).Date;
                var day = result.Days.FirstOrDefault(d => d.Date == date);
                if (day == null)
                    continue;
                day.Exists = true;
                day.GenuineAlarms = IntOf(r["GenuineAlarms"]);
                day.FalseAlarms = IntOf(r["FalseAlarms"]);
                day.SystemFaults = IntOf(r["SystemFaults"]);
                day.EmergencyCalls = IntOf(r["EmergencyCalls"]);
                day.IncidentsAttended = IntOf(r["IncidentsAttended"]);
                day.Patrols = IntOf(r["Patrols"]);
                day.Drills = IntOf(r["Drills"]);
                day.TruckStatus = Str(r["TruckStatus"]);
                day.Manpower = Str(r["Manpower"]);
                day.CommsSystem = Str(r["CommsSystem"]);
                day.PumpStatus = Str(r["PumpStatus"]);
                day.TrainingSessions = IntOf(r["TrainingSessions"]);
                day.Participants = IntOf(r["Participants"]);
                day.Remarks = Str(r["Remarks"]);
            }
            return result;
        }

        // Saves the posted days that have figures. A posted day whose boxes were all emptied is removed from the log;
        // days not posted are left as they are.
        public void SaveMonth(int year, int month, IList<FireDay> days, string user)
        {
            var first = new DateTime(year, month, 1);
            var p = new List<SqlParameter>
            {
                new SqlParameter("@From", SqlDbType.Date) { Value = first },
                new SqlParameter("@To", SqlDbType.Date) { Value = first.AddMonths(1) },
                Text("@User", user, 100)
            };
            var sql = new StringBuilder("SET XACT_ABORT ON;\nBEGIN TRANSACTION;\n");
            int i = 0;
            foreach (var d in days.Where(x => x.Date >= first && x.Date < first.AddMonths(1) && x.HasFigures))
            {
                string k = "@d" + i++ + "_";
                p.Add(new SqlParameter(k + "D", SqlDbType.Date) { Value = d.Date });
                p.Add(Int(k + "G", d.GenuineAlarms)); p.Add(Int(k + "F", d.FalseAlarms)); p.Add(Int(k + "S", d.SystemFaults));
                p.Add(Int(k + "E", d.EmergencyCalls)); p.Add(Int(k + "I", d.IncidentsAttended)); p.Add(Int(k + "P", d.Patrols));
                p.Add(Int(k + "R", d.Drills));
                p.Add(Text(k + "TS", Pick(d.TruckStatus, TruckOptions), 20)); p.Add(Text(k + "MP", Pick(d.Manpower, ManpowerOptions), 20));
                p.Add(Text(k + "CS", Pick(d.CommsSystem, CommsOptions), 20)); p.Add(Text(k + "PS", Pick(d.PumpStatus, PumpOptions), 20));
                p.Add(Int(k + "TN", d.TrainingSessions)); p.Add(Int(k + "TP", d.Participants)); p.Add(Text(k + "RM", d.Remarks, 1000));
                sql.AppendFormat(@"
UPDATE dbo.FireDailyLog SET GenuineAlarms = {0}G, FalseAlarms = {0}F, SystemFaults = {0}S, EmergencyCalls = {0}E, IncidentsAttended = {0}I,
    Patrols = {0}P, Drills = {0}R, TruckStatus = {0}TS, Manpower = {0}MP, CommsSystem = {0}CS, PumpStatus = {0}PS,
    TrainingSessions = {0}TN, Participants = {0}TP, Remarks = {0}RM, UpdatedBy = @User, UpdatedDate = GETDATE()
WHERE LogDate = {0}D
  AND (ISNULL(GenuineAlarms, -1) <> ISNULL({0}G, -1) OR ISNULL(FalseAlarms, -1) <> ISNULL({0}F, -1) OR ISNULL(SystemFaults, -1) <> ISNULL({0}S, -1)
    OR ISNULL(EmergencyCalls, -1) <> ISNULL({0}E, -1) OR ISNULL(IncidentsAttended, -1) <> ISNULL({0}I, -1) OR ISNULL(Patrols, -1) <> ISNULL({0}P, -1)
    OR ISNULL(Drills, -1) <> ISNULL({0}R, -1) OR ISNULL(TruckStatus, N'') <> ISNULL({0}TS, N'') OR ISNULL(Manpower, N'') <> ISNULL({0}MP, N'')
    OR ISNULL(CommsSystem, N'') <> ISNULL({0}CS, N'') OR ISNULL(PumpStatus, N'') <> ISNULL({0}PS, N'')
    OR ISNULL(TrainingSessions, -1) <> ISNULL({0}TN, -1) OR ISNULL(Participants, -1) <> ISNULL({0}TP, -1) OR ISNULL(Remarks, N'') <> ISNULL({0}RM, N''));
IF NOT EXISTS (SELECT 1 FROM dbo.FireDailyLog WHERE LogDate = {0}D)
    INSERT dbo.FireDailyLog (LogDate, GenuineAlarms, FalseAlarms, SystemFaults, EmergencyCalls, IncidentsAttended, Patrols, Drills,
        TruckStatus, Manpower, CommsSystem, PumpStatus, TrainingSessions, Participants, Remarks, CreatedBy)
    VALUES ({0}D, {0}G, {0}F, {0}S, {0}E, {0}I, {0}P, {0}R, {0}TS, {0}MP, {0}CS, {0}PS, {0}TN, {0}TP, {0}RM, @User);
", k);
            }
            foreach (var d in days.Where(x => x.Date >= first && x.Date < first.AddMonths(1) && !x.HasFigures))
            {
                string k = "@x" + i++;
                p.Add(new SqlParameter(k, SqlDbType.Date) { Value = d.Date });
                sql.AppendFormat("DELETE FROM dbo.FireDailyLog WHERE LogDate = {0};\n", k);
            }
            sql.Append("COMMIT TRANSACTION;");
            db.GetTableFromQuery(sql.ToString(), p.ToArray());
        }

        private static string Pick(string value, string[] options) =>
            options.FirstOrDefault(o => string.Equals(o, (value ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) ?? options[0];

        private static string Str(object v) => v == null || v == DBNull.Value ? null : Convert.ToString(v);
        private static int? IntOf(object v) => v == null || v == DBNull.Value ? (int?)null : Convert.ToInt32(v);

        private static SqlParameter Int(string name, int? value) =>
            new SqlParameter(name, SqlDbType.Int) { Value = value.HasValue ? (object)value.Value : DBNull.Value };

        private static SqlParameter Text(string name, string value, int max)
        {
            object v = DBNull.Value;
            if (!string.IsNullOrWhiteSpace(value))
            {
                var t = value.Trim();
                v = t.Length > max ? t.Substring(0, max) : t;
            }
            return new SqlParameter(name, SqlDbType.NVarChar, max) { Value = v };
        }

        public static int? ParseInt(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;
            int v;
            return int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) && v >= 0 ? v : (int?)null;
        }
    }
}
