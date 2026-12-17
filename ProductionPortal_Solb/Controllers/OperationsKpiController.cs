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

        // Excel in the company "Scorecard measuring by KPIs" layout:
        // one row per KPI, Target / Actual for every month of the selected year.
        // Values come from BuildReport, the same as the page shows.
        [HttpGet]
        public ActionResult Download(int year, int month, string department)
        {
            var period = GetPeriod(year, month);
            if (!period.HasValue)
                return new HttpStatusCodeResult(400, "Invalid KPI month.");

            var months = Enumerable.Range(1, 12)
                .Select(m => BuildReport(new DateTime(year, m, 1), department))
                .ToList();
            var baseReport = months[period.Value.Month - 1];

            var headerFill = Color.FromArgb(204, 51, 0);     // CC3300
            var departmentFill = Color.FromArgb(192, 0, 0);  // C00000
            var groupFill = Color.FromArgb(242, 220, 219);
            var selectedFill = Color.FromArgb(255, 242, 204);

            const int firstMonthColumn = 5;                   // column E
            int lastColumn = firstMonthColumn + 12 * 2 - 1;   // column AB

            using (var package = new ExcelPackage())
            {
                var sheet = package.Workbook.Worksheets.Add("Operation");
                sheet.View.ShowGridLines = false;

                // ---- title block ----
                sheet.Cells[2, 2, 2, 5].Merge = true;
                sheet.Cells[2, 2].Value = "SOLB STEEL COMPANY";
                sheet.Cells[3, 2, 3, 3].Merge = true;
                sheet.Cells[3, 2].Value = "Scorecard measuring by KPIs";
                sheet.Cells[3, 4].Value = "Year";
                sheet.Cells[3, 5].Value = year;
                sheet.Cells[4, 2, 4, 3].Merge = true;
                sheet.Cells[4, 2].Value = "Department : " + (baseReport.Department ?? "Operation (Op)");
                sheet.Cells[4, 4].Value = "Month";

                for (int m = 0; m < 12; m++)
                {
                    int col = firstMonthColumn + m * 2;
                    sheet.Cells[4, col, 4, col + 1].Merge = true;
                    sheet.Cells[4, col].Value = CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedMonthName(m + 1);
                    sheet.Cells[6, col].Value = "Target";
                    sheet.Cells[6, col + 1].Value = "Actual";
                }

                sheet.Cells[6, 2].Value = "KPI Nomenclature";
                sheet.Cells[6, 3].Value = "Unit";
                sheet.Cells[6, 4].Value = "Annual Target";

                var titleBlock = sheet.Cells[2, 2, 4, 4];
                titleBlock.Style.Font.Bold = true;
                titleBlock.Style.Font.Size = 12;
                sheet.Cells[2, 2].Style.Font.Size = 14;
                sheet.Cells[2, 2, 3, 2].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                sheet.Cells[2, 2, 4, 3].Style.Border.BorderAround(ExcelBorderStyle.Thin);

                foreach (var range in new[] { sheet.Cells[3, 5], sheet.Cells[4, firstMonthColumn, 4, lastColumn], sheet.Cells[6, 2, 6, lastColumn] })
                {
                    range.Style.Font.Bold = true;
                    range.Style.Font.Color.SetColor(Color.White);
                    range.Style.Fill.PatternType = ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(headerFill);
                    range.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    range.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                }
                sheet.Cells[4, firstMonthColumn, 4, lastColumn].Style.Font.Size = 13;

                // selected month is marked in the month header
                int selectedCol = firstMonthColumn + (period.Value.Month - 1) * 2;
                sheet.Cells[4, selectedCol, 4, selectedCol + 1].Style.Fill.BackgroundColor.SetColor(departmentFill);

                // ---- KPI rows ----
                int row = 8;
                Func<OperationsKpiMetric, decimal?, decimal?> excelValue = (metric, value) =>
                    value.HasValue && metric.Unit == "%" ? value / 100m : value;

                foreach (var departmentSection in baseReport.Metrics.GroupBy(metric => metric.Department))
                {
                    var deptRange = sheet.Cells[row, 2, row, lastColumn];
                    sheet.Cells[row, 2].Value = departmentSection.Key;
                    deptRange.Style.Font.Bold = true;
                    deptRange.Style.Font.Size = 16;
                    deptRange.Style.Font.Color.SetColor(Color.White);
                    deptRange.Style.Fill.PatternType = ExcelFillStyle.Solid;
                    deptRange.Style.Fill.BackgroundColor.SetColor(departmentFill);
                    sheet.Row(row).Height = 24;
                    row++;

                    foreach (var group in departmentSection.GroupBy(metric => metric.Group))
                    {
                        var groupRange = sheet.Cells[row, 2, row, lastColumn];
                        sheet.Cells[row, 2].Value = group.Key;
                        groupRange.Style.Font.Bold = true;
                        groupRange.Style.Font.Size = 12;
                        groupRange.Style.Fill.PatternType = ExcelFillStyle.Solid;
                        groupRange.Style.Fill.BackgroundColor.SetColor(groupFill);
                        row++;

                        foreach (var metric in group)
                        {
                            string numberFormat = metric.Unit == "%" ? "0.0%" : "#,##0.###";

                            sheet.Cells[row, 2].Value = metric.Label;
                            sheet.Cells[row, 3].Value = metric.Unit;
                            sheet.Cells[row, 4].Value = excelValue(metric, metric.AnnualTarget);
                            sheet.Cells[row, 4].Style.Font.Bold = true;
                            sheet.Cells[row, 4].Style.Font.Color.SetColor(Color.FromArgb(0, 0, 255));

                            for (int m = 0; m < 12; m++)
                            {
                                var monthMetric = months[m].Metrics.FirstOrDefault(x => x.Id == metric.Id);
                                int col = firstMonthColumn + m * 2;
                                if (monthMetric != null)
                                {
                                    sheet.Cells[row, col].Value = excelValue(metric, monthMetric.MonthlyTarget);
                                    sheet.Cells[row, col + 1].Value = excelValue(metric, monthMetric.Actual);
                                }
                                sheet.Cells[row, col + 1].Style.Font.Bold = true;
                            }

                            sheet.Cells[row, 4, row, lastColumn].Style.Numberformat.Format = numberFormat;
                            row++;
                        }
                    }
                }

                int lastRow = Math.Max(row - 1, 6);

                // light shading on the selected month and borders on the whole table
                if (lastRow >= 8)
                {
                    var selectedRange = sheet.Cells[8, selectedCol, lastRow, selectedCol + 1];
                    foreach (var cell in selectedRange)
                    {
                        if (cell.Style.Fill.PatternType != ExcelFillStyle.Solid)
                        {
                            cell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                            cell.Style.Fill.BackgroundColor.SetColor(selectedFill);
                        }
                    }
                }

                var table = sheet.Cells[6, 2, lastRow, lastColumn];
                table.Style.Border.Top.Style = ExcelBorderStyle.Thin;
                table.Style.Border.Bottom.Style = ExcelBorderStyle.Thin;
                table.Style.Border.Left.Style = ExcelBorderStyle.Thin;
                table.Style.Border.Right.Style = ExcelBorderStyle.Thin;
                sheet.Cells[8, 3, lastRow, lastColumn].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                sheet.Cells[8, 2, lastRow, 2].Style.WrapText = true;

                sheet.Column(1).Width = 3;
                sheet.Column(2).Width = 58;
                sheet.Column(3).Width = 11;
                sheet.Column(4).Width = 15;
                for (int col = firstMonthColumn; col <= lastColumn; col++)
                    sheet.Column(col).Width = 12;
                sheet.Row(6).Height = 22;

                sheet.View.FreezePanes(7, 3);
                sheet.PrinterSettings.Orientation = eOrientation.Landscape;
                sheet.PrinterSettings.FitToPage = true;
                sheet.PrinterSettings.FitToWidth = 1;
                sheet.PrinterSettings.FitToHeight = 0;

                string fileName = string.Format(CultureInfo.InvariantCulture, "Operations_KPI_{0}{1}.xlsx",
                    year,
                    baseReport.Department == null ? "" : "_" + baseReport.Department.Replace(" ", "_"));

                return File(package.GetAsByteArray(),
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    fileName);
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
