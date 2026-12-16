using BAL.Repositories;
using Newtonsoft.Json;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using System.Drawing;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Mvc;

namespace ProductionPortal_Solb.Controllers
{
    [Authorize]
    public class OperationsKpiController : Controller
    {
        private readonly OperationsKpiRepository repository = new OperationsKpiRepository();

        public ActionResult Index(int? year, int? month, string department)
        {
            var today = DateTime.UtcNow.AddHours(3).Date;
            var period = GetPeriod(year ?? today.Year, month ?? today.Month);
            if (!period.HasValue)
                return new HttpStatusCodeResult(400, "Invalid KPI month.");

            return View("Index", BuildReport(period.Value, department));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Save(int year, int month, int id, string actual, string department)
        {
            var period = GetPeriod(year, month);
            if (!period.HasValue)
                return new HttpStatusCodeResult(400, "Invalid KPI month.");

            var metric = LoadCatalog().SingleOrDefault(row => row.Id == id);
            if (metric == null || repository.GetPortalActuals(period.Value).ContainsKey(id))
                return new HttpStatusCodeResult(400, "Select a KPI that accepts monthly input.");

            decimal value;
            bool missing = string.IsNullOrWhiteSpace(actual);
            if (!missing && (!decimal.TryParse(actual, NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out value) ||
                    value < 0 || value > 9999999999999.999999M ||
                    decimal.Round(value, 6) != value || (metric.Unit == "%" && value > 100)))
            {
                TempData["KpiError"] = "Enter a non-negative value with up to six decimal places. Percentages must be between 0 and 100.";
                return RedirectToAction("Index", new { year, month, department });
            }

            repository.SaveMonthlyInput(period.Value, id, missing ? (decimal?)null :
                decimal.Parse(actual, CultureInfo.InvariantCulture), User.Identity.Name);
            TempData["KpiSuccess"] = metric.Label + (missing ? " cleared." : " saved.");
            return RedirectToAction("Index", new { year, month, department });
        }

        [HttpGet]
        public ActionResult Download(int year, int month, string department)
        {
            var period = GetPeriod(year, month);
            if (!period.HasValue)
                return new HttpStatusCodeResult(400, "Invalid KPI month.");

            var report = BuildReport(period.Value, department);
            using (var package = new ExcelPackage())
            {
                var sheet = package.Workbook.Worksheets.Add("Operations KPI");
                sheet.Cells[1, 1, 1, 8].Merge = true;
                sheet.Cells[1, 1].Value = "Operations KPI | " + report.Period.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
                sheet.Cells[1, 1].Style.Font.Size = 16;
                var headers = new[] { "Department", "Category", "KPI", "Unit", "Annual Target", "Monthly Target", "Monthly Actual", "Source" };
                for (int column = 0; column < headers.Length; column++)
                    sheet.Cells[3, column + 1].Value = headers[column];

                int row = 4;
                foreach (var metric in report.Metrics)
                {
                    sheet.Cells[row, 1].Value = metric.Department;
                    sheet.Cells[row, 2].Value = metric.Group;
                    sheet.Cells[row, 3].Value = metric.Label;
                    sheet.Cells[row, 4].Value = metric.Unit;
                    sheet.Cells[row, 5].Value = metric.AnnualTarget;
                    sheet.Cells[row, 6].Value = metric.MonthlyTarget;
                    sheet.Cells[row, 7].Value = metric.Actual;
                    sheet.Cells[row, 8].Value = metric.Automatic
                        ? (metric.Actual.HasValue ? "Portal" : "No portal data")
                        : (metric.Actual.HasValue ? "Manual" : "Pending entry");
                    row++;
                }

                var header = sheet.Cells[3, 1, 3, headers.Length];
                header.Style.Font.Bold = true;
                header.Style.Font.Color.SetColor(Color.White);
                header.Style.Fill.PatternType = ExcelFillStyle.Solid;
                header.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(126, 18, 50));
                sheet.Cells[3, 1, row - 1, headers.Length].AutoFilter = true;
                sheet.Cells[4, 5, row - 1, 7].Style.Numberformat.Format = "#,##0.######";
                sheet.Cells[4, 3, row - 1, 3].Style.WrapText = true;
                sheet.Cells[4, 1, row - 1, headers.Length].Style.VerticalAlignment = ExcelVerticalAlignment.Top;
                sheet.DefaultRowHeight = 30;
                var widths = new[] { 23, 35, 72, 16, 17, 17, 17, 20 };
                for (int column = 0; column < widths.Length; column++)
                    sheet.Column(column + 1).Width = widths[column];

                sheet.View.FreezePanes(4, 1);
                return File(package.GetAsByteArray(),
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    string.Format(CultureInfo.InvariantCulture, "Operations_KPI_{0:yyyy-MM}.xlsx", report.Period));
            }
        }

        private OperationsKpiReport BuildReport(DateTime period, string department)
        {
            var catalog = LoadCatalog();
            var departments = catalog.Select(row => row.Department).Distinct().ToList();
            department = departments.Contains(department) ? department : null;
            var portal = repository.GetPortalActuals(period);
            var monthlyInputs = repository.GetMonthlyInputs(period);

            var metrics = catalog.Where(metric => department == null || metric.Department == department).ToList();
            foreach (var metric in metrics)
            {
                decimal? actual;
                metric.Automatic = portal.TryGetValue(metric.Id, out actual);
                if (!metric.Automatic)
                    monthlyInputs.TryGetValue(metric.Id, out actual);

                metric.Actual = actual;
                if (period.Year != 2026)
                {
                    metric.AnnualTarget = null;
                    metric.MonthlyTarget = null;
                }
                else
                {
                    metric.MonthlyTarget = metric.MonthlyTargets[period.Month - 1];
                    if (metric.Unit == "%")
                    {
                        metric.AnnualTarget *= 100;
                        metric.MonthlyTarget *= 100;
                    }
                }
            }

            return new OperationsKpiReport
            {
                Period = period,
                Department = department,
                Departments = departments,
                Metrics = metrics
            };
        }

        private List<OperationsKpiMetric> LoadCatalog()
        {
            var file = Server.MapPath("~/App_Data/OperationsKpi2026.json");
            return JsonConvert.DeserializeObject<List<OperationsKpiMetric>>(System.IO.File.ReadAllText(file));
        }

        private static DateTime? GetPeriod(int year, int month)
        {
            if (year < 2000 || year > 2099 || month < 1 || month > 12)
                return null;

            return new DateTime(year, month, 1);
        }
    }

    public class OperationsKpiReport
    {
        public DateTime Period { get; set; }
        public string Department { get; set; }
        public List<string> Departments { get; set; }
        public List<OperationsKpiMetric> Metrics { get; set; }
    }

    public class OperationsKpiMetric
    {
        public int Id { get; set; }
        public string Department { get; set; }
        public string Group { get; set; }
        public string Label { get; set; }
        public string Unit { get; set; }
        public decimal? AnnualTarget { get; set; }
        public decimal?[] MonthlyTargets { get; set; }
        public decimal? MonthlyTarget { get; set; }
        public decimal? Actual { get; set; }
        public bool Automatic { get; set; }
    }
}
