using System;
using System.Data;
using System.Data.SqlClient;
using WebAPICode.Helpers;

namespace BAL.Repositories
{
    // SMP daily time availability shown on the SMP delay list:
    // Available Net Time = Schedule Time (1440 min per day) - Planned Delay - Unplanned Delay.
    public class SmpAvailability
    {
        public const decimal MinutesPerDay = 1440m;

        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public bool TableMissing { get; set; }
        public int Days => (int)(ToDate.Date - FromDate.Date).TotalDays + 1;
        public bool SingleDay => FromDate.Date == ToDate.Date;
        public int DaysEntered { get; set; }
        public decimal ScheduleTime => MinutesPerDay * Days;
        public decimal? PlannedDelay { get; set; }
        public decimal? UnplannedDelay { get; set; }
        public decimal NetTime => ScheduleTime - (PlannedDelay ?? 0m) - (UnplannedDelay ?? 0m);
        public string UpdatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }
    }

    public class SmpAvailabilityRepository
    {
        private readonly DBHelper db = new DBHelper();

        public SmpAvailability Get(DateTime fromDate, DateTime toDate)
        {
            var result = new SmpAvailability { FromDate = fromDate.Date, ToDate = toDate.Date };
            try
            {
                var table = db.GetTableFromQuery(
                    "SELECT COUNT(*) AS Days, SUM(PlannedDelayMin) AS Planned, SUM(UnplannedDelayMin) AS Unplanned, " +
                    "MAX(ISNULL(UpdatedBy, CreatedBy)) AS UpdatedBy, MAX(ISNULL(UpdatedDate, CreatedDate)) AS UpdatedDate " +
                    "FROM dbo.SMPDailyAvailability WHERE ReportDate >= @F AND ReportDate <= @T;",
                    new SqlParameter("@F", SqlDbType.Date) { Value = fromDate.Date },
                    new SqlParameter("@T", SqlDbType.Date) { Value = toDate.Date });
                if (table.Rows.Count > 0)
                {
                    DataRow r = table.Rows[0];
                    result.DaysEntered = r["Days"] == DBNull.Value ? 0 : Convert.ToInt32(r["Days"]);
                    result.PlannedDelay = r["Planned"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(r["Planned"]);
                    result.UnplannedDelay = r["Unplanned"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(r["Unplanned"]);
                    result.UpdatedBy = r["UpdatedBy"] == DBNull.Value ? null : Convert.ToString(r["UpdatedBy"]);
                    result.UpdatedDate = r["UpdatedDate"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(r["UpdatedDate"]);
                }
            }
            catch (SqlException ex) when (ex.Number == 208)
            {
                result.TableMissing = true;
            }
            return result;
        }

        public void Save(DateTime date, decimal? planned, decimal? unplanned, string user)
        {
            db.GetTableFromQuery(
                "SET XACT_ABORT ON; BEGIN TRANSACTION; " +
                "UPDATE dbo.SMPDailyAvailability SET PlannedDelayMin = @P, UnplannedDelayMin = @U, UpdatedBy = @User, UpdatedDate = GETDATE() WHERE ReportDate = @D; " +
                "IF @@ROWCOUNT = 0 INSERT dbo.SMPDailyAvailability (ReportDate, PlannedDelayMin, UnplannedDelayMin, CreatedBy) VALUES (@D, @P, @U, @User); " +
                "COMMIT TRANSACTION;",
                new SqlParameter("@D", SqlDbType.Date) { Value = date.Date },
                new SqlParameter("@P", SqlDbType.Decimal) { Precision = 9, Scale = 2, Value = (object)planned ?? DBNull.Value },
                new SqlParameter("@U", SqlDbType.Decimal) { Precision = 9, Scale = 2, Value = (object)unplanned ?? DBNull.Value },
                new SqlParameter("@User", SqlDbType.NVarChar, 100) { Value = (object)user ?? DBNull.Value });
        }
    }
}
