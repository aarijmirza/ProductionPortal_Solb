using BAL.Repositories;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Mvc;
using System.Web.SessionState;

namespace ProductionPortal_Solb.Controllers
{
    // Planning & Control: SMP / RM production plan, raw material planning & continuity, commercial dashboard.
    [SessionState(SessionStateBehavior.ReadOnly)]
    public class PlanningController : Controller
    {
        private readonly PlanningRepository plan = new PlanningRepository();
        private readonly RawMaterialPlanRepository raw = new RawMaterialPlanRepository();
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static DateTime Today => DateTime.UtcNow.AddHours(3).Date;

        private ActionResult SetupMissing()
        {
            return View("~/Views/Planning/PlanningSetupMissing.cshtml");
        }

        // ------------------------------------------------------------------ production plan
        [HttpGet]
        public ActionResult ProductionDashboard(int? campaignId, DateTime? date)
        {
            var report = plan.GetReport(campaignId, date, Today);
            if (report.TablesMissing)
                return SetupMissing();
            return View("~/Views/Planning/ProductionDashboard.cshtml", report);
        }

        [HttpGet]
        public ActionResult ProductionPlanInput(int? campaignId, bool? newPlan)
        {
            try
            {
                var campaigns = plan.GetCampaigns();
                ViewBag.Campaigns = campaigns;
                PlanCampaign campaign = newPlan == true ? null : (campaigns.FirstOrDefault(c => c.ID == campaignId) ?? campaigns.FirstOrDefault());
                if (campaign == null)
                {
                    var start = Today;
                    campaign = new PlanCampaign { Name = "Plan " + (campaigns.Count + 1) + " | " + start.ToString("MMM-yyyy", Inv), StartDate = start, EndDate = start.AddDays(29) };
                    ViewBag.Daily = new List<PlanDailyRow>();
                    ViewBag.Items = new List<PlanItem>();
                }
                else
                {
                    ViewBag.Daily = plan.GetDailyPlan(campaign.ID);
                    ViewBag.Items = plan.GetItems(campaign.ID);
                }
                return View("~/Views/Planning/ProductionPlanInput.cshtml", campaign);
            }
            catch (System.Data.SqlClient.SqlException ex) when (PlanningRepository.IsMissingTable(ex))
            {
                return SetupMissing();
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ProductionPlanSave(int campaignId)
        {
            var form = Request.Unvalidated.Form;
            var errors = new List<string>();
            DateTime start, end;
            bool okStart = DateTime.TryParseExact((form["StartDate"] ?? "").Trim(), "yyyy-MM-dd", Inv, DateTimeStyles.None, out start);
            bool okEnd = DateTime.TryParseExact((form["EndDate"] ?? "").Trim(), "yyyy-MM-dd", Inv, DateTimeStyles.None, out end);
            if (!okStart || !okEnd || end < start)
                errors.Add("Start and end dates (end on or after start)");
            else if ((end - start).TotalDays > 149)
                errors.Add("A plan can cover at most 150 days");

            var campaign = new PlanCampaign
            {
                ID = campaignId,
                Name = Clean(form["Name"], 100) ?? "Production plan",
                StartDate = start.Date,
                EndDate = end.Date,
                PreparedBy = Clean(form["PreparedBy"], 100),
                Remarks = Clean(form["Remarks"], 4000)
            };

            var daily = new List<PlanDailyRow>();
            if (errors.Count == 0)
            {
                for (var d = start.Date; d <= end.Date; d = d.AddDays(1))
                {
                    foreach (var plant in PlanningRepository.PlantCodes)
                    {
                        var value = Number(form["p_" + plant + "_" + d.ToString("yyyyMMdd", Inv)], plant + " plan " + d.ToString("dd-MMM", Inv), errors);
                        daily.Add(new PlanDailyRow { Plant = plant, Date = d.Date, Plan = value ?? 0m });
                    }
                }
            }

            var items = new List<PlanItem>();
            int count;
            int.TryParse(form["ItemCount"], out count);
            for (int i = 0; i < Math.Min(count, 60); i++)
            {
                string name = Clean(form["i" + i + "_name"], 100);
                string plant = (form["i" + i + "_plant"] ?? "").Trim().ToUpperInvariant();
                if (string.IsNullOrEmpty(name) || form["i" + i + "_remove"] == "1")
                    continue;
                if (!PlanningRepository.PlantCodes.Contains(plant))
                {
                    errors.Add("Plant of " + name);
                    continue;
                }
                var planMt = Number(form["i" + i + "_plan"], name + " plan", errors);
                items.Add(new PlanItem
                {
                    Plant = plant,
                    ItemName = name,
                    Profile = plant == "SMP" ? null : Clean(form["i" + i + "_profile"], 10),
                    Size = plant == "SMP" ? null : Clean(form["i" + i + "_size"], 20),
                    PlanMT = planMt ?? 0m,
                    ManualActualMT = Number(form["i" + i + "_actual"], name + " actual", errors),
                    SortOrder = items.Count(x => x.Plant == plant) + 1
                });
            }
            if (items.Count > 45)
                errors.Add("At most 45 grade / size lines");

            if (errors.Count > 0)
            {
                TempData["PlanError"] = "Please correct: " + string.Join(", ", errors.Distinct().Take(12)) + ".";
                return RedirectToAction("ProductionPlanInput", new { campaignId = campaignId > 0 ? (int?)campaignId : null, newPlan = campaignId > 0 ? (bool?)null : true });
            }

            int id = plan.SaveCampaign(campaign, daily, items, User.Identity.Name);
            TempData["PlanMessage"] = "Production plan \"" + campaign.Name + "\" saved.";
            return RedirectToAction("ProductionPlanInput", new { campaignId = id });
        }

        [HttpGet]
        public ActionResult ProductionPlanTargets(DateTime start, DateTime end)
        {
            if (end < start || (end - start).TotalDays > 149)
                return Json(new object[0], JsonRequestBehavior.AllowGet);
            var rows = plan.GetExistingTargets(start, end)
                .Select(r => new { plant = r.Plant, date = r.Date.ToString("yyyyMMdd", Inv), plan = r.Plan })
                .ToList();
            return Json(rows, JsonRequestBehavior.AllowGet);
        }

        // ------------------------------------------------------------------ raw material
        [HttpGet]
        public ActionResult RawMaterialDashboard(int? year, int? quarter)
        {
            int y = year ?? DefaultRawYear();
            var report = raw.GetReport(y, quarter, Today);
            if (report.TablesMissing)
                return SetupMissing();
            return View("~/Views/Planning/RawMaterialDashboard.cshtml", report);
        }

        [HttpGet]
        public ActionResult RawMaterialInput(int? year)
        {
            try
            {
                int y = year ?? DefaultRawYear();
                ViewBag.Materials = raw.GetMaterials(true);
                return View("~/Views/Planning/RawMaterialInput.cshtml", raw.GetYear(y));
            }
            catch (System.Data.SqlClient.SqlException ex) when (RawMaterialPlanRepository.IsMissingTable(ex))
            {
                return SetupMissing();
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult RawMaterialSave(int year)
        {
            var form = Request.Unvalidated.Form;
            var errors = new List<string>();
            if (year < 2020 || year > 2100)
                errors.Add("Year");

            var y = new RawMatYear
            {
                Year = year,
                SelectedQuarter = Math.Max(1, Math.Min(4, Int(form["SelectedQuarter"]) ?? 1)),
                DriPct = Number(form["DriPct"], "DRI %", errors) ?? 0m,
                HbiPct = Number(form["HbiPct"], "HBI %", errors) ?? 0m,
                ScrapPct = Number(form["ScrapPct"], "Scrap %", errors) ?? 0m,
                MetallicYieldPct = Number(form["MetallicYieldPct"], "Metallic yield %", errors) ?? 0m,
                DailyUseBasisDays = Int(form["DailyUseBasisDays"]) ?? 365,
                PreparedBy = Clean(form["PreparedBy"], 100)
            };
            if (y.MetallicYieldPct <= 0 || y.MetallicYieldPct > 100)
                errors.Add("Metallic yield % (1-100)");
            if (Math.Abs(y.DriPct + y.HbiPct + y.ScrapPct - 100m) > 0.5m)
                errors.Add("DRI + HBI + Scrap must be 100%");
            if (y.DailyUseBasisDays < 1 || y.DailyUseBasisDays > 366)
                errors.Add("Daily-use basis days (1-366)");
            for (int m = 0; m < 12; m++)
            {
                y.MonthMT[m] = Number(form["mt" + (m + 1)], "Production " + new DateTime(2000, m + 1, 1).ToString("MMM", Inv), errors) ?? 0m;
                y.MonthDays[m] = Math.Max(0, Math.Min(31, Int(form["md" + (m + 1)]) ?? 0));
            }

            var materials = new List<RawMatMaterial>();
            int count;
            int.TryParse(form["MaterialCount"], out count);
            for (int i = 0; i < Math.Min(count, 80); i++)
            {
                string p = "m" + i + "_";
                string name = Clean(form[p + "name"], 100);
                int id = Int(form[p + "id"]) ?? 0;
                if (string.IsNullOrEmpty(name))
                    continue;
                DateTime sdate;
                string kind = (form[p + "kind"] ?? "").Trim().ToUpperInvariant();
                string col = (form[p + "col"] ?? "").Trim();
                materials.Add(new RawMatMaterial
                {
                    ID = id,
                    ItemCode = Clean(form[p + "code"], 30),
                    Material = name,
                    Group = Clean(form[p + "group"], 50) ?? "Others",
                    UOM = (form[p + "uom"] ?? "").Trim().ToUpperInvariant() == "KG" ? "KG" : "MT",
                    SpecificUse = Number(form[p + "spec"], name + " specific use", errors),
                    StockQty = Number(form[p + "stock"], name + " stock", errors),
                    StockDate = DateTime.TryParseExact((form[p + "sdate"] ?? "").Trim(), "yyyy-MM-dd", Inv, DateTimeStyles.None, out sdate) ? sdate.Date : (DateTime?)null,
                    OnOrderQty = Number(form[p + "order"], name + " on order", errors),
                    ReorderCoverDays = Number(form[p + "rop"], name + " reorder days", errors),
                    MetallicKind = kind == "DRI" || kind == "HBI" || kind == "SCRAP" ? kind : null,
                    UseLiveStock = form[p + "live"] == "1",
                    ActualColumn = RawMaterialPlanRepository.ActualColumns.FirstOrDefault(c => c.Equals(col, StringComparison.OrdinalIgnoreCase)),
                    UnitPrice = Number(form[p + "price"], name + " price", errors),
                    SortOrder = i + 1,
                    Active = form[p + "active"] == "1"
                });
            }

            if (errors.Count > 0)
            {
                TempData["PlanError"] = "Please correct: " + string.Join(", ", errors.Distinct().Take(12)) + ".";
                return RedirectToAction("RawMaterialInput", new { year });
            }
            raw.Save(y, materials, User.Identity.Name);
            TempData["PlanMessage"] = "Raw material plan for " + year + " saved.";
            return RedirectToAction("RawMaterialInput", new { year });
        }

        private int DefaultRawYear()
        {
            try
            {
                var years = raw.GetYears();
                int next = Today.Year + 1;
                if (years.Contains(Today.Year) && Today.Month < 12) return Today.Year;
                if (years.Contains(next)) return next;
                return years.Count > 0 ? years.First() : Today.Year;
            }
            catch (System.Data.SqlClient.SqlException)
            {
                return Today.Year;
            }
        }

        // ------------------------------------------------------------------ commercial
        [HttpGet]
        public ActionResult CommercialDashboard(int? year, int? month)
        {
            try
            {
                int y, m;
                CommercialPeriod(year, month, out y, out m);
                ViewBag.Months = plan.GetCommercialMonths();
                return View("~/Views/Planning/CommercialDashboard.cshtml", plan.GetCommercial(y, m));
            }
            catch (System.Data.SqlClient.SqlException ex) when (PlanningRepository.IsMissingTable(ex))
            {
                return SetupMissing();
            }
        }

        [HttpGet]
        public ActionResult CommercialInput(int? year, int? month)
        {
            try
            {
                int y, m;
                CommercialPeriod(year, month, out y, out m);
                ViewBag.Months = plan.GetCommercialMonths();
                return View("~/Views/Planning/CommercialInput.cshtml", plan.GetCommercial(y, m));
            }
            catch (System.Data.SqlClient.SqlException ex) when (PlanningRepository.IsMissingTable(ex))
            {
                return SetupMissing();
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult CommercialSave(int year, int month)
        {
            var form = Request.Unvalidated.Form;
            var errors = new List<string>();
            if (year < 2020 || year > 2100 || month < 1 || month > 12)
                errors.Add("Month");
            var data = new CommercialMonth
            {
                Year = year,
                Month = month,
                OrdersLcRebar = Number(form["OrdersLcRebar"], "LC rebar orders", errors),
                OrdersLcWireRod = Number(form["OrdersLcWireRod"], "LC wire rod orders", errors),
                OrdersCashRebar = Number(form["OrdersCashRebar"], "Cash rebar orders", errors),
                OrdersCashWireRod = Number(form["OrdersCashWireRod"], "Cash wire rod orders", errors),
                PlanLcRebar = Number(form["PlanLcRebar"], "LC rebar plan", errors),
                PlanLcWireRod = Number(form["PlanLcWireRod"], "LC wire rod plan", errors),
                PlanCashRebar = Number(form["PlanCashRebar"], "Cash rebar plan", errors),
                PlanCashWireRod = Number(form["PlanCashWireRod"], "Cash wire rod plan", errors),
                CollectionCash = Number(form["CollectionCash"], "Cash collection", errors),
                CollectionSteefco = Number(form["CollectionSteefco"], "Steefco collection", errors),
                CollectionLc = Number(form["CollectionLc"], "LC collection", errors),
                Remarks = Clean(form["Remarks"], 4000)
            };
            if (errors.Count > 0)
            {
                TempData["PlanError"] = "Please correct: " + string.Join(", ", errors.Distinct()) + ". Numbers must be 0 or more.";
                return RedirectToAction("CommercialInput", new { year, month });
            }
            plan.SaveCommercial(data, User.Identity.Name);
            TempData["PlanMessage"] = "Commercial figures saved for " + new DateTime(year, month, 1).ToString("MMMM yyyy", Inv) + ".";
            return RedirectToAction("CommercialInput", new { year, month });
        }

        private void CommercialPeriod(int? year, int? month, out int y, out int m)
        {
            if (year.HasValue && month.HasValue && year.Value >= 2020 && year.Value <= 2100 && month.Value >= 1 && month.Value <= 12)
            {
                y = year.Value;
                m = month.Value;
                return;
            }
            var latest = plan.GetCommercialMonths().FirstOrDefault();
            var last = Today.AddMonths(-1);
            y = latest != null ? latest[0] : last.Year;
            m = latest != null ? latest[1] : last.Month;
        }

        // ------------------------------------------------------------------ helpers
        private static decimal? Number(string text, string label, List<string> errors)
        {
            text = (text ?? "").Trim().Replace(",", "");
            if (text.Length == 0)
                return null;
            decimal value;
            if (decimal.TryParse(text, NumberStyles.Number, Inv, out value) && value >= 0 && value < 100000000000000m)
                return value;
            errors.Add(label);
            return null;
        }

        private static int? Int(string text)
        {
            int value;
            return int.TryParse((text ?? "").Trim(), NumberStyles.Integer, Inv, out value) ? value : (int?)null;
        }

        private static string Clean(string text, int max)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;
            text = text.Trim();
            return text.Length > max ? text.Substring(0, max) : text;
        }
    }
}
