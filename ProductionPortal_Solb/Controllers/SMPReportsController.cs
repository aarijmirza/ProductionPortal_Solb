using BAL.Repositories;
using DAL.Models;
using iTextSharp.text;
using iTextSharp.text.pdf;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Xml.Linq;

namespace ProductionPortal_Solb.Controllers
{
    public class SMPReportsController : Controller
    {
        SMPReportsRepository repo;
        public SMPReportsController()
        {
            repo = new SMPReportsRepository();
        }

        public ActionResult list()
        {
            return View();
        }
        public ActionResult ProductionSummary()
        {
            return View();
        }

        public ActionResult DailySummary(
            DateTime? from,
            DateTime? to,
            bool download = false)
        {
            DateTime startDate;
            DateTime endDate;
            ReportRange(from, to, out startDate, out endDate);

            SmpDailyPerformanceVM model =
                new SmpDailyReportsRepository()
                    .GetDailyPerformance(startDate, endDate);

            model.Download = download;

            return View(model);
        }

        public ActionResult IntegratedReport(
            DateTime? from,
            DateTime? to,
            bool download = false)
        {
            DateTime startDate;
            DateTime endDate;
            ReportRange(from, to, out startDate, out endDate);

            SmpIntegratedReportVM model =
                new SmpDailyReportsRepository()
                    .GetIntegratedReport(startDate, endDate);

            model.Download = download;

            return View(model);
        }

        public ActionResult CombinedSummary(
            DateTime? from,
            DateTime? to,
            bool download = false)
        {
            DateTime startDate;
            DateTime endDate;
            ReportRange(from, to, out startDate, out endDate);

            SmpCombinedSummaryVM model =
                new SmpDailyReportsRepository()
                    .GetCombinedSummary(startDate, endDate);

            model.Download = download;

            return View(model);
        }

        /* =========================================================
           COMBINED SUMMARY - formatted Excel (EPPlus)
           ========================================================= */
        public ActionResult CombinedSummaryExcel(
            DateTime? from,
            DateTime? to)
        {
            DateTime startDate;
            DateTime endDate;
            ReportRange(from, to, out startDate, out endDate);

            SmpCombinedSummaryVM model =
                new SmpDailyReportsRepository()
                    .GetCombinedSummary(startDate, endDate);

            byte[] bytes = BuildCombinedSummaryExcel(model);

            string name =
                "SMP_Combined_Summary_" +
                startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) +
                (endDate > startDate ? "_to_" + endDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "") +
                ".xlsx";

            return File(
                bytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                name);
        }

