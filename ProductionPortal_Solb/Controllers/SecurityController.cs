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
        private readonly SherMandateRepository sher = new SherMandateRepository();
        private readonly SecurityGateRepository gate = new SecurityGateRepository();
        private readonly ClinicMonthlyRepository clinic = new ClinicMonthlyRepository();
        private readonly FireDailyRepository fire = new FireDailyRepository();
        private readonly HsePerformanceRepository hse = new HsePerformanceRepository();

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

        // =================================================================
        // SHER Mandate Dashboard (EHSS)
        // =================================================================

        private static int SherYear(int? year)
        {
            int y = year ?? SherCalc.Today.Year;
            return y < 2020 || y > 2099 ? SherCalc.Today.Year : y;
        }

        private ActionResult SherTablesMissing()
        {
            ViewBag.Title = "SHER Mandate";
            return View("~/Views/Security/Sher/SherSetupMissing.cshtml");
        }

        [HttpGet]
        public ActionResult SherDashboard(int? year, string period)
        {
            var dashboard = sher.GetDashboard(SherYear(year), period);
            if (dashboard.TablesMissing)
                return SherTablesMissing();
            return View("~/Views/Security/Sher/SherDashboard.cshtml", dashboard);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SherAssessmentSave(int year, int quarter, string period)
        {
            if (quarter < 1 || quarter > 4)
                return new HttpStatusCodeResult(400, "Invalid quarter.");
            sher.SaveAssessment(SherYear(year), quarter, Request.Unvalidated.Form["Assessment"], User.Identity.Name);
            TempData["SherMessage"] = "Assessment saved.";
            return RedirectToAction("SherDashboard", new { year = SherYear(year), period });
        }

        // ---------------- Monthly target / actual entry ----------------
        [HttpGet]
        public ActionResult SherKpiInput(int? year, int? month)
        {
            int y = SherYear(year);
            int m = month ?? (y == SherCalc.Today.Year ? SherCalc.Today.Month : 12);
            if (m < 1 || m > 12)
                return new HttpStatusCodeResult(400, "Invalid month.");
            try
            {
                ViewBag.Year = y;
                ViewBag.Month = m;
                return View("~/Views/Security/Sher/SherKpiInput.cshtml", sher.GetKpis(y));
            }
            catch (System.Data.SqlClient.SqlException ex) when (SherMandateRepository.IsMissingTable(ex))
            {
                return SherTablesMissing();
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SherKpiSave(int year, int month)
        {
            if (month < 1 || month > 12)
                return new HttpStatusCodeResult(400, "Invalid month.");
            int y = SherYear(year);
            var form = Request.Unvalidated.Form;
            var entries = new List<SherKpi>();
            foreach (var kpi in sher.GetKpis(y))
            {
                if (form["Target_" + kpi.ID] == null && form["Actual_" + kpi.ID] == null)
                    continue;
                var entry = new SherKpi { ID = kpi.ID, ActualRemarks = form["Remarks_" + kpi.ID] };
                entry.Targets[month - 1] = SherMandateRepository.ParseNumber(form["Target_" + kpi.ID], kpi.IsPercent);
                entry.Actuals[month - 1] = SherMandateRepository.ParseNumber(form["Actual_" + kpi.ID], kpi.IsPercent);
                entries.Add(entry);
            }
            sher.SaveMonth(y, month, entries, User.Identity.Name);
            TempData["SherMessage"] = "Targets and actuals saved for " +
                new DateTime(y, month, 1).ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture) + ".";
            return RedirectToAction("SherKpiInput", new { year = y, month });
        }

        // ---------------- KPI master ----------------
        [HttpGet]
        public ActionResult SherKpiSetup(int? year)
        {
            int y = SherYear(year);
            try
            {
                ViewBag.Year = y;
                return View("~/Views/Security/Sher/SherKpiSetup.cshtml", sher.GetKpis(y));
            }
            catch (System.Data.SqlClient.SqlException ex) when (SherMandateRepository.IsMissingTable(ex))
            {
                return SherTablesMissing();
            }
        }

        [HttpGet]
        public ActionResult AddSherKpi(int? id, int? year)
        {
            try
            {
                SherKpi kpi;
                if (id.HasValue && id.Value > 0)
                {
                    kpi = sher.GetKpi(id.Value);
                    if (kpi == null)
                        return HttpNotFound();
                }
                else
                {
                    int y = SherYear(year);
                    kpi = new SherKpi { KpiYear = y, SortNo = sher.GetKpis(y).Select(k => k.SortNo).DefaultIfEmpty(0).Max() + 1 };
                }
                return View("~/Views/Security/Sher/SherKpiEdit.cshtml", kpi);
            }
            catch (System.Data.SqlClient.SqlException ex) when (SherMandateRepository.IsMissingTable(ex))
            {
                return SherTablesMissing();
            }
        }

        [HttpPost]
        [ActionName("AddSherKpi")]
        [ValidateAntiForgeryToken]
        public ActionResult SaveSherKpi(int? id, int year)
        {
            var form = Request.Unvalidated.Form;
            var existing = id.HasValue && id.Value > 0 ? sher.GetKpi(id.Value) : null;
            if (id.HasValue && id.Value > 0 && existing == null)
                return HttpNotFound();

            var kpi = new SherKpi
            {
                ID = existing?.ID ?? 0,
                KpiYear = existing?.KpiYear ?? SherYear(year),
                CorporateObjective = form["CorporateObjective"],
                CeoObjective = form["CeoObjective"],
                MandateObjective = form["MandateObjective"],
                KpiName = form["KpiName"],
                KpiDefinition = form["KpiDefinition"],
                UOM = form["UOM"],
                KpiType = form["KpiType"] == "Lower" ? "Lower" : "Higher",
                Aggregation = SherMandateRepository.NormalAgg(form["Aggregation"]),
                IsMandateKpi = form["IsMandateKpi"] == "Y",
                InScorecard = form["InScorecard"] == "Y",
                Initiatives = form["Initiatives"],
                Remarks = form["Remarks"],
                ActualRemarks = existing?.ActualRemarks
            };
            int sortNo;
            kpi.SortNo = int.TryParse(form["SortNo"], out sortNo) ? sortNo : 0;
            bool pct = kpi.IsPercent;
            kpi.PrevYear2Actual = SherMandateRepository.ParseNumber(form["PrevYear2Actual"], pct);
            kpi.PrevYearActual = SherMandateRepository.ParseNumber(form["PrevYearActual"], pct);
            kpi.AnnualTarget = SherMandateRepository.ParseNumber(form["AnnualTarget"], pct);
            for (int m = 1; m <= 12; m++)
                kpi.Targets[m - 1] = SherMandateRepository.ParseNumber(form["Target_" + m], pct);

            if (string.IsNullOrWhiteSpace(kpi.KpiName))
            {
                TempData["SherError"] = "KPI name is required.";
                return View("~/Views/Security/Sher/SherKpiEdit.cshtml", kpi);
            }

            sher.SaveKpi(kpi, User.Identity.Name);
            TempData["SherMessage"] = "KPI saved.";
            return RedirectToAction("SherKpiSetup", new { year = kpi.KpiYear });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult DeleteSherKpi(int id, int year)
        {
            sher.DeleteKpi(id, User.Identity.Name);
            TempData["SherMessage"] = "KPI removed.";
            return RedirectToAction("SherKpiSetup", new { year = SherYear(year) });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SherCopyYear(int fromYear, int toYear)
        {
            int copied = sher.CopyYear(SherYear(fromYear), SherYear(toYear), User.Identity.Name);
            TempData[copied > 0 ? "SherMessage" : "SherError"] = copied > 0
                ? copied + " KPIs copied from " + fromYear + " to " + toYear + ". Enter the new targets."
                : "Nothing copied: " + toYear + " already has KPIs, or " + fromYear + " has none.";
            return RedirectToAction("SherKpiSetup", new { year = SherYear(toYear) });
        }

        // ---------------- Initiatives ----------------
        [HttpGet]
        public ActionResult SherInitiatives(int? year)
        {
            int y = SherYear(year);
            try
            {
                ViewBag.Year = y;
                return View("~/Views/Security/Sher/SherInitiatives.cshtml", sher.GetInitiatives(y));
            }
            catch (System.Data.SqlClient.SqlException ex) when (SherMandateRepository.IsMissingTable(ex))
            {
                return SherTablesMissing();
            }
        }

        [HttpGet]
        public ActionResult AddSherInitiative(int? id, int? year)
        {
            try
            {
                SherInitiative item;
                if (id.HasValue && id.Value > 0)
                {
                    item = sher.GetInitiative(id.Value);
                    if (item == null)
                        return HttpNotFound();
                }
                else
                {
                    int y = SherYear(year);
                    item = new SherInitiative { KpiYear = y, SortNo = sher.GetInitiatives(y).Select(i => i.SortNo).DefaultIfEmpty(0).Max() + 1 };
                }
                return View("~/Views/Security/Sher/SherInitiativeEdit.cshtml", item);
            }
            catch (System.Data.SqlClient.SqlException ex) when (SherMandateRepository.IsMissingTable(ex))
            {
                return SherTablesMissing();
            }
        }

        [HttpPost]
        [ActionName("AddSherInitiative")]
        [ValidateAntiForgeryToken]
        public ActionResult SaveSherInitiative(int? id, int year)
        {
            var form = Request.Unvalidated.Form;
            var existing = id.HasValue && id.Value > 0 ? sher.GetInitiative(id.Value) : null;
            if (id.HasValue && id.Value > 0 && existing == null)
                return HttpNotFound();

            int sortNo;
            var item = new SherInitiative
            {
                ID = existing?.ID ?? 0,
                KpiYear = existing?.KpiYear ?? SherYear(year),
                SortNo = int.TryParse(form["SortNo"], out sortNo) ? sortNo : 0,
                InitiativeName = form["InitiativeName"],
                Description = form["Description"],
                ExpectedImpact = form["ExpectedImpact"],
                InitiativeOwner = form["InitiativeOwner"],
                StartDate = SherMandateRepository.ParseDate(form["StartDate"]),
                DueDate = SherMandateRepository.ParseDate(form["DueDate"]),
                ProgressSinceLast = form["ProgressSinceLast"],
                ActualCompletionDate = SherMandateRepository.ParseDate(form["ActualCompletionDate"]),
                Budget = form["Budget"],
                CurrentYearPlan = form["CurrentYearPlan"],
                CommittedPayments = form["CommittedPayments"],
                ActualPayments = form["ActualPayments"],
                OverallAssessment = form["OverallAssessment"]
            };

            var names = form.GetValues("TaskName") ?? new string[0];
            Func<string, int, string> at = (key, i) =>
            {
                var values = form.GetValues(key);
                return values != null && i < values.Length ? values[i] : null;
            };
            for (int i = 0; i < names.Length; i++)
            {
                int taskId;
                item.Tasks.Add(new SherTask
                {
                    ID = int.TryParse(at("TaskID", i), out taskId) ? taskId : 0,
                    TaskName = names[i],
                    Responsible = at("Responsible", i),
                    StartDate = SherMandateRepository.ParseDate(at("TaskStart", i)),
                    DueDate = SherMandateRepository.ParseDate(at("TaskDue", i)),
                    EndDate = SherMandateRepository.ParseDate(at("TaskEnd", i)),
                    Progress = SherMandateRepository.ParseNumber(at("TaskProgress", i), true),
                    Justification = at("Justification", i)
                });
            }

            if (string.IsNullOrWhiteSpace(item.InitiativeName))
            {
                TempData["SherError"] = "Initiative name is required.";
                SherCalc.EvaluateInitiative(item);
                return View("~/Views/Security/Sher/SherInitiativeEdit.cshtml", item);
            }

            sher.SaveInitiative(item, User.Identity.Name);
            TempData["SherMessage"] = "Initiative saved.";
            return RedirectToAction("SherInitiatives", new { year = item.KpiYear });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult DeleteSherInitiative(int id, int year)
        {
            sher.DeleteInitiative(id, User.Identity.Name);
            TempData["SherMessage"] = "Initiative removed.";
            return RedirectToAction("SherInitiatives", new { year = SherYear(year) });
        }

        // ---------------- Action logs ----------------
        [HttpGet]
        public ActionResult SherActions(int? year, int? editId)
        {
            int y = SherYear(year);
            try
            {
                ViewBag.Year = y;
                ViewBag.EditItem = editId.HasValue && editId.Value > 0 ? sher.GetAction(editId.Value) : null;
                return View("~/Views/Security/Sher/SherActions.cshtml", sher.GetActions(y));
            }
            catch (System.Data.SqlClient.SqlException ex) when (SherMandateRepository.IsMissingTable(ex))
            {
                return SherTablesMissing();
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult AddSherAction(int? id, int year)
        {
            var form = Request.Unvalidated.Form;
            var existing = id.HasValue && id.Value > 0 ? sher.GetAction(id.Value) : null;
            if (id.HasValue && id.Value > 0 && existing == null)
                return HttpNotFound();

            var item = new SherActionLog
            {
                ID = existing?.ID ?? 0,
                KpiYear = existing?.KpiYear ?? SherYear(year),
                ActionName = form["ActionName"],
                Description = form["Description"],
                ActionBy = form["ActionBy"],
                ReviewDate = SherMandateRepository.ParseDate(form["ReviewDate"]),
                Deadline = SherMandateRepository.ParseDate(form["Deadline"]),
                CompletionDate = SherMandateRepository.ParseDate(form["CompletionDate"]),
                Remarks = form["Remarks"]
            };
            if (string.IsNullOrWhiteSpace(item.ActionName))
            {
                TempData["SherError"] = "Action name is required.";
                return RedirectToAction("SherActions", new { year = item.KpiYear, editId = id });
            }

            sher.SaveAction(item, User.Identity.Name);
            TempData["SherMessage"] = "Action saved.";
            return RedirectToAction("SherActions", new { year = item.KpiYear });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult DeleteSherAction(int id, int year)
        {
            sher.DeleteAction(id, User.Identity.Name);
            TempData["SherMessage"] = "Action removed.";
            return RedirectToAction("SherActions", new { year = SherYear(year) });
        }

        // EHSS dashboards hub (Dashboard's > EHSS DASHBOARD)
        [HttpGet]
        public ActionResult EhssDashboard()
        {
            return View("~/Views/Security/EhssDashboard.cshtml");
        }

        // =================================================================
        // Security & Gate Operations (EHSS)
        // =================================================================

        private static void GatePeriod(int? year, int? month, out int y, out int m)
        {
            var today = SherCalc.Today;
            y = year ?? today.Year;
            if (y < 2020 || y > 2099)
                y = today.Year;
            m = month ?? (y == today.Year ? today.Month : 12);
            if (m < 1 || m > 12)
                m = today.Month;
        }

        [HttpGet]
        public ActionResult GateDashboard(int? year, int? month, string mode)
        {
            int y, m;
            GatePeriod(year, month, out y, out m);
            var report = gate.GetReport(y, m, mode);
            if (report.TablesMissing)
                return View("~/Views/Security/Gate/GateSetupMissing.cshtml");
            return View("~/Views/Security/Gate/GateDashboard.cshtml", report);
        }

        [HttpGet]
        public ActionResult GateInput(int? year, int? month)
        {
            int y, m;
            GatePeriod(year, month, out y, out m);
            try
            {
                ViewBag.YearMonths = gate.GetYear(y);
                return View("~/Views/Security/Gate/GateInput.cshtml", gate.GetMonth(y, m));
            }
            catch (System.Data.SqlClient.SqlException ex) when (SecurityGateRepository.IsMissingTable(ex))
            {
                return View("~/Views/Security/Gate/GateSetupMissing.cshtml");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult GateSave(int year, int month)
        {
            int y, m;
            GatePeriod(year, month, out y, out m);
            var form = Request.Unvalidated.Form;
            var data = new SecurityGateMonth
            {
                Year = y,
                Month = m,
                KeyHighlight = form["KeyHighlight"],
                Remarks = form["Remarks"]
            };

            var invalid = new List<string>();
            foreach (var field in SecurityGateRepository.Fields)
            {
                var text = (form[field.Key] ?? "").Trim().Replace(",", "");
                int value;
                if (text.Length == 0)
                    data.Set(field.Key, null);
                else if (int.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out value) && value >= 0)
                    data.Set(field.Key, value);
                else
                    invalid.Add(field.Label);
            }

            if (invalid.Count > 0)
            {
                TempData["GateError"] = "Enter whole numbers (0 or more) for: " + string.Join(", ", invalid) + ".";
                return RedirectToAction("GateInput", new { year = y, month = m });
            }

            gate.Save(data, User.Identity.Name);
            TempData["GateMessage"] = "Security & Gate figures saved for " +
                new DateTime(y, m, 1).ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture) + ".";
            return RedirectToAction("GateInput", new { year = y, month = m });
        }

        // =================================================================
        // Medical Clinic monthly report (EHSS)
        // =================================================================

        // Form columns used by each kind of row on the clinic input page.
        private static readonly Dictionary<string, string[]> ClinicColumns = new Dictionary<string, string[]>
        {
            { "EXT", new[] { "Name", "N1" } },
            { "DEPT", new[] { "Company", "Name", "N1", "N2", "N3" } },
            { "SICK", new[] { "T" } },
            { "DIAG", new[] { "Name", "N1" } },
            { "REF", new[] { "Name", "T" } },
            { "STOCK", new[] { "Name", "T", "N1" } },
            { "IMPR", new[] { "T" } },
            { "TRAIN", new[] { "Name", "T" } },
            { "PLAN", new[] { "T" } }
        };

        [HttpGet]
        public ActionResult ClinicReport(int? year, int? month)
        {
            int y, m;
            GatePeriod(year, month, out y, out m);
            var report = clinic.GetReport(y, m);
            if (report.TablesMissing)
                return View("~/Views/Security/Clinic/ClinicSetupMissing.cshtml");
            return View("~/Views/Security/Clinic/ClinicReport.cshtml", report);
        }

        [HttpGet]
        public ActionResult ClinicInput(int? year, int? month)
        {
            int y, m;
            GatePeriod(year, month, out y, out m);
            try
            {
                return View("~/Views/Security/Clinic/ClinicInput.cshtml", clinic.GetForInput(y, m));
            }
            catch (System.Data.SqlClient.SqlException ex) when (ClinicMonthlyRepository.IsMissingTable(ex))
            {
                return View("~/Views/Security/Clinic/ClinicSetupMissing.cshtml");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ClinicSave(int year, int month)
        {
            int y, m;
            GatePeriod(year, month, out y, out m);
            var form = Request.Unvalidated.Form;
            Func<string, int?> i = key => ClinicMonthlyRepository.ParseInt(form[key]);

            var data = new ClinicMonth
            {
                Year = y,
                Month = m,
                Doctors = i("Doctors"),
                MedRecord = i("MedRecord"),
                Nurses = i("Nurses"),
                FirstAidChecked = form["FirstAidChecked"],
                ShiftGeneral = i("ShiftGeneral"),
                ShiftLongMorning = i("ShiftLongMorning"),
                ShiftLongNight = i("ShiftLongNight"),
                AwarenessCampaign = form["AwarenessCampaign"],
                PrMonth = i("PrMonth"),
                PrYtd = i("PrYtd"),
                PrComplete = i("PrComplete"),
                WasteKg = ClinicMonthlyRepository.ParseDec(form["WasteKg"]),
                DisposalFacility = form["DisposalFacility"],
                Referred = i("Referred"),
                IncidentHigh = i("IncidentHigh"),
                IncidentMedium = i("IncidentMedium"),
                IncidentLow = i("IncidentLow"),
                IncidentNearMiss = i("IncidentNearMiss"),
                InjuryBurn = i("InjuryBurn"),
                InjuryWound = i("InjuryWound"),
                InjuryEye = i("InjuryEye"),
                InjuryFracture = i("InjuryFracture"),
                InjuryElectric = i("InjuryElectric"),
                SpecialNote = form["SpecialNote"]
            };

            foreach (var entry in ClinicColumns)
            {
                var columns = entry.Value.ToDictionary(c => c, c => form.GetValues(entry.Key + "_" + c) ?? new string[0]);
                int rows = columns.Values.Max(v => v.Length);
                Func<string, int, string> at = (c, r) => columns.ContainsKey(c) && r < columns[c].Length ? columns[c][r] : null;
                for (int r = 0; r < rows; r++)
                {
                    data.Lines.Add(new ClinicLine
                    {
                        Category = entry.Key,
                        SortNo = r + 1,
                        Company = at("Company", r),
                        ItemName = at("Name", r),
                        Num1 = ClinicMonthlyRepository.ParseDec(at("N1", r)),
                        Num2 = ClinicMonthlyRepository.ParseDec(at("N2", r)),
                        Num3 = ClinicMonthlyRepository.ParseDec(at("N3", r)),
                        Text1 = at("T", r)
                    });
                }
            }

            clinic.Save(data, User.Identity.Name);
            TempData["ClinicMessage"] = "Medical Clinic report saved for " +
                new DateTime(y, m, 1).ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture) + ".";
            return RedirectToAction("ClinicInput", new { year = y, month = m });
        }

        // =================================================================
        // Fire & Emergency Services daily log (EHSS)
        // =================================================================

        [HttpGet]
        public ActionResult FireDashboard(int? year, int? month)
        {
            int y, m;
            GatePeriod(year, month, out y, out m);
            var data = fire.GetMonth(y, m);
            if (data.TablesMissing)
                return View("~/Views/Security/Fire/FireSetupMissing.cshtml");
            return View("~/Views/Security/Fire/FireDashboard.cshtml", data);
        }

        [HttpGet]
        public ActionResult FireInput(int? year, int? month)
        {
            int y, m;
            GatePeriod(year, month, out y, out m);
            var data = fire.GetMonth(y, m);
            if (data.TablesMissing)
                return View("~/Views/Security/Fire/FireSetupMissing.cshtml");
            return View("~/Views/Security/Fire/FireInput.cshtml", data);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult FireSave(int year, int month)
        {
            int y, m;
            GatePeriod(year, month, out y, out m);
            var form = Request.Unvalidated.Form;
            var days = new List<FireDay>();
            int count = DateTime.DaysInMonth(y, m);
            for (int d = 1; d <= count; d++)
            {
                string k = "d" + d + "_";
                if (form[k + "posted"] == null)
                    continue;
                days.Add(new FireDay
                {
                    Date = new DateTime(y, m, d),
                    GenuineAlarms = FireDailyRepository.ParseInt(form[k + "G"]),
                    FalseAlarms = FireDailyRepository.ParseInt(form[k + "F"]),
                    SystemFaults = FireDailyRepository.ParseInt(form[k + "S"]),
                    EmergencyCalls = FireDailyRepository.ParseInt(form[k + "E"]),
                    IncidentsAttended = FireDailyRepository.ParseInt(form[k + "I"]),
                    Patrols = FireDailyRepository.ParseInt(form[k + "P"]),
                    Drills = FireDailyRepository.ParseInt(form[k + "R"]),
                    TruckStatus = form[k + "TS"],
                    Manpower = form[k + "MP"],
                    CommsSystem = form[k + "CS"],
                    PumpStatus = form[k + "PS"],
                    TrainingSessions = FireDailyRepository.ParseInt(form[k + "TN"]),
                    Participants = FireDailyRepository.ParseInt(form[k + "TP"]),
                    Remarks = form[k + "RM"]
                });
            }
            fire.SaveMonth(y, m, days, User.Identity.Name);
            TempData["FireMessage"] = "Fire & Emergency daily log saved for " +
                new DateTime(y, m, 1).ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture) + ".";
            return RedirectToAction("FireInput", new { year = y, month = m });
        }

        // =================================================================
        // HSE Performance Dashboard (EHSS)
        // =================================================================

        [HttpGet]
        public ActionResult HseDashboard(int? year, int? month, string mode)
        {
            int y, m;
            GatePeriod(year, month, out y, out m);
            var report = hse.GetReport(y, m, mode, SherCalc.Today);
            if (report.TablesMissing)
                return View("~/Views/Security/Hse/HseSetupMissing.cshtml");
            return View("~/Views/Security/Hse/HseDashboard.cshtml", report);
        }

        [HttpGet]
        public ActionResult HseInput(int? year, int? month)
        {
            int y, m;
            GatePeriod(year, month, out y, out m);
            try
            {
                ViewBag.YearMonths = hse.GetYear(y);
                ViewBag.HseTarget = hse.GetTarget(y);
                return View("~/Views/Security/Hse/HseInput.cshtml", hse.GetMonth(y, m));
            }
            catch (System.Data.SqlClient.SqlException ex) when (HsePerformanceRepository.IsMissingTable(ex))
            {
                return View("~/Views/Security/Hse/HseSetupMissing.cshtml");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult HseSave(int year, int month)
        {
            int y, m;
            GatePeriod(year, month, out y, out m);
            var form = Request.Unvalidated.Form;
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            var invalid = new List<string>();

            Func<string, string, decimal?> number = (name, label) =>
            {
                var text = (form[name] ?? "").Trim().Replace(",", "");
                decimal value;
                if (text.Length == 0)
                    return null;
                if (decimal.TryParse(text, System.Globalization.NumberStyles.Number, culture, out value) && value >= 0 && value < 10000000000000000m)
                    return Math.Round(value, 2);
                invalid.Add(label);
                return null;
            };

            var data = new HseMonth
            {
                Year = y,
                Month = m,
                ScoreInspection = form["ScoreInspection"],
                Remarks = form["Remarks"]
            };
            foreach (var field in HsePerformanceRepository.Fields)
            {
                var value = number(field.Key, field.Label);
                if (value.HasValue && field.Percent && value.Value > 100)
                {
                    invalid.Add(field.Label + " (0-100)");
                    value = null;
                }
                data.Set(field.Key, value);
            }

            var dateText = (form["LastLtiDate"] ?? "").Trim();
            if (dateText.Length > 0)
            {
                DateTime lti;
                if (DateTime.TryParseExact(dateText, "yyyy-MM-dd", culture, System.Globalization.DateTimeStyles.None, out lti))
                    data.LastLtiDate = lti.Date;
                else
                    invalid.Add("Last LTI date");
            }

            var target = new HseTarget
            {
                Year = y,
                RateBaseHours = number("T_RateBaseHours", "LTIFR / TRIFR base hours"),
                LtifrTarget = number("T_LtifrTarget", "LTIFR target"),
                TrifrTarget = number("T_TrifrTarget", "TRIFR target"),
                PpeTarget = number("T_PpeTarget", "PPE target"),
                TrainingTarget = number("T_TrainingTarget", "Training target"),
                CapaTarget = number("T_CapaTarget", "CAPA closure target"),
                InvestigationTarget = number("T_InvestigationTarget", "Investigation closure target"),
                MedicalTarget = number("T_MedicalTarget", "Medical examinations target"),
                Commitment = form["T_Commitment"]
            };

            if (invalid.Count > 0)
            {
                TempData["HseError"] = "Please correct: " + string.Join(", ", invalid) + ". Numbers must be 0 or more.";
                return RedirectToAction("HseInput", new { year = y, month = m });
            }

            hse.Save(data, target, User.Identity.Name);
            TempData["HseMessage"] = "HSE performance figures saved for " +
                new DateTime(y, m, 1).ToString("MMMM yyyy", culture) + ".";
            return RedirectToAction("HseInput", new { year = y, month = m });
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
