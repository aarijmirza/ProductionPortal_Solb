using BAL.Repositories;
using DAL.Models;
using DAL.Repository;
using OfficeOpenXml.FormulaParsing.Excel.Functions.Text;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;

namespace ProductionPortal_Solb.Controllers
{
    public class CMDDashboardController : Controller
    {
        DelayRespository repo;
        MaintenanceRepository mrepo;
        RollingMillTargetsRepository targetRepo;
        RollingMillDailyTargetRepository dailyTargetRepo;
        SMPReportsRepository smprepo;

        public CMDDashboardController()
        {
            repo = new DelayRespository();
            mrepo = new MaintenanceRepository();
            targetRepo = new RollingMillTargetsRepository();
            dailyTargetRepo = new RollingMillDailyTargetRepository();
            smprepo = new SMPReportsRepository();
        }

        // GET: CMDDashboard
        public ActionResult dashboard(
            DateTime? fromDate,
            DateTime? toDate)
        {
            DateTime selectedFromDate =
                (fromDate ?? DateTime.Today).Date;

            DateTime selectedToDate =
                (toDate ?? selectedFromDate).Date;

            if (selectedFromDate > selectedToDate)
            {
                DateTime temp = selectedFromDate;
                selectedFromDate = selectedToDate;
                selectedToDate = temp;
            }

            try
            {
                CMDPerformanceDashboardVM model =
                    mrepo.GetDashboard(
                        selectedFromDate,
                        selectedToDate
                    );

                if (model == null)
                {
                    model = new CMDPerformanceDashboardVM();
                }

                model.FromDate = selectedFromDate;
                model.ToDate = selectedToDate;

                /*
                 * Result set 1 of sp_GetCMDPerformanceDashboard is already the
                 * selected From..To period (one day when From = To), with the
                 * SMP plan in ComparisonPercentage. The old code executed the
                 * whole SP two more times just to rebuild a one-day value,
                 * which made the page very slow. Those calls are removed; the
                 * first card is filled below from SMPDayWiseProduction and the
                 * RM finished-product rule.
                 */
                model.DailyProduction =
                    model.DailyProduction ??
                    new ProductionSummaryVM();

                decimal smpDailyProductionPlan =
                    Math.Max(0M, model.DailyProduction.ComparisonPercentage);

                model.MTDProduction =
                    model.MTDProduction ??
                    new ProductionSummaryVM();

                model.YTDProduction =
                    model.YTDProduction ??
                    new ProductionSummaryVM();

                // =====================================================
                // RM1 / RM2 ACTUAL = RM PRODUCTION DASHBOARD RULE
                // Same Finished Product logic as the Rolling Mill
                // Production Dashboard (sp_GetDichargedHeat), so both
                // dashboards show the same RM numbers.
                // If the query fails, the stored-procedure values stay.
                // =====================================================
                try
                {
                    DateTime rmYearStart = new DateTime(selectedToDate.Year, 1, 1);
                    DateTime rmMonthStart = new DateTime(selectedToDate.Year, selectedToDate.Month, 1);

                    DateTime rmFetchStart =
                        selectedFromDate < rmYearStart ? selectedFromDate : rmYearStart;

                    var rmDays =
                        mrepo.GetRollingMillFinishedByDay(rmFetchStart, selectedToDate);

                    Func<DateTime, string, decimal> rmSum = (start, plant) =>
                        rmDays
                            .Where(x => x.Key >= start && x.Key <= selectedToDate && x.Value.Key == plant)
                            .Sum(x => x.Value.Value);

                    // First card = selected From..To (one day when From = To).
                    model.DailyProduction.RM1 = rmSum(selectedFromDate, "RM1");
                    model.DailyProduction.RM2 = rmSum(selectedFromDate, "RM2");
                    model.MTDProduction.RM1 = rmSum(rmMonthStart, "RM1");
                    model.MTDProduction.RM2 = rmSum(rmMonthStart, "RM2");
                    model.YTDProduction.RM1 = rmSum(rmYearStart, "RM1");
                    model.YTDProduction.RM2 = rmSum(rmYearStart, "RM2");
                }
                catch (Exception rmEx)
                {
                    ViewBag.RMProductionWarning =
                        "RM finished-product query failed, showing stored-procedure data: " +
                        rmEx.Message;
                }

                model.Downtime =
                    model.Downtime ??
                    new List<DowntimeSummaryVM>();

                // Downtime %: SMP from SMPDelayDaywise, RM1/RM2 from PlantDelay.
                // If the query fails, the stored-procedure values stay.
                try
                {
                    model.Downtime =
                        mrepo.GetDowntimeFromTables(selectedFromDate, selectedToDate);
                }
                catch (Exception dtEx)
                {
                    ViewBag.RMProductionWarning =
                        "Downtime table query failed, showing stored-procedure data: " +
                        dtEx.Message;
                }

                model.EquipmentFailures =
                    model.EquipmentFailures ??
                    new List<TopFailureVM>();

                model.RCAFailures =
                    model.RCAFailures ??
                    new List<TopFailureVM>();

                // =====================================================
                // RCA NORMALIZATION
                // =====================================================
                // 1. All approved Root Cause categories are returned
                //    for SMP, RM1 and RM2.
                // 2. Duplicate Root Causes are merged.
                // 3. Duplicate DelayHours are summed.
                // 4. Missing Root Causes are returned with 0 hours.
                //
                // This keeps the View simple and avoids Dictionary<,>
                // usage in Razor on the older .NET Framework compiler.
                // RCA now follows the selected From/To filter and reads
                // directly from SMPDelayDaywise (SMP) and
                // PlantDelay + FailureAnalysis (RM1/RM2).
                // If that query fails, keep the stored-procedure result.
                try
                {
                    model.RCAFailures =
                        mrepo.GetRCAFailuresFromTables(
                            selectedFromDate,
                            selectedToDate
                        );
                }
                catch (Exception rcaEx)
                {
                    ViewBag.RCAWarning =
                        "RCA table query failed, showing stored-procedure data: " +
                        rcaEx.Message;
                }

                model.RCAFailures =
                    NormalizeRCAFailures(
                        model.RCAFailures
                    );

                model.ClosureRates =
                    model.ClosureRates ??
                    new List<ClosureRateVM>();

                model.TopDelays =
                    model.TopDelays ??
                    new List<CMDTopDelayVM>();

                // =====================================================
                // PRODUCTION TARGET PERIODS
                // =====================================================
                DateTime monthStartDate =
                    new DateTime(
                        selectedToDate.Year,
                        selectedToDate.Month,
                        1
                    );

                DateTime yearStartDate =
                    new DateTime(
                        selectedToDate.Year,
                        1,
                        1
                    );

                ViewBag.SMPDailyTarget = smpDailyProductionPlan;
                ViewBag.SMPProductionPlan = smpDailyProductionPlan;

                // First card SMP actual + plan for the selected From..To,
                // read directly from SMPDayWiseProduction.
                try
                {
                    var smpPeriod =
                        mrepo.GetSMPDayWiseProductionTotals(
                            selectedFromDate,
                            selectedToDate
                        );

                    model.DailyProduction.SMP = smpPeriod.Key;
                    model.DailyProduction.ComparisonPercentage = smpPeriod.Value;
                    ViewBag.SMPDailyTarget = smpPeriod.Value;
                    ViewBag.SMPProductionPlan = smpPeriod.Value;
                }
                catch (Exception smpEx)
                {
                    ViewBag.RMProductionWarning =
                        "SMP period query failed, showing stored-procedure data: " +
                        smpEx.Message;
                }

                var smpDashboard = smprepo.GetSMPDashboard(selectedFromDate, selectedToDate);
                ViewBag.SMPMTDProductionPlan = smpDashboard.MTDTarget;
                ViewBag.SMPYTDProductionPlan = smpDashboard.YTDTarget;

                // =====================================================
                // RM1 / RM2 TARGETS
                // Source: RollingMillDailyTargetRepository.
                // Daily = saved target for selected To Date only.
                // MTD = month start through selected date.
                // YTD = Jan-01 through selected date.
                // =====================================================

                // First card plan = selected From..To (one day when From = To).
                ViewBag.RM1ProductionPlan =
                    GetRollingMillProductionPlan(
                        selectedFromDate,
                        selectedToDate,
                        "RM1"
                    );

                ViewBag.RM2ProductionPlan =
                    GetRollingMillProductionPlan(
                        selectedFromDate,
                        selectedToDate,
                        "RM2"
                    );

                // Month To Date
                ViewBag.RM1MTDProductionPlan =
                    GetRollingMillProductionPlan(
                        monthStartDate,
                        selectedToDate,
                        "RM1"
                    );

                ViewBag.RM2MTDProductionPlan =
                    GetRollingMillProductionPlan(
                        monthStartDate,
                        selectedToDate,
                        "RM2"
                    );

                // Year To Date
                ViewBag.RM1YTDProductionPlan =
                    GetRollingMillProductionPlan(
                        yearStartDate,
                        selectedToDate,
                        "RM1"
                    );

                ViewBag.RM2YTDProductionPlan =
                    GetRollingMillProductionPlan(
                        yearStartDate,
                        selectedToDate,
                        "RM2"
                    );

                return View(model);
            }
            catch (Exception ex)
            {
                TempData["Error"] =
                    "CMD dashboard could not be loaded. " +
                    ex.Message;

                SetEmptyProductionPlans();

                CMDPerformanceDashboardVM model =
                    new CMDPerformanceDashboardVM
                    {
                        FromDate = selectedFromDate,
                        ToDate = selectedToDate,

                        DailyProduction =
                            new ProductionSummaryVM(),

                        MTDProduction =
                            new ProductionSummaryVM(),

                        YTDProduction =
                            new ProductionSummaryVM(),

                        Downtime =
                            new List<DowntimeSummaryVM>(),

                        EquipmentFailures =
                            new List<TopFailureVM>(),

                        RCAFailures =
                            new List<TopFailureVM>(),

                        ClosureRates =
                            new List<ClosureRateVM>(),

                        TopDelays =
                            new List<CMDTopDelayVM>()
                    };

                return View(model);
            }
        }

