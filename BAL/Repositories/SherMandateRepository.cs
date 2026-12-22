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
    // ===================================================================
    // SHER Mandate Dashboard (EHSS) - models
    // ===================================================================

    public class SherKpi
    {
        public int ID { get; set; }
        public int KpiYear { get; set; }
        public int SortNo { get; set; }
        public string CorporateObjective { get; set; }
        public string CeoObjective { get; set; }
        public string MandateObjective { get; set; }
        public string KpiName { get; set; }
        public string KpiDefinition { get; set; }
        public string UOM { get; set; }
        public string KpiType { get; set; } = "Higher";      // Higher / Lower is better
        public string Aggregation { get; set; } = "SUM";     // SUM / AVG / LAST per quarter
        public decimal? PrevYear2Actual { get; set; }
        public decimal? PrevYearActual { get; set; }
        public decimal? AnnualTarget { get; set; }
        public bool IsMandateKpi { get; set; } = true;
        public bool InScorecard { get; set; } = true;
        public string Initiatives { get; set; }
        public string Remarks { get; set; }
        public string ActualRemarks { get; set; }
        public decimal?[] Targets { get; set; } = new decimal?[12];
        public decimal?[] Actuals { get; set; } = new decimal?[12];
        public bool HigherIsBetter => !string.Equals(KpiType, "Lower", StringComparison.OrdinalIgnoreCase);
        public bool IsPercent => (UOM ?? "").Trim() == "%";
    }

    public class SherPeriodResult
    {
        public decimal? Target { get; set; }
        public decimal? Actual { get; set; }
        public decimal? Variance { get; set; }
        public string Status { get; set; }      // G, A, R or N (not reported)
    }

    public class SherKpiResult
    {
        public SherKpi Kpi { get; set; }
        public SherPeriodResult[] Quarters { get; set; } = new SherPeriodResult[4];
        public SherPeriodResult Ytd { get; set; }
    }

    public class SherTask
    {
        public int ID { get; set; }
        public int SortNo { get; set; }
        public string TaskName { get; set; }
        public string Responsible { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? DueDate { get; set; }
        public DateTime? EndDate { get; set; }
        public decimal? Progress { get; set; }            // 0..1
        public string Justification { get; set; }
        public int StatusCode { get; set; }               // 0 none, 1 on time, 2 marginal delay, 3 deviated
        public string StatusText { get; set; }
    }

    public class SherInitiative
    {
        public int ID { get; set; }
        public int KpiYear { get; set; }
        public int SortNo { get; set; }
        public string InitiativeName { get; set; }
        public string Description { get; set; }
        public string ExpectedImpact { get; set; }
        public string InitiativeOwner { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? DueDate { get; set; }
        public string ProgressSinceLast { get; set; }
        public DateTime? ActualCompletionDate { get; set; }
        public string Budget { get; set; }
        public string CurrentYearPlan { get; set; }
        public string CommittedPayments { get; set; }
        public string ActualPayments { get; set; }
        public string OverallAssessment { get; set; }
        public List<SherTask> Tasks { get; set; } = new List<SherTask>();
        public decimal? Progress { get; set; }
        public int StatusCode { get; set; }
        public string StatusLabel { get; set; }
        public string StatusRemark { get; set; }
    }

    public class SherActionLog
    {
        public int ID { get; set; }
        public int KpiYear { get; set; }
        public string ActionName { get; set; }
        public string Description { get; set; }
        public string ActionBy { get; set; }
        public DateTime? ReviewDate { get; set; }
        public DateTime? Deadline { get; set; }
        public DateTime? CompletionDate { get; set; }
        public string Remarks { get; set; }
        public string Complete { get; set; }
        public string Delayed { get; set; }
        public string Status { get; set; }
    }

    public class SherStatusCount
    {
        public int Green { get; set; }
        public int Amber { get; set; }
        public int Red { get; set; }
        public int NotReported { get; set; }
        public int Total => Green + Amber + Red + NotReported;
    }

    public class SherDashboard
    {
        public int Year { get; set; }
        public string Period { get; set; }               // Q1..Q4 or YTD
        public bool TablesMissing { get; set; }
        public List<SherKpiResult> Kpis { get; set; } = new List<SherKpiResult>();
        public static readonly string[] Periods = { "Q1", "Q2", "Q3", "Q4", "YTD" };
        public SherStatusCount[] Counts { get; set; } = new SherStatusCount[5];   // same order as Periods
        public SherStatusCount Count(string period) => Counts[Math.Max(0, Array.IndexOf(Periods, period))] ?? new SherStatusCount();
        public List<SherInitiative> Initiatives { get; set; } = new List<SherInitiative>();
        public List<SherActionLog> Actions { get; set; } = new List<SherActionLog>();
        public string[] Assessments { get; set; } = new string[4];
    }

    // ===================================================================
    // Calculations (same rules as SHER_Mandate_Dashboard_2026.xlsx)
    // ===================================================================
    public static class SherCalc
    {
        public static DateTime Today => DateTime.UtcNow.AddHours(3).Date;

        // Quarter value: SUM / AVG of the entered months, or the last month of the quarter (LAST).
        public static decimal? Quarter(decimal?[] months, int quarter, string aggregation)
        {
            var values = new[] { months[quarter * 3], months[quarter * 3 + 1], months[quarter * 3 + 2] };
            return Combine(values, aggregation);
        }

        // YTD actual: SUM / AVG of the quarter values, or the Q4 value (LAST).
        public static decimal? Ytd(decimal?[] quarters, string aggregation) => Combine(quarters, aggregation);

        private static decimal? Combine(decimal?[] values, string aggregation)
        {
            string how = (aggregation ?? "SUM").ToUpperInvariant();
            if (how == "LAST")
                return values[values.Length - 1];
            var have = values.Where(v => v.HasValue).Select(v => v.Value).ToList();
            if (have.Count == 0)
                return null;
            return how == "AVG" ? have.Sum() / have.Count : have.Sum();
        }

        // Quarter status: Green on target, Amber within 2 %, Red beyond 2 %.
        public static string QuarterStatus(decimal? actual, decimal? target, bool higher)
        {
            if (!actual.HasValue || !target.HasValue)
                return "N";
            decimal a = actual.Value, t = target.Value;
            if (higher)
                return a >= t ? "G" : a >= t * 0.98m ? "A" : "R";
            if (a <= t)
                return "G";
            if (t == 0)
                return a <= 0.02m ? "A" : "R";
            return a <= t * 1.02m ? "A" : "R";
        }

        // YTD status against the annual target.
        public static string YtdStatus(decimal? actual, decimal? target, bool higher)
        {
            if (!actual.HasValue || !target.HasValue)
                return "N";
            decimal a = actual.Value, t = target.Value;
            if (higher)
            {
                if (a >= t) return "G";
                if (t == 0) return "R";
                return (t - a) / t <= 0.02m ? "A" : "R";
            }
            if (a <= t) return "G";
            if (t == 0) return "R";
            return (a - t) / t <= 0.02m ? "A" : "R";
        }

        public static SherKpiResult Evaluate(SherKpi kpi)
        {
            var result = new SherKpiResult { Kpi = kpi };
            var quarterActuals = new decimal?[4];
            for (int q = 0; q < 4; q++)
            {
                var target = Quarter(kpi.Targets, q, kpi.Aggregation);
                var actual = Quarter(kpi.Actuals, q, kpi.Aggregation);
                quarterActuals[q] = actual;
                result.Quarters[q] = new SherPeriodResult
                {
                    Target = target,
                    Actual = actual,
                    Variance = actual.HasValue && target.HasValue ? actual - target : null,
                    Status = QuarterStatus(actual, target, kpi.HigherIsBetter)
                };
            }

            var ytdActual = Ytd(quarterActuals, kpi.Aggregation);
            result.Ytd = new SherPeriodResult
            {
                Target = kpi.AnnualTarget,
                Actual = ytdActual,
                Variance = ytdActual.HasValue && kpi.AnnualTarget.HasValue
                    ? (kpi.HigherIsBetter ? ytdActual - kpi.AnnualTarget : kpi.AnnualTarget - ytdActual) : null,
                Status = YtdStatus(ytdActual, kpi.AnnualTarget, kpi.HigherIsBetter)
            };
            return result;
        }

        public static void EvaluateTask(SherTask task)
        {
            var today = Today;
            task.StatusCode = 0;
            task.StatusText = "";
            if (!task.Progress.HasValue)
                return;

            if (task.Progress.Value >= 1m)
            {
                if (!task.DueDate.HasValue || !task.EndDate.HasValue)
                    return;
                double late = (task.EndDate.Value - task.DueDate.Value).TotalDays;
                task.StatusCode = late <= 0 ? 1 : late <= 7 ? 2 : 3;
                task.StatusText = late <= 0 ? "Completed on-time" : "Completed with delay";
                return;
            }

            if (!task.DueDate.HasValue)
                return;
            double overdue = (today - task.DueDate.Value).TotalDays;
            if (task.Progress.Value > 0)
                task.StatusCode = overdue <= 0 ? 1 : overdue <= 7 ? 2 : 3;
            task.StatusText = overdue <= 0 ? "Ongoing, on-time" : "Ongoing, delayed";
        }

        public static void EvaluateInitiative(SherInitiative initiative)
        {
            foreach (var task in initiative.Tasks)
                EvaluateTask(task);

            var progress = initiative.Tasks.Where(t => t.Progress.HasValue).Select(t => t.Progress.Value).ToList();
            initiative.Progress = progress.Count == 0 ? (decimal?)null : progress.Average();

            var codes = initiative.Tasks.Where(t => t.StatusCode > 0).Select(t => t.StatusCode).ToList();
            if (codes.Count == 0)
                initiative.StatusCode = 0;
            else
            {
                double avg = codes.Average();
                initiative.StatusCode = avg <= 1.5 ? 1 : avg <= 2.5 ? 2 : 3;
            }
            initiative.StatusLabel = StatusLabel(initiative.StatusCode);

            if (!initiative.Progress.HasValue)
                initiative.StatusRemark = "";
            else if (initiative.StatusCode == 0)
                initiative.StatusRemark = "No Status";
            else if (initiative.Progress.Value >= 1m)
                initiative.StatusRemark = !initiative.DueDate.HasValue || !initiative.ActualCompletionDate.HasValue ||
                    initiative.ActualCompletionDate.Value <= initiative.DueDate.Value
                    ? "Completed on-time" : "Completed with delay";
            else
                initiative.StatusRemark = initiative.StatusCode >= 2 ? "Ongoing, delayed" : "Ongoing, on-time";
        }

        // Value shown on screen: % KPIs are stored as fractions (0.95) and shown as 95%.
        public static string Show(decimal? value, bool percent)
        {
            if (!value.HasValue)
                return "";
            if (percent)
                return (value.Value * 100m).ToString("0.##", CultureInfo.InvariantCulture) + "%";
            return value.Value.ToString(Math.Abs(value.Value) >= 100 ? "#,##0.##" : "0.##", CultureInfo.InvariantCulture);
        }

        // Value put in an input box (% KPIs are typed as 95 for 95 %).
        public static string Input(decimal? value, bool percent)
        {
            if (!value.HasValue)
                return "";
            return (percent ? value.Value * 100m : value.Value).ToString("0.####", CultureInfo.InvariantCulture);
        }

        public static string StatusName(string status) =>
            status == "G" ? "Green" : status == "A" ? "Amber" : status == "R" ? "Red" : "N/A";

        public static string StatusLabel(int code) =>
            code == 1 ? "On-time" : code == 2 ? "Marginal delay" : code == 3 ? "Deviated from plan" : "No Status";

        public static void EvaluateAction(SherActionLog action)
        {
            if (string.IsNullOrWhiteSpace(action.ActionName))
            {
                action.Complete = action.Delayed = action.Status = "";
                return;
            }
            action.Complete = action.CompletionDate.HasValue ? "Yes" : "No";
            if (!action.ReviewDate.HasValue)
                action.Delayed = "";
            else if (action.CompletionDate.HasValue)
                action.Delayed = action.Deadline.HasValue && action.CompletionDate.Value > action.Deadline.Value ? "Yes" : "No";
            else
                action.Delayed = action.Deadline.HasValue && Today > action.Deadline.Value ? "Yes" : "No";

            if (action.Complete == "Yes")
                action.Status = action.Delayed == "Yes" ? "Completed with delay" : "Completed";
            else
                action.Status = action.Delayed == "Yes" ? "Delayed" : "On-going";
        }
    }

    // ===================================================================
    // Data access
    // ===================================================================
    public class SherMandateRepository
    {
        private readonly DBHelper db = new DBHelper();

        public static bool IsMissingTable(SqlException ex) => ex.Number == 208;

        // ---------------------------------------------------------------- KPIs
        public List<SherKpi> GetKpis(int year)
        {
            var table = db.GetTableFromQuery(@"
SELECT KpiID, KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM,
       KpiType, Aggregation, PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard,
       Initiatives, Remarks, ActualRemarks
FROM dbo.SherKpi
WHERE KpiYear = @Year AND StatusID = 1
ORDER BY SortNo, KpiID;",
                new SqlParameter("@Year", SqlDbType.Int) { Value = year });

            var kpis = table.Rows.Cast<DataRow>().Select(ReadKpi).ToList();
            if (kpis.Count == 0)
                return kpis;

            var months = db.GetTableFromQuery(@"
SELECT m.KpiID, m.MonthNo, m.TargetValue, m.ActualValue
FROM dbo.SherKpiMonthly m
JOIN dbo.SherKpi k ON k.KpiID = m.KpiID
WHERE k.KpiYear = @Year AND k.StatusID = 1;",
                new SqlParameter("@Year", SqlDbType.Int) { Value = year });

            var byId = kpis.ToDictionary(k => k.ID);
            foreach (DataRow row in months.Rows)
            {
                SherKpi kpi;
                int month = Convert.ToInt32(row["MonthNo"]);
                if (!byId.TryGetValue(Convert.ToInt32(row["KpiID"]), out kpi) || month < 1 || month > 12)
                    continue;
                kpi.Targets[month - 1] = Dec(row["TargetValue"]);
                kpi.Actuals[month - 1] = Dec(row["ActualValue"]);
            }
            return kpis;
        }

        public SherKpi GetKpi(int id)
        {
            var table = db.GetTableFromQuery(@"
SELECT KpiID, KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM,
       KpiType, Aggregation, PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard,
       Initiatives, Remarks, ActualRemarks
FROM dbo.SherKpi WHERE KpiID = @ID AND StatusID = 1;",
                new SqlParameter("@ID", SqlDbType.Int) { Value = id });
            if (table.Rows.Count == 0)
                return null;
            var kpi = ReadKpi(table.Rows[0]);
            var months = db.GetTableFromQuery(
                "SELECT MonthNo, TargetValue, ActualValue FROM dbo.SherKpiMonthly WHERE KpiID = @ID;",
                new SqlParameter("@ID", SqlDbType.Int) { Value = id });
            foreach (DataRow row in months.Rows)
            {
                int month = Convert.ToInt32(row["MonthNo"]);
                if (month < 1 || month > 12) continue;
                kpi.Targets[month - 1] = Dec(row["TargetValue"]);
                kpi.Actuals[month - 1] = Dec(row["ActualValue"]);
            }
            return kpi;
        }

        // Saves the KPI master and its 12 monthly targets (actuals are kept as they are).
        public int SaveKpi(SherKpi kpi, string user)
        {
            var parameters = new List<SqlParameter>
            {
                new SqlParameter("@ID", SqlDbType.Int) { Value = kpi.ID },
                new SqlParameter("@Year", SqlDbType.Int) { Value = kpi.KpiYear },
                new SqlParameter("@SortNo", SqlDbType.Int) { Value = kpi.SortNo },
                Text("@Corp", kpi.CorporateObjective), Text("@Ceo", kpi.CeoObjective), Text("@Mandate", kpi.MandateObjective),
                Text("@Name", kpi.KpiName), Text("@Def", kpi.KpiDefinition), Text("@UOM", kpi.UOM),
                Text("@Type", kpi.HigherIsBetter ? "Higher" : "Lower"), Text("@Agg", NormalAgg(kpi.Aggregation)),
                Num("@P2", kpi.PrevYear2Actual), Num("@P1", kpi.PrevYearActual), Num("@Annual", kpi.AnnualTarget),
                new SqlParameter("@Mand", SqlDbType.Bit) { Value = kpi.IsMandateKpi },
                new SqlParameter("@Score", SqlDbType.Bit) { Value = kpi.InScorecard },
                Text("@Init", kpi.Initiatives), Text("@Rem", kpi.Remarks), Text("@ARem", kpi.ActualRemarks),
                Text("@User", user)
            };

            var sql = new StringBuilder(@"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @K INT = @ID;
IF @K > 0
    UPDATE dbo.SherKpi
    SET SortNo = @SortNo, CorporateObjective = @Corp, CeoObjective = @Ceo, MandateObjective = @Mandate,
        KpiName = @Name, KpiDefinition = @Def, UOM = @UOM, KpiType = @Type, Aggregation = @Agg,
        PrevYear2Actual = @P2, PrevYearActual = @P1, AnnualTarget = @Annual, IsMandateKpi = @Mand,
        InScorecard = @Score, Initiatives = @Init, Remarks = @Rem, ActualRemarks = @ARem,
        UpdatedBy = @User, UpdatedDate = GETDATE()
    WHERE KpiID = @K AND StatusID = 1;
ELSE
BEGIN
    INSERT dbo.SherKpi (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM,
        KpiType, Aggregation, PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard,
        Initiatives, Remarks, ActualRemarks, CreatedBy)
    VALUES (@Year, @SortNo, @Corp, @Ceo, @Mandate, @Name, @Def, @UOM, @Type, @Agg, @P2, @P1, @Annual, @Mand, @Score,
        @Init, @Rem, @ARem, @User);
    SET @K = SCOPE_IDENTITY();
END
");
            for (int m = 1; m <= 12; m++)
            {
                string p = "@T" + m;
                parameters.Add(Num(p, kpi.Targets[m - 1]));
                sql.AppendFormat(@"
UPDATE dbo.SherKpiMonthly SET TargetValue = {0}, UpdatedBy = @User, UpdatedDate = GETDATE() WHERE KpiID = @K AND MonthNo = {1};
IF @@ROWCOUNT = 0 AND {0} IS NOT NULL
    INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, UpdatedBy, UpdatedDate) VALUES (@K, {1}, {0}, @User, GETDATE());", p, m);
            }
            sql.Append("\nCOMMIT TRANSACTION;\nSELECT @K AS KpiID;");

            var result = db.GetTableFromQuery(sql.ToString(), parameters.ToArray());
            return result.Rows.Count > 0 ? Convert.ToInt32(result.Rows[0]["KpiID"]) : 0;
        }

        // Saves target and actual of one month for many KPIs.
        public void SaveMonth(int year, int month, IList<SherKpi> entries, string user)
        {
            if (entries == null || entries.Count == 0 || month < 1 || month > 12)
                return;

            var parameters = new List<SqlParameter>
            {
                new SqlParameter("@Year", SqlDbType.Int) { Value = year },
                new SqlParameter("@Month", SqlDbType.TinyInt) { Value = month },
                Text("@User", user)
            };
            var sql = new StringBuilder("SET XACT_ABORT ON;\nBEGIN TRANSACTION;\n");
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                string p = "@p" + i + "_";
                parameters.Add(new SqlParameter(p + "K", SqlDbType.Int) { Value = e.ID });
                parameters.Add(Num(p + "T", e.Targets[month - 1]));
                parameters.Add(Num(p + "A", e.Actuals[month - 1]));
                parameters.Add(Text(p + "R", e.ActualRemarks));
                sql.AppendFormat(@"
IF EXISTS (SELECT 1 FROM dbo.SherKpi WHERE KpiID = {0}K AND KpiYear = @Year AND StatusID = 1)
BEGIN
    UPDATE dbo.SherKpiMonthly SET TargetValue = {0}T, ActualValue = {0}A, UpdatedBy = @User, UpdatedDate = GETDATE()
    WHERE KpiID = {0}K AND MonthNo = @Month;
    IF @@ROWCOUNT = 0 AND ({0}T IS NOT NULL OR {0}A IS NOT NULL)
        INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, ActualValue, UpdatedBy, UpdatedDate)
        VALUES ({0}K, @Month, {0}T, {0}A, @User, GETDATE());
    UPDATE dbo.SherKpi SET ActualRemarks = {0}R, UpdatedBy = @User, UpdatedDate = GETDATE()
    WHERE KpiID = {0}K AND ISNULL(ActualRemarks, N'') <> ISNULL({0}R, N'');
END
", p);
            }
            sql.Append("COMMIT TRANSACTION;");
            db.GetTableFromQuery(sql.ToString(), parameters.ToArray());
        }

        public void DeleteKpi(int id, string user)
        {
            db.GetTableFromQuery("UPDATE dbo.SherKpi SET StatusID = 3, UpdatedBy = @User, UpdatedDate = GETDATE() WHERE KpiID = @ID AND StatusID = 1;",
                new SqlParameter("@ID", SqlDbType.Int) { Value = id }, Text("@User", user));
        }

        // Copies all KPIs (and monthly targets) of one year to an empty new year.
        public int CopyYear(int fromYear, int toYear, string user)
        {
            var result = db.GetTableFromQuery(@"
SET XACT_ABORT ON;
IF EXISTS (SELECT 1 FROM dbo.SherKpi WHERE KpiYear = @To AND StatusID = 1)
BEGIN
    SELECT 0 AS Copied;
    RETURN;
END
BEGIN TRANSACTION;
DECLARE @Map TABLE (OldID INT, NewID INT);
MERGE dbo.SherKpi AS target
USING (SELECT * FROM dbo.SherKpi WHERE KpiYear = @From AND StatusID = 1) AS src
ON 1 = 0
WHEN NOT MATCHED THEN
    INSERT (KpiYear, SortNo, CorporateObjective, CeoObjective, MandateObjective, KpiName, KpiDefinition, UOM, KpiType,
            Aggregation, PrevYear2Actual, PrevYearActual, AnnualTarget, IsMandateKpi, InScorecard, Initiatives, Remarks, CreatedBy)
    VALUES (@To, src.SortNo, src.CorporateObjective, src.CeoObjective, src.MandateObjective, src.KpiName, src.KpiDefinition,
            src.UOM, src.KpiType, src.Aggregation, NULL, NULL, src.AnnualTarget, src.IsMandateKpi, src.InScorecard,
            src.Initiatives, src.Remarks, @User)
OUTPUT src.KpiID, inserted.KpiID INTO @Map (OldID, NewID);
INSERT dbo.SherKpiMonthly (KpiID, MonthNo, TargetValue, UpdatedBy, UpdatedDate)
SELECT map.NewID, m.MonthNo, m.TargetValue, @User, GETDATE()
FROM dbo.SherKpiMonthly m JOIN @Map map ON map.OldID = m.KpiID
WHERE m.TargetValue IS NOT NULL;
COMMIT TRANSACTION;
SELECT COUNT(*) AS Copied FROM @Map;",
                new SqlParameter("@From", SqlDbType.Int) { Value = fromYear },
                new SqlParameter("@To", SqlDbType.Int) { Value = toYear }, Text("@User", user));
            return result.Rows.Count > 0 ? Convert.ToInt32(result.Rows[0]["Copied"]) : 0;
        }

        // ---------------------------------------------------------------- Initiatives
        public List<SherInitiative> GetInitiatives(int year)
        {
            var table = db.GetTableFromQuery(InitiativeSelect + " WHERE KpiYear = @Year AND StatusID = 1 ORDER BY SortNo, InitiativeID;",
                new SqlParameter("@Year", SqlDbType.Int) { Value = year });
            var list = table.Rows.Cast<DataRow>().Select(ReadInitiative).ToList();
            if (list.Count == 0)
                return list;

            var tasks = db.GetTableFromQuery(@"
SELECT t.TaskID, t.InitiativeID, t.SortNo, t.TaskName, t.Responsible, t.StartDate, t.DueDate, t.EndDate, t.Progress, t.Justification
FROM dbo.SherInitiativeTask t JOIN dbo.SherInitiative i ON i.InitiativeID = t.InitiativeID
WHERE i.KpiYear = @Year AND i.StatusID = 1 AND t.StatusID = 1
ORDER BY t.SortNo, t.TaskID;",
                new SqlParameter("@Year", SqlDbType.Int) { Value = year });
            var byId = list.ToDictionary(i => i.ID);
            foreach (DataRow row in tasks.Rows)
            {
                SherInitiative owner;
                if (byId.TryGetValue(Convert.ToInt32(row["InitiativeID"]), out owner))
                    owner.Tasks.Add(ReadTask(row));
            }
            list.ForEach(SherCalc.EvaluateInitiative);
            return list;
        }

        public SherInitiative GetInitiative(int id)
        {
            var table = db.GetTableFromQuery(InitiativeSelect + " WHERE InitiativeID = @ID AND StatusID = 1;",
                new SqlParameter("@ID", SqlDbType.Int) { Value = id });
            if (table.Rows.Count == 0)
                return null;
            var initiative = ReadInitiative(table.Rows[0]);
            var tasks = db.GetTableFromQuery(@"
SELECT TaskID, InitiativeID, SortNo, TaskName, Responsible, StartDate, DueDate, EndDate, Progress, Justification
FROM dbo.SherInitiativeTask WHERE InitiativeID = @ID AND StatusID = 1 ORDER BY SortNo, TaskID;",
                new SqlParameter("@ID", SqlDbType.Int) { Value = id });
            initiative.Tasks = tasks.Rows.Cast<DataRow>().Select(ReadTask).ToList();
            SherCalc.EvaluateInitiative(initiative);
            return initiative;
        }

        // Saves the initiative and its tasks. Tasks removed on the form are marked inactive (StatusID = 3).
        public int SaveInitiative(SherInitiative item, string user)
        {
            var parameters = new List<SqlParameter>
            {
                new SqlParameter("@ID", SqlDbType.Int) { Value = item.ID },
                new SqlParameter("@Year", SqlDbType.Int) { Value = item.KpiYear },
                new SqlParameter("@SortNo", SqlDbType.Int) { Value = item.SortNo },
                Text("@Name", item.InitiativeName), Text("@Desc", item.Description), Text("@Impact", item.ExpectedImpact),
                Text("@Owner", item.InitiativeOwner), Date("@Start", item.StartDate), Date("@Due", item.DueDate),
                Text("@Since", item.ProgressSinceLast), Date("@Done", item.ActualCompletionDate), Text("@Budget", item.Budget),
                Text("@Plan", item.CurrentYearPlan), Text("@Committed", item.CommittedPayments), Text("@Paid", item.ActualPayments),
                Text("@Assess", item.OverallAssessment), Text("@User", user)
            };
            var sql = new StringBuilder(@"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @I INT = @ID;
IF @I > 0
    UPDATE dbo.SherInitiative
    SET SortNo = @SortNo, InitiativeName = @Name, Description = @Desc, ExpectedImpact = @Impact, InitiativeOwner = @Owner,
        StartDate = @Start, DueDate = @Due, ProgressSinceLast = @Since, ActualCompletionDate = @Done, Budget = @Budget,
        CurrentYearPlan = @Plan, CommittedPayments = @Committed, ActualPayments = @Paid, OverallAssessment = @Assess,
        UpdatedBy = @User, UpdatedDate = GETDATE()
    WHERE InitiativeID = @I AND StatusID = 1;
ELSE
BEGIN
    INSERT dbo.SherInitiative (KpiYear, SortNo, InitiativeName, Description, ExpectedImpact, InitiativeOwner, StartDate, DueDate,
        ProgressSinceLast, ActualCompletionDate, Budget, CurrentYearPlan, CommittedPayments, ActualPayments, OverallAssessment, CreatedBy)
    VALUES (@Year, @SortNo, @Name, @Desc, @Impact, @Owner, @Start, @Due, @Since, @Done, @Budget, @Plan, @Committed, @Paid, @Assess, @User);
    SET @I = SCOPE_IDENTITY();
END
DECLARE @Keep TABLE (TaskID INT);
");
            var tasks = (item.Tasks ?? new List<SherTask>()).Where(t => !string.IsNullOrWhiteSpace(t.TaskName)).ToList();
            for (int i = 0; i < tasks.Count; i++)
            {
                var t = tasks[i];
                string p = "@t" + i + "_";
                parameters.Add(new SqlParameter(p + "ID", SqlDbType.Int) { Value = t.ID });
                parameters.Add(new SqlParameter(p + "S", SqlDbType.Int) { Value = i + 1 });
                parameters.Add(Text(p + "N", t.TaskName));
                parameters.Add(Text(p + "R", t.Responsible));
                parameters.Add(Date(p + "SD", t.StartDate));
                parameters.Add(Date(p + "DD", t.DueDate));
                parameters.Add(Date(p + "ED", t.EndDate));
                parameters.Add(Num(p + "P", t.Progress));
                parameters.Add(Text(p + "J", t.Justification));
                sql.AppendFormat(@"
IF {0}ID > 0 AND EXISTS (SELECT 1 FROM dbo.SherInitiativeTask WHERE TaskID = {0}ID AND InitiativeID = @I AND StatusID = 1)
BEGIN
    UPDATE dbo.SherInitiativeTask
    SET SortNo = {0}S, TaskName = {0}N, Responsible = {0}R, StartDate = {0}SD, DueDate = {0}DD, EndDate = {0}ED,
        Progress = {0}P, Justification = {0}J
    WHERE TaskID = {0}ID;
    INSERT @Keep VALUES ({0}ID);
END
ELSE
BEGIN
    INSERT dbo.SherInitiativeTask (InitiativeID, SortNo, TaskName, Responsible, StartDate, DueDate, EndDate, Progress, Justification)
    VALUES (@I, {0}S, {0}N, {0}R, {0}SD, {0}DD, {0}ED, {0}P, {0}J);
    INSERT @Keep VALUES (SCOPE_IDENTITY());
END
", p);
            }
            sql.Append(@"
UPDATE dbo.SherInitiativeTask SET StatusID = 3
WHERE InitiativeID = @I AND StatusID = 1 AND TaskID NOT IN (SELECT TaskID FROM @Keep);
COMMIT TRANSACTION;
SELECT @I AS InitiativeID;");
            var result = db.GetTableFromQuery(sql.ToString(), parameters.ToArray());
            return result.Rows.Count > 0 ? Convert.ToInt32(result.Rows[0]["InitiativeID"]) : 0;
        }

        public void DeleteInitiative(int id, string user)
        {
            db.GetTableFromQuery("UPDATE dbo.SherInitiative SET StatusID = 3, UpdatedBy = @User, UpdatedDate = GETDATE() WHERE InitiativeID = @ID AND StatusID = 1;",
                new SqlParameter("@ID", SqlDbType.Int) { Value = id }, Text("@User", user));
        }

        // ---------------------------------------------------------------- Action logs
        public List<SherActionLog> GetActions(int year)
        {
            var table = db.GetTableFromQuery(ActionSelect + " WHERE KpiYear = @Year AND StatusID = 1 ORDER BY ISNULL(Deadline, '99991231'), ActionID;",
                new SqlParameter("@Year", SqlDbType.Int) { Value = year });
            var list = table.Rows.Cast<DataRow>().Select(ReadAction).ToList();
            list.ForEach(SherCalc.EvaluateAction);
            return list;
        }

        public SherActionLog GetAction(int id)
        {
            var table = db.GetTableFromQuery(ActionSelect + " WHERE ActionID = @ID AND StatusID = 1;",
                new SqlParameter("@ID", SqlDbType.Int) { Value = id });
            if (table.Rows.Count == 0)
                return null;
            var action = ReadAction(table.Rows[0]);
            SherCalc.EvaluateAction(action);
            return action;
        }

        public void SaveAction(SherActionLog item, string user)
        {
            db.GetTableFromQuery(@"
IF @ID > 0
    UPDATE dbo.SherActionLog
    SET ActionName = @Name, Description = @Desc, ActionBy = @By, ReviewDate = @Review, Deadline = @Deadline,
        CompletionDate = @Done, Remarks = @Rem, UpdatedBy = @User, UpdatedDate = GETDATE()
    WHERE ActionID = @ID AND StatusID = 1;
ELSE
    INSERT dbo.SherActionLog (KpiYear, ActionName, Description, ActionBy, ReviewDate, Deadline, CompletionDate, Remarks, CreatedBy)
    VALUES (@Year, @Name, @Desc, @By, @Review, @Deadline, @Done, @Rem, @User);",
                new SqlParameter("@ID", SqlDbType.Int) { Value = item.ID },
                new SqlParameter("@Year", SqlDbType.Int) { Value = item.KpiYear },
                Text("@Name", item.ActionName), Text("@Desc", item.Description), Text("@By", item.ActionBy),
                Date("@Review", item.ReviewDate), Date("@Deadline", item.Deadline), Date("@Done", item.CompletionDate),
                Text("@Rem", item.Remarks), Text("@User", user));
        }

        public void DeleteAction(int id, string user)
        {
            db.GetTableFromQuery("UPDATE dbo.SherActionLog SET StatusID = 3, UpdatedBy = @User, UpdatedDate = GETDATE() WHERE ActionID = @ID AND StatusID = 1;",
                new SqlParameter("@ID", SqlDbType.Int) { Value = id }, Text("@User", user));
        }

        // ---------------------------------------------------------------- Quarterly assessment
        public string[] GetAssessments(int year)
        {
            var result = new string[4];
            var table = db.GetTableFromQuery("SELECT QuarterNo, Assessment FROM dbo.SherQuarterAssessment WHERE KpiYear = @Year;",
                new SqlParameter("@Year", SqlDbType.Int) { Value = year });
            foreach (DataRow row in table.Rows)
            {
                int q = Convert.ToInt32(row["QuarterNo"]);
                if (q >= 1 && q <= 4)
                    result[q - 1] = Str(row["Assessment"]);
            }
            return result;
        }

        public void SaveAssessment(int year, int quarter, string text, string user)
        {
            db.GetTableFromQuery(@"
UPDATE dbo.SherQuarterAssessment SET Assessment = @Text, UpdatedBy = @User, UpdatedDate = GETDATE()
WHERE KpiYear = @Year AND QuarterNo = @Q;
IF @@ROWCOUNT = 0
    INSERT dbo.SherQuarterAssessment (KpiYear, QuarterNo, Assessment, UpdatedBy, UpdatedDate)
    VALUES (@Year, @Q, @Text, @User, GETDATE());",
                new SqlParameter("@Year", SqlDbType.Int) { Value = year },
                new SqlParameter("@Q", SqlDbType.TinyInt) { Value = quarter },
                Text("@Text", text), Text("@User", user));
        }

        // ---------------------------------------------------------------- Dashboard
        public SherDashboard GetDashboard(int year, string period)
        {
            var dashboard = new SherDashboard { Year = year, Period = NormalPeriod(period) };
            try
            {
                dashboard.Kpis = GetKpis(year).Where(k => k.InScorecard).Select(SherCalc.Evaluate).ToList();
                dashboard.Initiatives = GetInitiatives(year);
                dashboard.Actions = GetActions(year);
                dashboard.Assessments = GetAssessments(year);
            }
            catch (SqlException ex) when (IsMissingTable(ex))
            {
                dashboard.TablesMissing = true;
            }

            for (int i = 0; i < SherDashboard.Periods.Length; i++)
            {
                string key = SherDashboard.Periods[i];
                var count = new SherStatusCount();
                foreach (var row in dashboard.Kpis)
                {
                    var result = key == "YTD" ? row.Ytd : row.Quarters[key[1] - '1'];
                    switch (result.Status)
                    {
                        case "G": count.Green++; break;
                        case "A": count.Amber++; break;
                        case "R": count.Red++; break;
                        default: count.NotReported++; break;
                    }
                }
                dashboard.Counts[i] = count;
            }
            return dashboard;
        }

        public static string NormalPeriod(string period)
        {
            var p = (period ?? "").Trim().ToUpperInvariant();
            return new[] { "Q1", "Q2", "Q3", "Q4", "YTD" }.Contains(p) ? p : "Q" + ((SherCalc.Today.Month - 1) / 3 + 1);
        }

        public static string NormalAgg(string agg)
        {
            var a = (agg ?? "").Trim().ToUpperInvariant();
            return a == "AVG" || a == "LAST" ? a : "SUM";
        }

        // ---------------------------------------------------------------- helpers
        private const string InitiativeSelect = @"
SELECT InitiativeID, KpiYear, SortNo, InitiativeName, Description, ExpectedImpact, InitiativeOwner, StartDate, DueDate,
       ProgressSinceLast, ActualCompletionDate, Budget, CurrentYearPlan, CommittedPayments, ActualPayments, OverallAssessment
FROM dbo.SherInitiative";

        private const string ActionSelect = @"
SELECT ActionID, KpiYear, ActionName, Description, ActionBy, ReviewDate, Deadline, CompletionDate, Remarks
FROM dbo.SherActionLog";

        private static SherKpi ReadKpi(DataRow row) => new SherKpi
        {
            ID = Convert.ToInt32(row["KpiID"]),
            KpiYear = Convert.ToInt32(row["KpiYear"]),
            SortNo = Convert.ToInt32(row["SortNo"]),
            CorporateObjective = Str(row["CorporateObjective"]),
            CeoObjective = Str(row["CeoObjective"]),
            MandateObjective = Str(row["MandateObjective"]),
            KpiName = Str(row["KpiName"]),
            KpiDefinition = Str(row["KpiDefinition"]),
            UOM = Str(row["UOM"]),
            KpiType = Str(row["KpiType"]),
            Aggregation = Str(row["Aggregation"]),
            PrevYear2Actual = Dec(row["PrevYear2Actual"]),
            PrevYearActual = Dec(row["PrevYearActual"]),
            AnnualTarget = Dec(row["AnnualTarget"]),
            IsMandateKpi = row["IsMandateKpi"] != DBNull.Value && Convert.ToBoolean(row["IsMandateKpi"]),
            InScorecard = row["InScorecard"] != DBNull.Value && Convert.ToBoolean(row["InScorecard"]),
            Initiatives = Str(row["Initiatives"]),
            Remarks = Str(row["Remarks"]),
            ActualRemarks = Str(row["ActualRemarks"])
        };

        private static SherInitiative ReadInitiative(DataRow row) => new SherInitiative
        {
            ID = Convert.ToInt32(row["InitiativeID"]),
            KpiYear = Convert.ToInt32(row["KpiYear"]),
            SortNo = Convert.ToInt32(row["SortNo"]),
            InitiativeName = Str(row["InitiativeName"]),
            Description = Str(row["Description"]),
            ExpectedImpact = Str(row["ExpectedImpact"]),
            InitiativeOwner = Str(row["InitiativeOwner"]),
            StartDate = Dt(row["StartDate"]),
            DueDate = Dt(row["DueDate"]),
            ProgressSinceLast = Str(row["ProgressSinceLast"]),
            ActualCompletionDate = Dt(row["ActualCompletionDate"]),
            Budget = Str(row["Budget"]),
            CurrentYearPlan = Str(row["CurrentYearPlan"]),
            CommittedPayments = Str(row["CommittedPayments"]),
            ActualPayments = Str(row["ActualPayments"]),
            OverallAssessment = Str(row["OverallAssessment"])
        };

        private static SherTask ReadTask(DataRow row) => new SherTask
        {
            ID = Convert.ToInt32(row["TaskID"]),
            SortNo = Convert.ToInt32(row["SortNo"]),
            TaskName = Str(row["TaskName"]),
            Responsible = Str(row["Responsible"]),
            StartDate = Dt(row["StartDate"]),
            DueDate = Dt(row["DueDate"]),
            EndDate = Dt(row["EndDate"]),
            Progress = Dec(row["Progress"]),
            Justification = Str(row["Justification"])
        };

        private static SherActionLog ReadAction(DataRow row) => new SherActionLog
        {
            ID = Convert.ToInt32(row["ActionID"]),
            KpiYear = Convert.ToInt32(row["KpiYear"]),
            ActionName = Str(row["ActionName"]),
            Description = Str(row["Description"]),
            ActionBy = Str(row["ActionBy"]),
            ReviewDate = Dt(row["ReviewDate"]),
            Deadline = Dt(row["Deadline"]),
            CompletionDate = Dt(row["CompletionDate"]),
            Remarks = Str(row["Remarks"])
        };

        private static string Str(object value) => value == null || value == DBNull.Value ? null : Convert.ToString(value);
        private static decimal? Dec(object value) => value == null || value == DBNull.Value ? (decimal?)null : Convert.ToDecimal(value);
        private static DateTime? Dt(object value) => value == null || value == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(value).Date;

        private static SqlParameter Text(string name, string value) =>
            new SqlParameter(name, SqlDbType.NVarChar, -1) { Value = string.IsNullOrWhiteSpace(value) ? (object)DBNull.Value : value.Trim() };

        private static SqlParameter Num(string name, decimal? value) =>
            new SqlParameter(name, SqlDbType.Decimal) { Precision = 18, Scale = 4, Value = value.HasValue ? (object)value.Value : DBNull.Value };

        private static SqlParameter Date(string name, DateTime? value) =>
            new SqlParameter(name, SqlDbType.Date) { Value = value.HasValue ? (object)value.Value.Date : DBNull.Value };

        // Parses numbers typed in forms ("1,234.5", "95%" -> 0.95 only when asked).
        public static decimal? ParseNumber(string text, bool percent = false)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;
            var clean = text.Trim().Replace(",", "");
            bool hasPercent = clean.EndsWith("%");
            clean = clean.TrimEnd('%').Trim();
            decimal value;
            if (!decimal.TryParse(clean, NumberStyles.Number, CultureInfo.InvariantCulture, out value))
                return null;
            return percent || hasPercent ? value / 100m : value;
        }

        public static DateTime? ParseDate(string text)
        {
            DateTime value;
            return DateTime.TryParseExact((text ?? "").Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out value)
                ? value.Date : (DateTime?)null;
        }
    }
}