        private static byte[] BuildCombinedSummaryExcel(SmpCombinedSummaryVM model)
        {
            Color maroon = Color.FromArgb(139, 26, 26);
            Color lightMaroon = Color.FromArgb(250, 240, 240);
            Color grey = Color.FromArgb(242, 242, 242);
            Color noteFill = Color.FromArgb(253, 226, 226);
            const int lastCol = 7;

            string dateText = model.FromDate.Date == model.ToDate.Date
                ? model.FromDate.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture)
                : model.FromDate.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture) + "  to  " +
                  model.ToDate.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);

            using (var package = new ExcelPackage())
            {
                ExcelWorksheet ws = package.Workbook.Worksheets.Add("Combined Summary");
                ws.View.ShowGridLines = false;
                ws.Cells.Style.Font.Name = "Calibri";
                ws.Cells.Style.Font.Size = 10;

                ws.Column(1).Width = 18;
                ws.Column(2).Width = 30;
                ws.Column(3).Width = 9;
                ws.Column(4).Width = 15;
                ws.Column(5).Width = 14;
                ws.Column(6).Width = 13;
                ws.Column(7).Width = 9;

                Action<ExcelRange> box = range =>
                {
                    range.Style.Border.Top.Style = ExcelBorderStyle.Thin;
                    range.Style.Border.Bottom.Style = ExcelBorderStyle.Thin;
                    range.Style.Border.Left.Style = ExcelBorderStyle.Thin;
                    range.Style.Border.Right.Style = ExcelBorderStyle.Thin;
                    range.Style.Border.Top.Color.SetColor(Color.FromArgb(160, 160, 160));
                    range.Style.Border.Bottom.Color.SetColor(Color.FromArgb(160, 160, 160));
                    range.Style.Border.Left.Color.SetColor(Color.FromArgb(160, 160, 160));
                    range.Style.Border.Right.Color.SetColor(Color.FromArgb(160, 160, 160));
                };

                Action<ExcelRange, Color> fill = (range, color) =>
                {
                    range.Style.Fill.PatternType = ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(color);
                };

                Func<int, string> numberFormat = digits =>
                    digits > 0 ? "#,##0." + new string('0', digits) : "#,##0";

                int row = 1;

                // ---------- title ----------
                ws.Cells[row, 1, row, lastCol].Merge = true;
                ws.Cells[row, 1].Value = "SOLB STEEL COMPANY";
                ws.Cells[row, 1].Style.Font.Size = 18;
                ws.Cells[row, 1].Style.Font.Bold = true;
                ws.Cells[row, 1].Style.Font.Color.SetColor(maroon);
                ws.Cells[row, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                ws.Row(row).Height = 26;
                row++;

                ws.Cells[row, 1, row, lastCol].Merge = true;
                ws.Cells[row, 1].Value = "STEEL MAKING PLANT";
                ws.Cells[row, 1].Style.Font.Size = 12;
                ws.Cells[row, 1].Style.Font.Bold = true;
                ws.Cells[row, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                row++;

                ws.Cells[row, 1, row, lastCol].Merge = true;
                ws.Cells[row, 1].Value = "COMBINED SUMMARY REPORT  -  SCRAPYARD / EAF / LF / CCM";
                ws.Cells[row, 1].Style.Font.Size = 12;
                ws.Cells[row, 1].Style.Font.Bold = true;
                ws.Cells[row, 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                row += 2;

                // ---------- report info ----------
                ws.Cells[row, 1].Value = "Report Date";
                ws.Cells[row, 2, row, 3].Merge = true;
                ws.Cells[row, 2].Value = dateText;
                ws.Cells[row, 4].Value = "Printed On";
                ws.Cells[row, 5, row, lastCol].Merge = true;
                ws.Cells[row, 5].Value = DateTime.Now.ToString("dd-MM-yyyy HH:mm", CultureInfo.InvariantCulture);
                ws.Cells[row, 1].Style.Font.Bold = true;
                ws.Cells[row, 4].Style.Font.Bold = true;
                fill(ws.Cells[row, 1], grey);
                fill(ws.Cells[row, 4], grey);
                box(ws.Cells[row, 1, row, lastCol]);
                row += 2;

                // ---------- heats overview ----------
                ws.Cells[row, 1, row, 2].Merge = true;
                ws.Cells[row, 1].Value = "HEATS OVERVIEW";
                ws.Cells[row, 1].Style.Font.Bold = true;
                ws.Cells[row, 1].Style.Font.Color.SetColor(maroon);
                row++;

                int col = 1;
                foreach (var s in model.Sections)
                {
                    ws.Cells[row, col].Value = s.Code == "SCRAP" ? "Scrapyard" : s.Code;
                    ws.Cells[row + 1, col].Value = s.Heats;
                    col++;
                }
                var ovHead = ws.Cells[row, 1, row, model.Sections.Count];
                var ovVal = ws.Cells[row + 1, 1, row + 1, model.Sections.Count];
                ovHead.Style.Font.Bold = true;
                ovHead.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                fill(ovHead, grey);
                ovVal.Style.Font.Bold = true;
                ovVal.Style.Font.Size = 14;
                ovVal.Style.Font.Color.SetColor(maroon);
                ovVal.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                box(ws.Cells[row, 1, row + 1, model.Sections.Count]);
                ws.Row(row + 1).Height = 22;
                row += 3;

                // ---------- sections ----------
                int sectionNo = 0;
                foreach (var s in model.Sections)
                {
                    sectionNo++;

                    var title = ws.Cells[row, 1, row, lastCol];
                    title.Merge = true;
                    title.Value = sectionNo + ".  " + s.Title +
                                  (string.IsNullOrEmpty(s.TonBasis) ? "" : "      (specific consumption " + s.TonBasis + ")");
                    title.Style.Font.Bold = true;
                    title.Style.Font.Size = 12;
                    title.Style.Font.Color.SetColor(Color.White);
                    fill(title, maroon);
                    title.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    ws.Row(row).Height = 20;
                    row++;

                    if (!s.HasData)
                    {
                        var none = ws.Cells[row, 1, row, lastCol];
                        none.Merge = true;
                        none.Value = "No " + (s.Code == "SCRAP" ? "Scrapyard" : s.Code) + " entry for the selected date(s).";
                        none.Style.Font.Italic = true;
                        none.Style.Font.Color.SetColor(Color.Gray);
                        none.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        box(none);
                        row += 2;
                        continue;
                    }

                    // key figures: label row + value row
                    int k = 1;
                    foreach (var kpi in s.Kpis.Take(lastCol))
                    {
                        ws.Cells[row, k].Value = kpi.Label + (string.IsNullOrEmpty(kpi.Unit) ? "" : " [" + kpi.Unit + "]");
                        decimal number;
                        if (decimal.TryParse(kpi.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out number))
                        {
                            ws.Cells[row + 1, k].Value = number;
                            ws.Cells[row + 1, k].Style.Numberformat.Format = kpi.Value.Contains(".") ? "#,##0.0#" : "#,##0";
                        }
                        else
                        {
                            ws.Cells[row + 1, k].Value = kpi.Value;
                        }
                        k++;
                    }
                    int kpiCols = Math.Max(1, k - 1);
                    var kLabel = ws.Cells[row, 1, row, kpiCols];
                    var kValue = ws.Cells[row + 1, 1, row + 1, kpiCols];
                    kLabel.Style.Font.Color.SetColor(Color.FromArgb(90, 90, 90));
                    kLabel.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    kLabel.Style.WrapText = true;
                    fill(kLabel, lightMaroon);
                    kValue.Style.Font.Bold = true;
                    kValue.Style.Font.Size = 13;
                    kValue.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    fill(kValue, lightMaroon);
                    box(ws.Cells[row, 1, row + 1, kpiCols]);
                    ws.Row(row).Height = 26;
                    ws.Row(row + 1).Height = 21;
                    row += 3;

                    // detail table
                    string[] head = { "Group", "Parameter", "Unit", "Total", "Avg / Heat", "Specific", "Spec. Unit" };
                    for (int h = 0; h < head.Length; h++)
                        ws.Cells[row, h + 1].Value = head[h];
                    var headRange = ws.Cells[row, 1, row, lastCol];
                    headRange.Style.Font.Bold = true;
                    headRange.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    fill(headRange, grey);
                    box(headRange);
                    row++;

                    int groupStart = row;
                    string lastGroup = null;
                    bool shade = false;

                    foreach (var l in s.Lines)
                    {
                        if (l.Group != lastGroup)
                        {
                            if (lastGroup != null && row - 1 > groupStart)
                                ws.Cells[groupStart, 1, row - 1, 1].Merge = true;
                            groupStart = row;
                            lastGroup = l.Group;
                            ws.Cells[row, 1].Value = l.Group;
                            shade = !shade;
                        }

                        ws.Cells[row, 2].Value = l.Parameter;
                        ws.Cells[row, 3].Value = l.Unit;

                        if (l.AverageOnly || !l.Total.HasValue) ws.Cells[row, 4].Value = "-";
                        else
                        {
                            ws.Cells[row, 4].Value = Math.Round(l.Total.Value, l.Digits);
                            ws.Cells[row, 4].Style.Numberformat.Format = numberFormat(l.Digits);
                        }

                        if (!l.PerHeat.HasValue) ws.Cells[row, 5].Value = "-";
                        else
                        {
                            int d = l.AverageOnly ? l.Digits : Math.Max(l.Digits, 1);
                            ws.Cells[row, 5].Value = Math.Round(l.PerHeat.Value, d);
                            ws.Cells[row, 5].Style.Numberformat.Format = numberFormat(d);
                        }

                        if (!l.PerTon.HasValue) ws.Cells[row, 6].Value = "-";
                        else
                        {
                            ws.Cells[row, 6].Value = Math.Round(l.PerTon.Value, 2);
                            ws.Cells[row, 6].Style.Numberformat.Format = "#,##0.00";
                        }
                        ws.Cells[row, 7].Value = l.PerTon.HasValue ? l.PerTonUnit : "";

                        if (shade) fill(ws.Cells[row, 2, row, lastCol], Color.FromArgb(250, 250, 250));

                        // minus values in red
                        for (int c = 4; c <= 6; c++)
                        {
                            object v = ws.Cells[row, c].Value;
                            if (v is decimal && (decimal)v < 0m) ws.Cells[row, c].Style.Font.Color.SetColor(Color.Red);
                        }
                        row++;
                    }
                    if (lastGroup != null && row - 1 > groupStart)
                        ws.Cells[groupStart, 1, row - 1, 1].Merge = true;

                    int firstLine = row - s.Lines.Count;
                    if (s.Lines.Count > 0)
                    {
                        var body = ws.Cells[firstLine, 1, row - 1, lastCol];
                        box(body);
                        var grp = ws.Cells[firstLine, 1, row - 1, 1];
                        grp.Style.Font.Bold = true;
                        grp.Style.Font.Color.SetColor(maroon);
                        grp.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        ws.Cells[firstLine, 3, row - 1, 3].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        ws.Cells[firstLine, 3, row - 1, 3].Style.Font.Color.SetColor(Color.FromArgb(100, 100, 100));
                        ws.Cells[firstLine, 4, row - 1, 6].Style.HorizontalAlignment = ExcelHorizontalAlignment.Right;
                        ws.Cells[firstLine, 7, row - 1, 7].Style.Font.Color.SetColor(Color.FromArgb(100, 100, 100));
                    }

                    // notes, one per row
                    foreach (var note in s.Notes)
                    {
                        var n = ws.Cells[row, 1, row, lastCol];
                        n.Merge = true;
                        n.Value = "!  " + note;
                        n.Style.WrapText = true;
                        n.Style.Font.Color.SetColor(Color.FromArgb(139, 0, 0));
                        n.Style.VerticalAlignment = ExcelVerticalAlignment.Top;
                        fill(n, noteFill);
                        box(n);
                        ws.Row(row).Height = 14 * Math.Max(1, (int)Math.Ceiling(note.Length / 120.0));
                        row++;
                    }

                    row++;
                }

                // ---------- footer ----------
                var foot = ws.Cells[row, 1, row, lastCol];
                foot.Merge = true;
                foot.Value = "Totals are for all heats of the selected date(s). Avg / Heat = Total / heats. " +
                             "Specific: EAF per t tapped, LF per t liquid steel. Yield, times and temperatures are averages " +
                             "of the heats that have a value. Deleted heats are not counted.";
                foot.Style.WrapText = true;
                foot.Style.Font.Italic = true;
                foot.Style.Font.Size = 9;
                foot.Style.Font.Color.SetColor(Color.Gray);
                ws.Row(row).Height = 26;

                // ---------- print setup ----------
                ws.PrinterSettings.Orientation = eOrientation.Portrait;
                ws.PrinterSettings.PaperSize = ePaperSize.A4;
                ws.PrinterSettings.FitToPage = true;
                ws.PrinterSettings.FitToWidth = 1;
                ws.PrinterSettings.FitToHeight = 0;
                ws.PrinterSettings.HorizontalCentered = true;
                ws.PrinterSettings.TopMargin = 0.4m;
                ws.PrinterSettings.BottomMargin = 0.4m;
                ws.PrinterSettings.LeftMargin = 0.3m;
                ws.PrinterSettings.RightMargin = 0.3m;
                ws.HeaderFooter.OddFooter.RightAlignedText = "Page " + ExcelHeaderFooter.PageNumber + " of " + ExcelHeaderFooter.NumberOfPages;
                ws.HeaderFooter.OddFooter.LeftAlignedText = "Solb Steel - SMP Combined Summary";

                return package.GetAsByteArray();
            }
        }

        /* no date -> yesterday (SMP data is entered the next day) */
        private static void ReportRange(
            DateTime? from,
            DateTime? to,
            out DateTime startDate,
            out DateTime endDate)
        {
            startDate = (from ?? to ?? DateTime.Today.AddDays(-1)).Date;
            endDate = (to ?? startDate).Date;

            if (startDate > endDate)
            {
                DateTime temp = startDate;
                startDate = endDate;
                endDate = temp;
            }
        }
        public ActionResult StatisticReport()
        {
            return View();
        }

        [HttpGet]
        public ActionResult SMPDailyDashboard(
            DateTime? fromDate,
            DateTime? toDate)
        {
            DateTime startDate =
                fromDate.HasValue
                    ? fromDate.Value.Date
                    : DateTime.Today;

            DateTime endDate =
                toDate.HasValue
                    ? toDate.Value.Date
                    : startDate;


            if (startDate > endDate)
            {
                DateTime temp =
                    startDate;

                startDate =
                    endDate;

                endDate =
                    temp;
            }


            SMPDashboardVM model =
                repo.GetSMPDashboard(
                    startDate,
                    endDate
                );


            return View(
                model
            );
        }
    }
}