        // =============================================================
        // SUM RM DAILY PRODUCTION TARGET FOR ANY DATE RANGE
        // =============================================================
        private decimal GetRollingMillProductionPlan(
            DateTime fromDate,
            DateTime toDate,
            string plant)
        {
            // All daily targets are loaded ONCE per request (one DB call)
            // instead of one call per day per plant.
            EnsureRollingMillTargetsLoaded(fromDate, toDate);

            decimal totalPlan = 0M;

            for (
                DateTime targetDate = fromDate.Date;
                targetDate <= toDate.Date;
                targetDate = targetDate.AddDays(1)
            )
            {
                decimal dailyTarget;

                if (rmTargetCache.TryGetValue(
                        targetDate.ToString("yyyy-MM-dd") + "|" + plant.Trim().ToUpperInvariant(),
                        out dailyTarget))
                {
                    totalPlan += dailyTarget;
                }
            }

            return totalPlan;
        }

        private Dictionary<string, decimal> rmTargetCache;
        private DateTime rmTargetCacheFrom;
        private DateTime rmTargetCacheTo;

        private void EnsureRollingMillTargetsLoaded(DateTime fromDate, DateTime toDate)
        {
            if (rmTargetCache != null &&
                fromDate.Date >= rmTargetCacheFrom &&
                toDate.Date <= rmTargetCacheTo)
            {
                return;
            }

            // Load from Jan-01 of the To Date year (covers Daily, MTD, YTD)
            // or from the selected From Date if that is earlier.
            DateTime loadFrom = new DateTime(toDate.Year, 1, 1);
            if (fromDate.Date < loadFrom) loadFrom = fromDate.Date;
            DateTime loadTo = toDate.Date;

            rmTargetCache =
                (dailyTargetRepo.GetAll(loadFrom, loadTo) ?? new List<RollingMillDailyTargetBLL>())
                    .Where(x => x != null && x.TargetDate.HasValue && !string.IsNullOrWhiteSpace(x.Plant))
                    .GroupBy(x => x.TargetDate.Value.Date.ToString("yyyy-MM-dd") + "|" + x.Plant.Trim().ToUpperInvariant())
                    .ToDictionary(
                        g => g.Key,
                        g => Convert.ToDecimal(
                            g.OrderByDescending(x => (x.StatusID ?? 1) == 1)
                             .ThenByDescending(x => x.ID)
                             .First()
                             .DailyProductionTarget ?? 0M));

            rmTargetCacheFrom = loadFrom;
            rmTargetCacheTo = loadTo;
        }

