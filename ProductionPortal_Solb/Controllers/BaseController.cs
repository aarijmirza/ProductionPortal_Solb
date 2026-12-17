using BAL.Repositories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;

namespace ProductionPortal_Solb.Controllers
{
    public class BaseController : Controller
    {
        // GET: Base
        protected void SetRollingMillMenuFlag()
        {
            var repo = new RollingMillRepository();

            var today = DateTime.Today;
            var tomorrow = today.AddDays(1);

            // Same result as RollingMillDetails().Any(today..tomorrow), but only
            // asks the database for one row instead of loading the whole table
            // on every request.
            ViewBag.HasRollingMillTodayData = repo.HasRollingMillDetailsForDate(today);
        }
        protected override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            SetRollingMillMenuFlag(); // 🔥 yahan call hoga har request pe
            base.OnActionExecuting(filterContext);
        }
    }
}