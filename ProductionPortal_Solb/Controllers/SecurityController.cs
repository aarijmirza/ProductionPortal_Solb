using BAL.Repositories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.SessionState;

namespace ProductionPortal_Solb.Controllers
{
    [SessionState(
    SessionStateBehavior.ReadOnly
    )]
    public class SecurityController : Controller
    {
        private readonly EhssMonthlyRepository ehss = new EhssMonthlyRepository();

        // GET: Security
        public ActionResult KPIlist()
        {
            return View();
        }
        public ActionResult KPIAdd()
        {
            return View();
        }

        public ActionResult FSadd()
        {
            return View("~/Views/Security/FireSystemKPI/FSadd.cshtml");
        }

        // EHSS Monthly Performance report (default: last completed month)
        [HttpGet]
        public ActionResult EhssReport(int? year, int? month)
        {
            var period = GetPeriod(year, month);
            if (!period.HasValue)
                return new HttpStatusCodeResult(400, "Invalid month.");

            return View("~/Views/Security/EhssReport.cshtml", ehss.GetReport(period.Value));
        }

        // EHSS Monthly Performance input form
        [HttpGet]
        public ActionResult EhssInput(int? year, int? month, int? saved)
        {
            var period = GetPeriod(year, month);
            if (!period.HasValue)
                return new HttpStatusCodeResult(400, "Invalid month.");

            ViewBag.Saved = saved == 1;
            return View("~/Views/Security/EhssInput.cshtml", ehss.GetReport(period.Value));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult EhssSave(int year, int month)
        {
            var period = GetPeriod(year, month);
            if (!period.HasValue)
                return new HttpStatusCodeResult(400, "Invalid month.");

            var form = Request.Unvalidated.Form;
            var entries = EhssMonthlyRepository.Indicators.Select(indicator => new EhssEntry
            {
                Key = indicator.Key,
                Target = form["Target_" + indicator.Key],
                Previous = form["Previous_" + indicator.Key],
                Current = form["Current_" + indicator.Key],
                Ytd = form["Ytd_" + indicator.Key],
                Trend = form["Trend_" + indicator.Key],
                Annual = form["Annual_" + indicator.Key],
                Remarks = form["Remarks_" + indicator.Key]
            }).ToList();

            ehss.Save(period.Value, entries, User.Identity.Name);
            return RedirectToAction("EhssInput", new { year = period.Value.Year, month = period.Value.Month, saved = 1 });
        }

        private static DateTime? GetPeriod(int? year, int? month)
        {
            var today = DateTime.UtcNow.AddHours(3).Date;
            var lastMonth = new DateTime(today.Year, today.Month, 1).AddMonths(-1);
            int y = year ?? lastMonth.Year;
            int m = month ?? lastMonth.Month;
            if (y < 2020 || y > 2099 || m < 1 || m > 12)
                return null;
            return new DateTime(y, m, 1);
        }
    }
}
