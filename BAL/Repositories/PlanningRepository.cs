using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using WebAPICode.Helpers;

namespace BAL.Repositories
{
    // =====================================================================
    // Production plan (SMP / RM1 / RM2 campaign) and Commercial dashboards
    // =====================================================================

    public class PlanCampaign
    {
        public int ID { get; set; }
        public string Name { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public string PreparedBy { get; set; }
        public string Remarks { get; set; }
    }

    public class PlanDailyRow
    {
        public string Plant { get; set; }
        public DateTime Date { get; set; }
        public decimal Plan { get; set; }
    }

    public class PlanItem
    {
        public int ID { get; set; }
        public string Plant { get; set; }
        public string ItemName { get; set; }
        public string Profile { get; set; }
        public string Size { get; set; }
        public decimal PlanMT { get; set; }
        public decimal? ManualActualMT { get; set; }
        public int SortOrder { get; set; }
        public decimal? ActualMT { get; set; }
        public decimal Balance => PlanMT - (ActualMT ?? 0m);
    }

    public class PlanDay
    {
        public DateTime Date { get; set; }
        public decimal Plan { get; set; }
        public decimal? Actual { get; set; }
        public decimal? Variance => Actual.HasValue ? Actual.Value - Plan : (decimal?)null;
        public decimal? Achieved => Actual.HasValue && Plan > 0 ? Math.Round(Actual.Value * 100m / Plan, 0) : (decimal?)null;
    }

    public class PlanMix
    {
        public string Name { get; set; }
        public decimal MT { get; set; }
    }

    public class PlanPlant
    {
        public string Plant { get; set; }
        public string Title { get; set; }
        public string SubTitle { get; set; }
        public string ItemTitle { get; set; }
        public decimal CampaignPlan { get; set; }
        public decimal? ActualToDate { get; set; }
        public decimal Remaining => CampaignPlan - (ActualToDate ?? 0m);
        public DateTime? LastActualDate { get; set; }
        public decimal DayPlan { get; set; }
        public decimal? DayActual { get; set; }
        public decimal? DayVariance => DayActual.HasValue ? DayActual.Value - DayPlan : (decimal?)null;
        public int DaysLeft { get; set; }
        public decimal RequiredPerDay { get; set; }
        public decimal DueToDate { get; set; }
        public decimal? PlanAttainment => ActualToDate.HasValue && CampaignPlan > 0 ? Math.Round(ActualToDate.Value * 100m / CampaignPlan, 0) : (decimal?)null;
        public decimal? ScheduleAttainment => ActualToDate.HasValue && DueToDate > 0 ? Math.Round(ActualToDate.Value * 100m / DueToDate, 0) : (decimal?)null;
        public decimal Shortfall => ActualToDate.HasValue ? Math.Max(0m, DueToDate - ActualToDate.Value) : 0m;
        public decimal Ahead => ActualToDate.HasValue ? Math.Max(0m, ActualToDate.Value - DueToDate) : 0m;
        public string Status { get; set; }
        public string ActionText { get; set; }
        public List<PlanDay> Days { get; set; } = new List<PlanDay>();
        public List<PlanItem> Items { get; set; } = new List<PlanItem>();
        public List<PlanMix> DayMix { get; set; } = new List<PlanMix>();
        public bool ItemActualIsManual { get; set; }
    }

    public class PlanReport
    {
        public bool TablesMissing { get; set; }
        public List<PlanCampaign> Campaigns { get; set; } = new List<PlanCampaign>();
        public PlanCampaign Campaign { get; set; }
        public DateTime AsOf { get; set; }
        public DateTime Refreshed { get; set; }
        public List<PlanPlant> Plants { get; set; } = new List<PlanPlant>();
        public PlanPlant Plant(string code) => Plants.FirstOrDefault(p => p.Plant == code);
    }

