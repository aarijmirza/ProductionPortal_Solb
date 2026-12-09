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
        // Home dashboard: one-day summary for SMP, RM1 and RM2 (shown separately).
        [Authorize(Roles = "Administrator,User,Rolling Mill User,QC User,Sher,Supply Chain,Utility,Steel Making,WBOperator")]
        [Route("dashboard")]
        public ActionResult Index(DateTime? date)
        {
            DateTime selectedDate = (date ?? DateTime.Today).Date;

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
