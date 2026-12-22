using BAL.Repositories;
using DAL.Models;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Web;
using System.Web.Mvc;

namespace ProductionPortal_Solb.Controllers
{
    public class ExecutiveController : Controller
    {
        // GET: Executive
        public ActionResult list()
        {
            return View();
        }
        public ActionResult dashboard(
            DateTime? fromDate,
            DateTime? toDate)
        {
            DateTime selectedFromDate = (fromDate ?? DateTime.Today).Date;
            DateTime selectedToDate = (toDate ?? selectedFromDate).Date;

            if (selectedFromDate > selectedToDate)
            {
                DateTime swap = selectedFromDate;
                selectedFromDate = selectedToDate;
                selectedToDate = swap;
            }

            try
            {
                ExecutiveDashboardRepository repository =
                    new ExecutiveDashboardRepository();

                ExecutiveOperationsDashboardVM model =
                    repository.GetExecutiveDashboard(
                        selectedFromDate,
                        selectedToDate);

                // Total downtime from the delay tables (SMP: SMPDelayDaywise,
                // RM1/RM2: PlantDelay) so it matches the SMP and CMD dashboards.
                try
                {
                    decimal downtime =
                        repository.GetTotalDowntimeMinutesFromTables(selectedFromDate, selectedToDate);

                    if (model.Summary != null)
                        model.Summary.TotalDowntimeMinutes = downtime;

                    if (model.Departments != null)
                    {
                        foreach (var dept in model.Departments)
                        {
                            if (dept.SecondaryText != null &&
                                dept.SecondaryText.TrimStart().StartsWith("Delay ", StringComparison.OrdinalIgnoreCase))
                            {
                                dept.SecondaryText = "Delay " + downtime.ToString("0") + " min";
                            }
                        }
                    }
                }
                catch (Exception dtEx)
                {
                    ViewBag.DowntimeWarning = "Downtime could not be read from the delay tables: " + dtEx.Message;
                }

                // SMP yield / availability and utilities with the same rules
                // as the SMP Daily Dashboard and the Rolling Mill Dashboard.
                try
                {
                    ApplyAlignedMetrics(
                        model,
                        repository.GetAlignedMetrics(selectedFromDate, selectedToDate));
                }
                catch (Exception amEx)
                {
                    ViewBag.AlignedMetricsWarning = "Plant-level metrics could not be aligned: " + amEx.Message;
                }

                return View("dashboard", model);
            }
            catch (Exception ex)
            {
                TempData["Error"] =
                    "Executive dashboard could not be loaded. " +
                    ex.Message;

                ExecutiveOperationsDashboardVM model =
                    new ExecutiveOperationsDashboardVM
                    {
                        FromDate = selectedFromDate,
                        ToDate = selectedToDate,
                        GeneratedOn = DateTime.Now
                    };

                return View("dashboard", model);
            }
        }