        private static List<TopFailureVM> NormalizeRCAFailures(List<TopFailureVM> source)
        {
            return (source ?? new List<TopFailureVM>())
                .Where(row => row != null && !string.IsNullOrWhiteSpace(row.Plant) &&
                    !string.IsNullOrWhiteSpace(row.Name))
                .GroupBy(row => row.Plant.Trim().ToUpperInvariant())
                .SelectMany(plant => plant.GroupBy(row => NormalizeRCALabel(row.Name.Trim()),
                    StringComparer.OrdinalIgnoreCase)
                    .Select(cause => new TopFailureVM
                    {
                        Plant = plant.Key,
                        Name = cause.Key,
                        DelayHours = cause.Sum(row => row.DelayHours)
                    }))
                .Where(row => row.DelayHours > 0m)
                .ToList();
        }

        private static string NormalizeRCALabel(string label)
        {
            return string.Equals(label, "Undetectable / Unpredictable Failure",
                StringComparison.OrdinalIgnoreCase) ? "Undetectable failure" : label;
        }

        private void SetEmptyProductionPlans()
        {
            ViewBag.SMPDailyTarget = 0M;
            ViewBag.SMPProductionPlan = 0M;
            ViewBag.SMPMTDProductionPlan = 0M;
            ViewBag.SMPYTDProductionPlan = 0M;

            ViewBag.RM1ProductionPlan = 0M;
            ViewBag.RM2ProductionPlan = 0M;
            ViewBag.RM1MTDProductionPlan = 0M;
            ViewBag.RM2MTDProductionPlan = 0M;
            ViewBag.RM1YTDProductionPlan = 0M;
            ViewBag.RM2YTDProductionPlan = 0M;
        }
    }
}