    public class CommercialMonth
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public bool Exists { get; set; }
        public decimal? OrdersLcRebar { get; set; }
        public decimal? OrdersLcWireRod { get; set; }
        public decimal? OrdersCashRebar { get; set; }
        public decimal? OrdersCashWireRod { get; set; }
        public decimal? PlanLcRebar { get; set; }
        public decimal? PlanLcWireRod { get; set; }
        public decimal? PlanCashRebar { get; set; }
        public decimal? PlanCashWireRod { get; set; }
        public decimal? CollectionCash { get; set; }
        public decimal? CollectionSteefco { get; set; }
        public decimal? CollectionLc { get; set; }
        public string Remarks { get; set; }
        public string UpdatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }

        // Bound from the Supply Chain daily report
        public decimal? DispatchMonth { get; set; }
        public DateTime? DispatchAsOf { get; set; }

        private static decimal S(params decimal?[] v) => v.Sum(x => x ?? 0m);
        public decimal OrdersLc => S(OrdersLcRebar, OrdersLcWireRod);
        public decimal OrdersCash => S(OrdersCashRebar, OrdersCashWireRod);
        public decimal OrdersTotal => OrdersLc + OrdersCash;
        public decimal PlanLc => S(PlanLcRebar, PlanLcWireRod);
        public decimal PlanCash => S(PlanCashRebar, PlanCashWireRod);
        public decimal PlanTotal => PlanLc + PlanCash;
        public decimal Gap => OrdersTotal - PlanTotal;
        public string MonthName => new DateTime(Year, Month, 1).ToString("MMMM", CultureInfo.InvariantCulture);
    }

    public class PlanningRepository
    {
        private readonly DBHelper db = new DBHelper();
        public static readonly string[] PlantCodes = { "SMP", "RM1", "RM2" };

        public static bool IsMissingTable(SqlException ex) => ex.Number == 208;

        // ---------------------------------------------------------------- campaigns
        public List<PlanCampaign> GetCampaigns()
        {
            var table = db.GetTableFromQuery(
                "SELECT ID, Name, StartDate, EndDate, PreparedBy, Remarks FROM dbo.PlanCampaign WHERE StatusID = 1 ORDER BY StartDate DESC, ID DESC;");
            return table.Rows.Cast<DataRow>().Select(r => new PlanCampaign
            {
                ID = Convert.ToInt32(r["ID"]),
                Name = Convert.ToString(r["Name"]),
                StartDate = Convert.ToDateTime(r["StartDate"]).Date,
                EndDate = Convert.ToDateTime(r["EndDate"]).Date,
                PreparedBy = r["PreparedBy"] == DBNull.Value ? null : Convert.ToString(r["PreparedBy"]),
                Remarks = r["Remarks"] == DBNull.Value ? null : Convert.ToString(r["Remarks"])
            }).ToList();
        }

        public List<PlanDailyRow> GetDailyPlan(int campaignId)
        {
            var table = db.GetTableFromQuery(
                "SELECT Plant, PlanDate, PlanMT FROM dbo.PlanCampaignDaily WHERE CampaignID = @ID;",
                new SqlParameter("@ID", SqlDbType.Int) { Value = campaignId });
            return table.Rows.Cast<DataRow>().Select(r => new PlanDailyRow
            {
                Plant = Convert.ToString(r["Plant"]),
                Date = Convert.ToDateTime(r["PlanDate"]).Date,
                Plan = Convert.ToDecimal(r["PlanMT"])
            }).ToList();
        }

        public List<PlanItem> GetItems(int campaignId)
        {
            var table = db.GetTableFromQuery(
                "SELECT ID, Plant, ItemName, Profile, Size, PlanMT, ManualActualMT, SortOrder FROM dbo.PlanCampaignItem WHERE CampaignID = @ID ORDER BY Plant, SortOrder, ID;",
                new SqlParameter("@ID", SqlDbType.Int) { Value = campaignId });
            return table.Rows.Cast<DataRow>().Select(r => new PlanItem
            {
                ID = Convert.ToInt32(r["ID"]),
                Plant = Convert.ToString(r["Plant"]),
                ItemName = Convert.ToString(r["ItemName"]),
                Profile = r["Profile"] == DBNull.Value ? null : Convert.ToString(r["Profile"]),
                Size = r["Size"] == DBNull.Value ? null : Convert.ToString(r["Size"]),
                PlanMT = Convert.ToDecimal(r["PlanMT"]),
                ManualActualMT = r["ManualActualMT"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(r["ManualActualMT"]),
                SortOrder = Convert.ToInt32(r["SortOrder"])
            }).ToList();
        }

        // Saves the campaign header, its whole daily plan and its item plan (replaces the campaign's own rows only).
        public int SaveCampaign(PlanCampaign campaign, List<PlanDailyRow> daily, List<PlanItem> items, string user)
        {
            var parameters = new List<SqlParameter>
            {
                new SqlParameter("@ID", SqlDbType.Int) { Value = campaign.ID },
                new SqlParameter("@Name", SqlDbType.NVarChar, 100) { Value = campaign.Name },
                new SqlParameter("@Start", SqlDbType.Date) { Value = campaign.StartDate },
                new SqlParameter("@End", SqlDbType.Date) { Value = campaign.EndDate },
                new SqlParameter("@PreparedBy", SqlDbType.NVarChar, 100) { Value = (object)campaign.PreparedBy ?? DBNull.Value },
                new SqlParameter("@Remarks", SqlDbType.NVarChar, -1) { Value = (object)campaign.Remarks ?? DBNull.Value },
                new SqlParameter("@User", SqlDbType.NVarChar, 100) { Value = (object)user ?? DBNull.Value }
            };

            var sql = new System.Text.StringBuilder();
            sql.Append("SET XACT_ABORT ON; BEGIN TRANSACTION; DECLARE @C INT = @ID; ");
            sql.Append("IF @C > 0 UPDATE dbo.PlanCampaign SET Name = @Name, StartDate = @Start, EndDate = @End, PreparedBy = @PreparedBy, Remarks = @Remarks, UpdatedBy = @User, UpdatedDate = GETDATE() WHERE ID = @C; ");
            sql.Append("ELSE BEGIN INSERT dbo.PlanCampaign (Name, StartDate, EndDate, PreparedBy, Remarks, CreatedBy) VALUES (@Name, @Start, @End, @PreparedBy, @Remarks, @User); SET @C = SCOPE_IDENTITY(); END; ");
            sql.Append("DELETE dbo.PlanCampaignDaily WHERE CampaignID = @C; ");
            for (int i = 0; i < daily.Count; i++)
            {
                sql.Append("INSERT dbo.PlanCampaignDaily (CampaignID, Plant, PlanDate, PlanMT) VALUES (@C, @dp" + i + ", @dd" + i + ", @dv" + i + "); ");
                parameters.Add(new SqlParameter("@dp" + i, SqlDbType.NVarChar, 10) { Value = daily[i].Plant });
                parameters.Add(new SqlParameter("@dd" + i, SqlDbType.Date) { Value = daily[i].Date });
                parameters.Add(Dec("@dv" + i, daily[i].Plan, 3));
            }
            sql.Append("DELETE dbo.PlanCampaignItem WHERE CampaignID = @C; ");
            for (int i = 0; i < items.Count; i++)
            {
                sql.Append("INSERT dbo.PlanCampaignItem (CampaignID, Plant, ItemName, Profile, Size, PlanMT, ManualActualMT, SortOrder) VALUES (@C, @ip" + i + ", @in" + i + ", @ipr" + i + ", @is" + i + ", @iv" + i + ", @ia" + i + ", @io" + i + "); ");
                parameters.Add(new SqlParameter("@ip" + i, SqlDbType.NVarChar, 10) { Value = items[i].Plant });
                parameters.Add(new SqlParameter("@in" + i, SqlDbType.NVarChar, 100) { Value = items[i].ItemName });
                parameters.Add(new SqlParameter("@ipr" + i, SqlDbType.NVarChar, 10) { Value = (object)items[i].Profile ?? DBNull.Value });
                parameters.Add(new SqlParameter("@is" + i, SqlDbType.NVarChar, 20) { Value = (object)items[i].Size ?? DBNull.Value });
                parameters.Add(Dec("@iv" + i, items[i].PlanMT, 3));
                parameters.Add(Dec("@ia" + i, items[i].ManualActualMT, 3));
                parameters.Add(new SqlParameter("@io" + i, SqlDbType.Int) { Value = items[i].SortOrder });
            }
            sql.Append("COMMIT TRANSACTION; SELECT @C AS CampaignID;");

            var result = db.GetTableFromQuery(sql.ToString(), parameters.ToArray());
            return result.Rows.Count > 0 ? Convert.ToInt32(result.Rows[0]["CampaignID"]) : campaign.ID;
        }

        // ---------------------------------------------------------------- report
        public PlanReport GetReport(int? campaignId, DateTime? asOf, DateTime today)
        {
            var report = new PlanReport { Refreshed = today };
            try
            {
                report.Campaigns = GetCampaigns();
            }
            catch (SqlException ex) when (IsMissingTable(ex))
            {
                report.TablesMissing = true;
                return report;
            }

            report.Campaign = report.Campaigns.FirstOrDefault(x => x.ID == campaignId)
                ?? report.Campaigns.FirstOrDefault(x => x.StartDate <= today && x.EndDate >= today.AddDays(-1))
                ?? report.Campaigns.FirstOrDefault();
            if (report.Campaign == null)
                return report;

            var c = report.Campaign;
            DateTime date = (asOf ?? today.AddDays(-1)).Date;
            if (date > c.EndDate) date = c.EndDate;
            if (date < c.StartDate.AddDays(-1)) date = c.StartDate.AddDays(-1);
            report.AsOf = date;

            var plan = GetDailyPlan(c.ID);
            var items = GetItems(c.ID);
            FillMissingDailyPlan(plan, c);

            // Actual production: SMP from SMP Day Wise Production, RM1 / RM2 from Bundling Section.
            var smpActual = new Dictionary<DateTime, decimal>();
            var smpTable = db.GetTableFromQuery(
                "SELECT [Date] AS D, SUM(TotalCastedTon) AS T FROM dbo.SMPDayWiseProduction " +
                "WHERE StatusID = 1 AND [Date] >= @S AND [Date] <= @E GROUP BY [Date];",
                new SqlParameter("@S", SqlDbType.Date) { Value = c.StartDate },
                new SqlParameter("@E", SqlDbType.Date) { Value = date });
            foreach (DataRow r in smpTable.Rows)
                if (r["T"] != DBNull.Value)
                    smpActual[Convert.ToDateTime(r["D"]).Date] = Convert.ToDecimal(r["T"]);

            var bundles = db.GetTableFromQuery(
                "SELECT CAST([Date] AS date) AS D, Plant, Profile, Size, SUM(TheoriticalWeight) AS W FROM dbo.BundlingSection " +
                "WHERE StatusID = 1 AND [Date] >= @S AND [Date] < DATEADD(DAY, 1, @E) GROUP BY CAST([Date] AS date), Plant, Profile, Size;",
                new SqlParameter("@S", SqlDbType.Date) { Value = c.StartDate },
                new SqlParameter("@E", SqlDbType.Date) { Value = date });
            var rmRows = bundles.Rows.Cast<DataRow>()
                .Select(r => new
                {
                    Date = Convert.ToDateTime(r["D"]).Date,
                    Plant = NormalizePlant(Convert.ToString(r["Plant"])),
                    Profile = NormalizeProfile(Convert.ToString(r["Profile"])),
                    Size = NormalizeSize(Convert.ToString(r["Size"])),
                    W = r["W"] == DBNull.Value ? 0m : Convert.ToDecimal(r["W"])
                })
                .Where(r => r.Plant != null)
                .ToList();

            var titles = new Dictionary<string, string[]>
            {
                { "SMP", new[] { "SMP Production", "Steel Melting Plant", "SMP Grade Balance" } },
                { "RM1", new[] { "RM1 Production", "Rolling Mill 1", "RM1 Size Balance" } },
                { "RM2", new[] { "RM2 Production", "Rolling Mill 2", "RM2 Size Balance" } }
            };

            foreach (var code in PlantCodes)
            {
                var block = new PlanPlant { Plant = code, Title = titles[code][0], SubTitle = titles[code][1], ItemTitle = titles[code][2] };
                var actualByDay = code == "SMP"
                    ? smpActual
                    : rmRows.Where(r => r.Plant == code).GroupBy(r => r.Date).ToDictionary(g => g.Key, g => g.Sum(x => x.W));

                for (var d = c.StartDate; d <= c.EndDate; d = d.AddDays(1))
                {
                    var p = plan.FirstOrDefault(x => x.Plant == code && x.Date == d);
                    decimal actual;
                    block.Days.Add(new PlanDay
                    {
                        Date = d,
                        Plan = p == null ? 0m : p.Plan,
                        // Up to the reporting date a day without a posted record counts as 0 MT.
                        Actual = d <= date ? (actualByDay.TryGetValue(d, out actual) ? actual : 0m) : (decimal?)null
                    });
                }

                block.CampaignPlan = block.Days.Sum(x => x.Plan);
                block.ActualToDate = block.Days.Where(x => x.Actual.HasValue).Sum(x => x.Actual.Value);
                var postedDays = actualByDay.Keys.Where(k => k >= c.StartDate && k <= date).ToList();
                block.LastActualDate = postedDays.Count > 0 ? postedDays.Max() : (DateTime?)null;
                var today2 = block.Days.FirstOrDefault(x => x.Date == date);
                block.DayPlan = today2 == null ? 0m : today2.Plan;
                block.DayActual = today2 == null ? null : today2.Actual;
                block.DueToDate = block.Days.Where(x => x.Date <= date).Sum(x => x.Plan);
                block.DaysLeft = block.Days.Count(x => x.Date > date && x.Plan > 0);
                block.RequiredPerDay = block.DaysLeft > 0 ? Math.Round(Math.Max(0m, block.Remaining) / block.DaysLeft, 1) : Math.Max(0m, block.Remaining);

                // Grade / size balance
                foreach (var item in items.Where(i => i.Plant == code).OrderBy(i => i.SortOrder))
                {
                    if (code == "SMP")
                    {
                        item.ActualMT = item.ManualActualMT ?? 0m;
                    }
                    else
                    {
                        string profile = NormalizeProfile(item.Profile);
                        decimal? size = NormalizeSize(item.Size);
                        var match = rmRows.Where(r => r.Plant == code && r.Profile == profile && r.Size == size).ToList();
                        item.ActualMT = match.Count > 0 ? match.Sum(r => r.W) : (item.ManualActualMT ?? 0m);
                    }
                    block.Items.Add(item);
                }
                block.ItemActualIsManual = code == "SMP";

                // Product mix of the reporting day (rolling mills, from Bundling Section)
                if (code != "SMP")
                {
                    block.DayMix = rmRows.Where(r => r.Plant == code && r.Date == date)
                        .GroupBy(r => new { r.Profile, r.Size })
                        .Select(g => new PlanMix { Name = ItemLabel(g.Key.Profile, g.Key.Size), MT = g.Sum(x => x.W) })
                        .Where(m => m.MT > 0)
                        .OrderByDescending(m => m.MT)
                        .ToList();
                }

                SetStatus(block);
                report.Plants.Add(block);
            }
            return report;
        }

        // Daily targets already kept elsewhere in the portal, for the input page's "load targets" button.
        public List<PlanDailyRow> GetExistingTargets(DateTime start, DateTime end)
        {
            var list = new List<PlanDailyRow>();
            FillMissingDailyPlan(list, new PlanCampaign { StartDate = start.Date, EndDate = end.Date });
            return list;
        }

        private void FillMissingDailyPlan(List<PlanDailyRow> plan, PlanCampaign c)
        {
            // Dates without a plan row take the existing daily targets: SMP Day Wise Production plan, Rolling Mill daily targets.
            try
            {
                var smp = db.GetTableFromQuery(
                    "SELECT [Date] AS D, MAX(ProductionPlan) AS P FROM dbo.SMPDayWiseProduction WHERE StatusID = 1 AND [Date] >= @S AND [Date] <= @E GROUP BY [Date];",
                    new SqlParameter("@S", SqlDbType.Date) { Value = c.StartDate },
                    new SqlParameter("@E", SqlDbType.Date) { Value = c.EndDate });
                foreach (DataRow r in smp.Rows)
                {
                    var d = Convert.ToDateTime(r["D"]).Date;
                    if (r["P"] != DBNull.Value && !plan.Any(x => x.Plant == "SMP" && x.Date == d))
                        plan.Add(new PlanDailyRow { Plant = "SMP", Date = d, Plan = Convert.ToDecimal(r["P"]) });
                }
                var rm = db.GetTableFromQuery(
                    "SELECT Plant, TargetDate AS D, MAX(DailyProductionTarget) AS P FROM dbo.RollingMillDailyTargets WHERE StatusID = 1 AND TargetDate >= @S AND TargetDate <= @E GROUP BY Plant, TargetDate;",
                    new SqlParameter("@S", SqlDbType.Date) { Value = c.StartDate },
                    new SqlParameter("@E", SqlDbType.Date) { Value = c.EndDate });
                foreach (DataRow r in rm.Rows)
                {
                    var p = NormalizePlant(Convert.ToString(r["Plant"]));
                    var d = Convert.ToDateTime(r["D"]).Date;
                    if (p != null && r["P"] != DBNull.Value && !plan.Any(x => x.Plant == p && x.Date == d))
                        plan.Add(new PlanDailyRow { Plant = p, Date = d, Plan = Convert.ToDecimal(r["P"]) });
                }
            }
            catch (SqlException)
            {
                // the plan entered on the input page is used as it is
            }
        }

        private static void SetStatus(PlanPlant b)
        {
            if (!b.LastActualDate.HasValue)
            {
                b.Status = "NOT POSTED";
                b.ActionText = b.Plant + ": actual production is awaiting posting for the selected reporting period.";
                return;
            }
            decimal schedule = b.DueToDate > 0 ? (b.ActualToDate ?? 0m) * 100m / b.DueToDate : 100m;
            if (schedule >= 95m)
            {
                b.Status = "ON TRACK";
                b.ActionText = b.Plant + ": monitor variance and keep " + (b.Plant == "SMP" ? "grade" : "size") + " sequence aligned with remaining balance.";
            }
            else if (schedule >= 80m)
            {
                b.Status = "WATCH";
                b.ActionText = b.Plant + ": monitor variance and keep " + (b.Plant == "SMP" ? "grade" : "size") + " sequence aligned with remaining balance.";
            }
            else
            {
                b.Status = "BEHIND";
                b.ActionText = b.Plant + ": behind schedule by " + b.Shortfall.ToString("#,##0", CultureInfo.InvariantCulture) +
                    " MT; " + b.RequiredPerDay.ToString("#,##0", CultureInfo.InvariantCulture) + " MT/day needed for the remaining " +
                    b.DaysLeft + " planned days.";
            }
        }

        public static string NormalizePlant(string plant)
        {
            string p = (plant ?? "").Replace(" ", "").Trim().ToUpperInvariant();
            if (p == "RM1" || p == "RM01" || p == "ROLLINGMILL1" || p == "ROLLINGMILL01" || p == "ROLLINGMILL") return "RM1";
            if (p == "RM2" || p == "RM02" || p == "ROLLINGMILL2" || p == "ROLLINGMILL02") return "RM2";
            return null;
        }

        public static string NormalizeProfile(string profile)
        {
            string p = (profile ?? "").Trim().ToUpperInvariant();
            if (p.StartsWith("W")) return "WR";
            if (p == "RB" || p == "REBAR" || p == "R") return "RB";
            if (p == "RC" || p == "RIC" || p.StartsWith("REBAR IN COIL") || p == "REBAR COIL") return "RC";
            if (p == "PB" || p == "PLAIN BAR") return "PB";
            return p;
        }

        public static decimal? NormalizeSize(string size)
        {
            var m = Regex.Match(size ?? "", @"\d+(\.\d+)?");
            decimal value;
            return m.Success && decimal.TryParse(m.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out value) ? value : (decimal?)null;
        }

        private static string ItemLabel(string profile, decimal? size)
        {
            string s = size.HasValue ? size.Value.ToString("0.##", CultureInfo.InvariantCulture) : "?";
            switch (profile)
            {
                case "RB": return "R " + s;
                case "WR": return "WR " + s;
                case "RC": return "RIC " + s;
                case "PB": return "PB " + s;
                default: return (profile ?? "") + " " + s;
            }
        }

        // ---------------------------------------------------------------- commercial
        public CommercialMonth GetCommercial(int year, int month)
        {
            var data = new CommercialMonth { Year = year, Month = month };
            var table = db.GetTableFromQuery(
                "SELECT * FROM dbo.CommercialMonthly WHERE PeriodYear = @Y AND PeriodMonth = @M;",
                new SqlParameter("@Y", SqlDbType.Int) { Value = year },
                new SqlParameter("@M", SqlDbType.TinyInt) { Value = month });
            if (table.Rows.Count > 0)
            {
                DataRow r = table.Rows[0];
                Func<string, decimal?> d = col => r[col] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(r[col]);
                data.Exists = true;
                data.OrdersLcRebar = d("OrdersLcRebar");
                data.OrdersLcWireRod = d("OrdersLcWireRod");
                data.OrdersCashRebar = d("OrdersCashRebar");
                data.OrdersCashWireRod = d("OrdersCashWireRod");
                data.PlanLcRebar = d("PlanLcRebar");
                data.PlanLcWireRod = d("PlanLcWireRod");
                data.PlanCashRebar = d("PlanCashRebar");
                data.PlanCashWireRod = d("PlanCashWireRod");
                data.CollectionCash = d("CollectionCash");
                data.CollectionSteefco = d("CollectionSteefco");
                data.CollectionLc = d("CollectionLc");
                data.Remarks = r["Remarks"] == DBNull.Value ? null : Convert.ToString(r["Remarks"]);
                data.UpdatedBy = r["UpdatedBy"] == DBNull.Value ? null : Convert.ToString(r["UpdatedBy"]);
                data.UpdatedDate = r["UpdatedDate"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(r["UpdatedDate"]);
            }

            // Dispatch of the month from the latest Supply Chain daily report of that month.
            try
            {
                var start = new DateTime(year, month, 1);
                var dispatch = db.GetTableFromQuery(
                    "SELECT TOP 1 CAST(ReportDate AS date) AS D, MTDDispatch FROM dbo.SupplyChainDaily " +
                    "WHERE ISNULL(StatusID, 1) = 1 AND ReportDate >= @S AND ReportDate < @E ORDER BY ReportDate DESC, ID DESC;",
                    new SqlParameter("@S", SqlDbType.Date) { Value = start },
                    new SqlParameter("@E", SqlDbType.Date) { Value = start.AddMonths(1) });
                if (dispatch.Rows.Count > 0 && dispatch.Rows[0]["MTDDispatch"] != DBNull.Value)
                {
                    data.DispatchMonth = Convert.ToDecimal(dispatch.Rows[0]["MTDDispatch"]);
                    data.DispatchAsOf = Convert.ToDateTime(dispatch.Rows[0]["D"]);
                }
            }
            catch (SqlException)
            {
            }
            return data;
        }

        public List<int[]> GetCommercialMonths()
        {
            var table = db.GetTableFromQuery("SELECT PeriodYear, PeriodMonth FROM dbo.CommercialMonthly ORDER BY PeriodYear DESC, PeriodMonth DESC;");
            return table.Rows.Cast<DataRow>().Select(r => new[] { Convert.ToInt32(r["PeriodYear"]), Convert.ToInt32(r["PeriodMonth"]) }).ToList();
        }

        public void SaveCommercial(CommercialMonth m, string user)
        {
            db.GetTableFromQuery(
                "SET XACT_ABORT ON; BEGIN TRANSACTION; " +
                "UPDATE dbo.CommercialMonthly SET OrdersLcRebar = @a, OrdersLcWireRod = @b, OrdersCashRebar = @c, OrdersCashWireRod = @d, " +
                "PlanLcRebar = @e, PlanLcWireRod = @f, PlanCashRebar = @g, PlanCashWireRod = @h, CollectionCash = @i, CollectionSteefco = @j, CollectionLc = @k, " +
                "Remarks = @r, UpdatedBy = @u, UpdatedDate = GETDATE() WHERE PeriodYear = @Y AND PeriodMonth = @M; " +
                "IF @@ROWCOUNT = 0 INSERT dbo.CommercialMonthly (PeriodYear, PeriodMonth, OrdersLcRebar, OrdersLcWireRod, OrdersCashRebar, OrdersCashWireRod, " +
                "PlanLcRebar, PlanLcWireRod, PlanCashRebar, PlanCashWireRod, CollectionCash, CollectionSteefco, CollectionLc, Remarks, UpdatedBy, UpdatedDate) " +
                "VALUES (@Y, @M, @a, @b, @c, @d, @e, @f, @g, @h, @i, @j, @k, @r, @u, GETDATE()); COMMIT TRANSACTION;",
                new SqlParameter("@Y", SqlDbType.Int) { Value = m.Year },
                new SqlParameter("@M", SqlDbType.TinyInt) { Value = m.Month },
                Dec("@a", m.OrdersLcRebar, 3), Dec("@b", m.OrdersLcWireRod, 3), Dec("@c", m.OrdersCashRebar, 3), Dec("@d", m.OrdersCashWireRod, 3),
                Dec("@e", m.PlanLcRebar, 3), Dec("@f", m.PlanLcWireRod, 3), Dec("@g", m.PlanCashRebar, 3), Dec("@h", m.PlanCashWireRod, 3),
                Dec("@i", m.CollectionCash, 2), Dec("@j", m.CollectionSteefco, 2), Dec("@k", m.CollectionLc, 2),
                new SqlParameter("@r", SqlDbType.NVarChar, -1) { Value = string.IsNullOrWhiteSpace(m.Remarks) ? (object)DBNull.Value : m.Remarks.Trim() },
                new SqlParameter("@u", SqlDbType.NVarChar, 100) { Value = (object)user ?? DBNull.Value });
        }

        internal static SqlParameter Dec(string name, decimal? value, byte scale)
        {
            return new SqlParameter(name, SqlDbType.Decimal) { Precision = 18, Scale = scale, Value = (object)value ?? DBNull.Value };
        }

        public static string N(decimal? value, int decimals = 0)
        {
            if (!value.HasValue)
                return "0";
            string format = decimals <= 0 ? "#,##0" : "#,##0." + new string('#', decimals);
            return value.Value.ToString(format, CultureInfo.InvariantCulture);
        }

        public static string Signed(decimal? value, int decimals = 0)
        {
            if (!value.HasValue)
                return "0";
            return (value.Value > 0 ? "+" : "") + N(value, decimals);
        }
    }
}