        private static void ApplyAlignedMetrics(
            ExecutiveOperationsDashboardVM model,
            ExecutiveAlignedMetrics aligned)
        {
            if (model == null || aligned == null)
                return;

            var summary = model.Summary;
            if (summary == null)
                return;

            // ---- SMP yield / availability (SMP dashboard rule) ----
            summary.SMPYield = aligned.SMPYield;
            summary.SMPAvailability = aligned.SMPAvailability;

            // ---- Maintenance closure: RM (PlantDelay) + SMP (SMPDelayDaywise) counter measures ----
            summary.MaintenanceClosure = aligned.MaintenanceClosure;

            // ---- Utilities: SMP and Rolling Mills shown separately ----
            model.Utilities = aligned.Utilities ?? new List<UtilityComplianceVM>();

            UtilityComplianceVM powerLine =
                model.Utilities.FirstOrDefault(u => u.UtilityName.StartsWith("SMP Power")) ??
                model.Utilities.FirstOrDefault(u => u.UtilityName.StartsWith("RM Power"));

            summary.PowerConsumption = powerLine != null ? powerLine.Actual : 0m;
            summary.PowerTarget = powerLine != null ? powerLine.Target : 0m;

            // ---- Scores that depend on yield / availability (same formulas as the SP) ----
            decimal smpActual = model.SelectedProduction != null ? model.SelectedProduction.SMP : 0m;
            decimal smpPlan = model.SelectedProduction != null ? model.SelectedProduction.SMPPlan : 0m;
            Func<decimal, decimal> cap = v => v > 100m ? 100m : (v < 0m ? 0m : v);

            decimal productionScore = smpPlan > 0m ? cap(smpActual * 100m / smpPlan) : 0m;
            decimal dispatchScore = summary.DispatchMTDTarget > 0m ? cap(summary.DispatchMTD * 100m / summary.DispatchMTDTarget) : 0m;

            summary.HealthScore =
                (productionScore + cap(summary.SMPYield) + cap(summary.SMPAvailability) +
                 dispatchScore + cap(summary.MaintenanceClosure)) / 5m;

            if (model.Departments != null)
            {
                var smpDept = model.Departments.FirstOrDefault(d => d.DepartmentCode == "SMP");
                if (smpDept != null)
                {
                    smpDept.Score = Math.Round(
                        (productionScore + cap(summary.SMPYield) + cap(summary.SMPAvailability)) / 3m, 1);
                    smpDept.SecondaryText = "Yield " + summary.SMPYield.ToString("0.0") + "%";
                }

                var cmdDept = model.Departments.FirstOrDefault(d => d.DepartmentCode == "CMD");
                if (cmdDept != null)
                {
                    cmdDept.Score = Math.Round(summary.MaintenanceClosure, 1);
                    cmdDept.PrimaryText = "Closure " + summary.MaintenanceClosure.ToString("0.0") + "%";
                }
            }

            // ---- Top risks: replace the old mixed-plant utility risk ----
            if (model.TopRisks != null)
            {
                var risks = model.TopRisks
                    .Where(r => r.RiskDetail != "Consumption is above the configured per-ton target.")
                    .ToList();

                var worst = model.Utilities
                    .Where(u => u.Target > 0m && u.Actual > u.Target)
                    .OrderByDescending(u => u.VariancePercentage)
                    .FirstOrDefault();

                if (worst != null)
                {
                    risks.Add(new OperationalRiskVM
                    {
                        RiskTitle = worst.UtilityName + " consumption",
                        RiskDetail = "Consumption is above the configured per-ton target.",
                        RiskValue = "+" + worst.VariancePercentage.ToString("0.0") + "%",
                        RiskScore = Math.Abs(worst.VariancePercentage),
                        Severity = worst.VariancePercentage > 10m ? "High" : "Medium"
                    });
                }

                int rank = 1;
                model.TopRisks = risks
                    .OrderByDescending(r => r.RiskScore)
                    .ThenBy(r => r.RiskTitle)
                    .Take(5)
                    .Select(r => { r.Rank = rank++; return r; })
                    .ToList();
            }
        }

        // GET: Executive/FGReport?date=yyyy-MM-dd
        // Production, Dispatch and Stock (own page, not on the dashboard).
        public ActionResult FGReport(DateTime? date)
        {
            // The selected date (default yesterday) is the production/stock day shown on the report;
            // dispatch is read for the following day.
            DateTime today = DateTime.UtcNow.AddHours(3).Date;
            DateTime yesterday = today.AddDays(-1);
            DateTime dataDate = (date ?? yesterday).Date;
            ExecutiveFGReportVM model;

            if (!ModelState.IsValid || dataDate == DateTime.MinValue.Date || dataDate > yesterday)
            {
                ViewBag.FGReportError = "Select a valid report date up to yesterday.";
                ViewBag.FGDataDate = yesterday;
                ViewBag.FGSelectedDate = today;
                return View("FGReport", new ExecutiveFGReportVM
                {
                    ReportDate = yesterday,
                    ProductionDate = yesterday
                });
            }

            DateTime dispatchDate = dataDate.AddDays(1);
            ViewBag.FGDataDate = dataDate;
            ViewBag.FGSelectedDate = dispatchDate;

            try
            {
                model = new ExecutiveDashboardRepository().GetExecutiveFGReport(dataDate, dispatchDate);
            }
            catch (Exception ex)
            {
                ViewBag.FGReportError =
                    "Production, Dispatch and Stock report could not be loaded. " + ex.Message;

                model = new ExecutiveFGReportVM();
            }

            model.ReportDate = dataDate;
            model.ProductionDate = dataDate;
            return View("FGReport", model);
        }
    }
}