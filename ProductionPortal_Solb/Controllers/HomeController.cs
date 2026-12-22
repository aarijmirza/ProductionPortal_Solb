using BAL.Repositories;
using System;
using System.Linq;
using System.Web.Mvc;
using System.Web.SessionState;
using WebAPICode.Helpers;

namespace ProductionPortal_Solb.Controllers
{
    [SessionState(SessionStateBehavior.ReadOnly)]
    public class HomeController : BaseController
    {
        [Authorize]
        public ActionResult Forms()
        {
            var grants = HttpContext.Items["PortalFormControllers"] as string[];
            if (grants == null || PortalFormAccess.HasPermission(grants, "Home", "Detail"))
                return RedirectToAction("Index");
            return View();
        }

        // Home dashboard: one-day summary for SMP, RM1 and RM2 (shown separately).
        [Authorize]
        [Route("dashboard")]
        public ActionResult Index(DateTime? date)
        {
            if (HttpContext.Items["PortalFormControllers"] == null &&
                !new[] { "Administrator", "User", "Rolling Mill User", "Rolling Mill 1", "Rolling Mill 2", "QC User", "Sher", "Supply Chain", "Utility", "Steel Making", "WBOperator" }.Any(User.IsInRole))
                return new HttpUnauthorizedResult();

            // Opens on the previous day's data; Today / any date can still be picked.
            DateTime selectedDate = (date ?? DateTime.Today.AddDays(-1)).Date;

            PlantDailySummaryVM model;

            try
            {
                model = new ExecutiveDashboardRepository().GetPlantDailySummary(selectedDate);
            }
            catch (Exception ex)
            {
                ViewBag.SummaryError = "Daily plant summary could not be loaded. " + ex.Message;
                model = new PlantDailySummaryVM
                {
                    Date = selectedDate,
                    MonthStart = new DateTime(selectedDate.Year, selectedDate.Month, 1)
                };
            }

            return View(model);
        }
    }
}
