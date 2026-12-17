using BAL.Repositories;
using ClosedXML.Excel;
using DAL.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.SessionState;

namespace ProductionPortal_Solb.Controllers
{
    [SessionState(SessionStateBehavior.ReadOnly)]
    public class MaintenanceController : Controller
    {
        public const int FailureAnalysisMaximumFileSizeMb = 100;
        private readonly DelayRespository repo;

        public MaintenanceController()
        {
            repo = new DelayRespository();
        }

        // =========================================================
        // LIST
        // =========================================================

        public ActionResult list(
            DateTime? steelFromDate,
            DateTime? steelToDate,
            string[] steelPlant,
            string[] steelAgency,
            string[] steelDelayType,
            DateTime? rollingFromDate,
            DateTime? rollingToDate,
            string[] rollingPlant,
            string[] rollingAgency,
            string[] rollingDelayType,
            string tab = null)
        {
            DateTime steelStartDate =
                steelFromDate ?? DateTime.Today;

            DateTime steelEndDate =
                steelToDate ?? DateTime.Today;

            DateTime rollingStartDate =
                rollingFromDate ?? DateTime.Today;

            DateTime rollingEndDate =
                rollingToDate ?? DateTime.Today;


            if (steelStartDate.Date > steelEndDate.Date)
            {
                DateTime temp =
                    steelStartDate;

                steelStartDate =
                    steelEndDate;

                steelEndDate =
                    temp;
            }


            if (rollingStartDate.Date > rollingEndDate.Date)
            {
                DateTime temp =
                    rollingStartDate;

                rollingStartDate =
                    rollingEndDate;

                rollingEndDate =
                    temp;
            }


            string activeTab =
                string.Equals(
                    tab,
                    "rolling",
                    StringComparison.OrdinalIgnoreCase
                )
                    ? "rolling"
                    : "steel";


            string steelPlantCsv =
                ToCsv(
                    steelPlant
                );

            string steelAgencyCsv =
                ToCsv(
                    steelAgency
                );

            string steelDelayTypeCsv =
                ToCsv(
                    steelDelayType
                );


            string rollingPlantCsv =
                ToCsv(
                    rollingPlant
                );

            string rollingAgencyCsv =
                ToCsv(
                    rollingAgency
                );

            string rollingDelayTypeCsv =
                ToCsv(
                    rollingDelayType
                );


            List<PlantDelayBLL> rollingAgencyRows =
                repo.GetMaintenanceRecordsBySource(
                    rollingStartDate.Date,
                    rollingEndDate.Date,
                    "RollingMill",
                    rollingPlantCsv,
                    null,
                    null,
                    false
                )
                ?? new List<PlantDelayBLL>();


            List<PlantDelayBLL> steelAgencies =
                (repo.GetAllAgency() ?? new List<PlantDelayBLL>())
                    .Where(agency => !string.IsNullOrWhiteSpace(agency.AgencyName) &&
                        string.Equals((agency.Area ?? "").Trim(), "Steel Making Plant",
                            StringComparison.OrdinalIgnoreCase))
                    .GroupBy(agency => agency.AgencyName.Trim(), StringComparer.OrdinalIgnoreCase)
                    .Select(group => group.First())
                    .OrderBy(agency => agency.AgencyName.Trim())
                    .ToList();

            List<PlantDelayBLL> rollingAgencies =
                rollingAgencyRows
                    .Where(x =>
                        x != null &&
                        !string.IsNullOrWhiteSpace(
                            x.AgencyName
                        )
                    )
                    .GroupBy(
                        x => x.AgencyName.Trim(),
                        StringComparer.OrdinalIgnoreCase
                    )
                    .Select(g =>
                        g.First()
                    )
                    .OrderBy(x =>
                        x.AgencyName
                    )
                    .ToList();


            ViewBag.SteelAgencies =
                steelAgencies;

            ViewBag.RollingAgencies =
                rollingAgencies;


            ViewBag.SteelFromDate =
                steelStartDate.ToString(
                    "yyyy-MM-dd"
                );

            ViewBag.SteelToDate =
                steelEndDate.ToString(
                    "yyyy-MM-dd"
                );

            ViewBag.SteelPlant =
                steelPlantCsv;

            ViewBag.SteelAgency =
                steelAgencyCsv;

            ViewBag.SteelDelayType =
                steelDelayTypeCsv;


            ViewBag.RollingFromDate =
                rollingStartDate.ToString(
                    "yyyy-MM-dd"
                );

            ViewBag.RollingToDate =
                rollingEndDate.ToString(
                    "yyyy-MM-dd"
                );

            ViewBag.RollingPlant =
                rollingPlantCsv;

            ViewBag.RollingAgency =
                rollingAgencyCsv;

            ViewBag.RollingDelayType =
                rollingDelayTypeCsv;


            ViewBag.ActiveTab =
                activeTab;


            /*
             * Apply Steel filters ONLY to SteelMaking source.
             */
            List<PlantDelayBLL> steelMakingRecords =
                repo.GetMaintenanceRecordsBySource(
                    steelStartDate.Date,
                    steelEndDate.Date,
                    "SteelMaking",
                    steelPlantCsv,
                    steelDelayTypeCsv,
                    steelAgencyCsv,
                    false
                )
                ?? new List<PlantDelayBLL>();


            /*
             * Apply Rolling filters ONLY to RollingMill source.
             */
            List<PlantDelayBLL> rollingMillRecords =
                repo.GetMaintenanceRecordsBySource(
                    rollingStartDate.Date,
                    rollingEndDate.Date,
                    "RollingMill",
                    rollingPlantCsv,
                    rollingDelayTypeCsv,
                    rollingAgencyCsv,
                    false
                )
                ?? new List<PlantDelayBLL>();


            /*
             * The current view reads the two source lists from ViewBag.
             */
            ViewBag.SteelMakingRecords =
                steelMakingRecords;

            ViewBag.SteelUpdatedEquipment = repo.GetUpdatedSmpDelayEquipmentByDate(steelStartDate, steelEndDate);

            ViewBag.RollingMillRecords =
                rollingMillRecords;

            var submittedCountermeasures = new DelayCounterMeasureRepository().GetSubmittedDelayClosure();
            ViewBag.SteelCountermeasureIds = submittedCountermeasures["SteelMaking"].ToDictionary(status => status.Key, status => status.Value);
            ViewBag.RollingCountermeasureIds = submittedCountermeasures["RollingMill"].ToDictionary(status => status.Key, status => status.Value);


            List<PlantDelayBLL> records =
                steelMakingRecords
                    .Concat(
                        rollingMillRecords
                    )
                    .OrderByDescending(
                        x => x.Date
                    )
                    .ThenByDescending(
                        x => x.ID
                    )
                    .ToList();


            ViewBag.FailureAnalysisStatus = repo.GetRollingFailureAnalysisStatus(rollingMillRecords.Select(record => record.ID));
            ViewBag.FilledSmpAnalysisIds = repo.GetFilledSmpAnalysisIds(steelStartDate, steelEndDate);

            return View(
                records
            );
        }


        // =========================================================
        // DETAIL
        // =========================================================

        public ActionResult detail(
            int id,
            string source = "RollingMill")
        {
            try
            {
                if (id <= 0)
                {
                    TempData["ErrorMessage"] =
                        "Invalid record ID.";

                    return RedirectToAction(
                        "list"
                    );
                }


                string normalizedSource =
                    string.Equals(
                        source,
                        "SteelMaking",
                        StringComparison.OrdinalIgnoreCase
                    )
                        ? "SteelMaking"
                        : "RollingMill";


                PlantDelayBLL model =
                    repo.GetMaintenanceRecordBySourceID(
                        id,
                        normalizedSource
                    );


                if (model == null)
                {
                    TempData["ErrorMessage"] =
                        "Record not found for source " +
                        normalizedSource +
                        ".";

                    return RedirectToAction(
                        "list",
                        new
                        {
                            tab =
                                normalizedSource == "SteelMaking"
                                    ? "steel"
                                    : "rolling"
                        }
                    );
                }


                ViewBag.RecordSource =
                    normalizedSource;
                ViewBag.CanEditEquipment = CanManageEquipment("Edit");
                ViewBag.CanAddSmpEquipment = normalizedSource == "SteelMaking" && CanManageEquipment("Add");


                if (
                    normalizedSource == "SteelMaking"
                )
                {
                    if ((bool)ViewBag.CanAddSmpEquipment)
                        ViewBag.SmpEquipmentAreas = repo.GetActiveSmpEquipmentAreas();

                    var updatedEquipment = repo.GetUpdatedSmpDelayEquipment(id);
                    ViewBag.UpdatedEquipment = updatedEquipment;

                    ViewBag.EquipmentItems = repo.GetMaintenanceSteelMakingEquipmentList(
                        model.Area,
                        updatedEquipment ?? model.Equipments
                    );

                    /*
                     * Steel Making failure-analysis fields live directly
                     * on SMPDelayDaywise.
                     */
                    ViewBag.Analysis =
                        new FailureAnalysisBLL
                        {
                            ID =
                                model.ID,

                            DelayID =
                                model.ID,

                            AnalysisCode = repo.GetSmpMaintenanceAnalysisCode(model.ID),

                            LastPMDate =
                                model.LastPMDate,

                            FailureReportStatus =
                                model.FailureReportStatus,

                            IncreaseMTBF =
                                model.IncreaseMTBF,

                            IncreaseMTBF1 =
                                model.IncreaseMTBF1,

                            DecreaseMTTR =
                                model.DecreaseMTTR,

                            DecreaseMTTR1 =
                                model.DecreaseMTTR1,

                            SAPBreakdownOrder =
                                model.SAPBreakdownOrder,

                            FailureCategory1Component =
                                model.FailureCategory1Component,

                            FailureCategory2RootCause =
                                model.FailureCategory2RootCause
                        };


                    ViewBag.Actions = System.Xml.Linq.XElement.Parse(string.IsNullOrWhiteSpace(model.MaintenanceActions) ? "<actions/>" : model.MaintenanceActions)
                        .Elements("action").Select(x => new FailureAnalysisActionBLL {
                            ActionType = (string)x.Attribute("type"), ActionRemarks = x.Value
                        }).ToList();
                }
                else
                {
                    ViewBag.Analysis =
                        repo.GetMaintenanceAnalysisByDelayID(
                            id
                        );

                    ViewBag.Actions =
                        repo.GetFailureAnalysisActionsByDelayID(
                            id
                        );
                }


                ViewBag.AnalysisFile = repo.GetFailureAnalysisFileByDelayID(id, normalizedSource);
                return View(
                    model
                );
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] =
                    "Unable to load maintenance detail. Error: " +
                    ex.Message;

                return RedirectToAction(
                    "list",
                    new
                    {
                        tab =
                            string.Equals(
                                source,
                                "SteelMaking",
                                StringComparison.OrdinalIgnoreCase
                            )
                                ? "steel"
                                : "rolling"
                    }
                );
            }
        }


        // =========================================================
        // DELAY CORRECTION
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult UpdateDelayCorrection(
            int DelayID,
            string DelayDescription1,
            string ReasonforOccurence1,
            string ActionTaken1,
            string source = "RollingMill")
        {
            bool isSteelMaking = string.Equals(
                source, "SteelMaking", StringComparison.OrdinalIgnoreCase);
            string recordSource = isSteelMaking ? "SteelMaking" : "RollingMill";

            try
            {
                if (DelayID <= 0)
                {
                    TempData["ErrorMessage"] =
                        "Invalid delay record.";

                    return RedirectToAction(
                        "list"
                    );
                }

                var model =
                    new PlantDelayBLL
                    {
                        ID =
                            DelayID,

                        DelayDescription1 =
                            string.IsNullOrWhiteSpace(
                                DelayDescription1
                            )
                                ? null
                                : DelayDescription1.Trim(),

                        ReasonForOccurence1 =
                            string.IsNullOrWhiteSpace(
                                ReasonforOccurence1
                            )
                                ? null
                                : ReasonforOccurence1.Trim(),

                        ActionTaken1 =
                            string.IsNullOrWhiteSpace(
                                ActionTaken1
                            )
                                ? null
                                : ActionTaken1.Trim(),

                        UpdatedBy =
                            GetCurrentUser(),

                        UpdatedDate =
                            DateTime.Now
                    };

                int result = isSteelMaking
                    ? repo.UpdateSmpDelayCorrection(model)
                    : repo.UpdateDelayCorrection(model);

                bool updated = isSteelMaking ? result > 0 : result < 0;
                if (updated)
                {
                    TempData["SuccessMessage"] =
                        "Delay remarks updated successfully.";
                }
                else
                {
                    TempData["ErrorMessage"] =
                        "Delay remarks were not updated.";
                }

                return RedirectToAction(
                    "detail",
                    new
                    {
                        id = DelayID,
                        source = recordSource
                    }
                );
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] =
                    "Unable to update delay remarks. Error: " +
                    ex.Message;

                return RedirectToAction(
                    "detail",
                    new
                    {
                        id = DelayID,
                        source = recordSource
                    }
                );
            }
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public JsonResult AddSmpEquipment(int delayId, int plantArea, string description)
        {
            if (!CanManageEquipment("Add"))
            {
                Response.StatusCode = 403;
                return Json(new { success = false, message = "Equipment add access is required." });
            }

            description = (description ?? "").Trim();
            if (description.Length == 0 || description.Length > 250)
                return Json(new { success = false, message = "Enter an equipment description of up to 250 characters." });

            var delay = repo.GetMaintenanceRecordBySourceID(delayId, "SteelMaking");
            if (delay == null)
                return Json(new { success = false, message = "Steel Making delay was not found." });

            try
            {
                int id = repo.AddSmpEquipment(plantArea, description, GetCurrentUser());
                if (id < 0)
                    return Json(new { success = false, message = "Select an active plant area." });
                if (id == 0)
                    return Json(new { success = false, message = "This equipment already exists for the selected plant area." });

                return Json(new
                {
                    success = true,
                    equipment = description,
                    availableForDelay = repo.GetMaintenanceSteelMakingEquipmentList(delay.Area, null)
                        .Contains(description, StringComparer.OrdinalIgnoreCase)
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Add SMP equipment failed: {0}", ex);
                return Json(new { success = false, message = "Equipment could not be saved." });
            }
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public ActionResult UpdateSmpDelayEquipment(int delayId, string equipments)
        {
            if (!CanManageEquipment("Edit"))
                return new HttpStatusCodeResult(403);

            var delay = repo.GetMaintenanceRecordBySourceID(delayId, "SteelMaking");
            var selected = (equipments ?? "").Trim();
            if (delay != null && selected.Length > 0 && selected.Length <= 250 &&
                repo.GetMaintenanceSteelMakingEquipmentList(delay.Area, delay.Equipments)
                    .Contains(selected, StringComparer.OrdinalIgnoreCase) &&
                repo.UpdateSmpDelayEquipment(delayId, selected, GetCurrentUser()))
                TempData["EquipmentSuccess"] = "Equipment saved against this delay.";
            else
                TempData["EquipmentError"] = "Select equipment from the delay's plant area.";

            return RedirectToAction("detail", new { id = delayId, source = "SteelMaking" });
        }

        // =========================================================
        // MAINTENANCE ANALYSIS
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult InsertMaintenanceAnalysis(
            FailureAnalysisBLL model,
            HttpPostedFileBase FailureAnalysisFile,
            string FailureAnalysisFileRemarks,
            string[] increaseMTBFActions,
            string[] decreaseMTTRActions, string source)
        {
            int delayID =
                model != null
                    ? model.DelayID ?? 0
                    : 0;

            try
            {
                if (
                    model == null ||
                    delayID <= 0
                )
                {
                    TempData["Error"] =
                        "Invalid maintenance analysis request.";

                    return RedirectToAction(
                        "list"
                    );
                }

                string currentUser =
                    GetCurrentUser();

                model.StatusID =
                    1;

                if (FailureAnalysisFile != null && FailureAnalysisFile.ContentLength > 0)
                {
                    if (FailureAnalysisFile.ContentLength > FailureAnalysisMaximumFileSizeMb * 1024 * 1024)
                        throw new InvalidOperationException($"Attachment size cannot exceed {FailureAnalysisMaximumFileSizeMb} MB.");

                    var delay = repo.GetMaintenanceRecordBySourceID(delayID, source);
                    if (delay == null || !(delay.TotalDuration > 60))
                        throw new InvalidOperationException("Attachments are allowed only for delays over 60 minutes.");
                }

                if (string.Equals(source, "SteelMaking", StringComparison.OrdinalIgnoreCase))
                {
                    var delay = repo.GetMaintenanceRecordBySourceID(delayID, "SteelMaking");
                    if (delay == null)
                        throw new InvalidOperationException("Steel Making delay was not found.");
                    if (!(delay.TotalDuration >= 60))
                        model.FailureReportStatus = null;

                    // A Failure Report can be Closed / Completed only when every countermeasure of this delay is Closed.
                    string reportStatus = (model.FailureReportStatus ?? "").Trim();
                    if (reportStatus.Equals("Closed", StringComparison.OrdinalIgnoreCase) ||
                        reportStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase))
                    {
                        var counterMeasures = new DelayCounterMeasureRepository().GetByPlantDelayID(delayID, "SteelMaking");
                        int notClosed = counterMeasures.Count(x => !string.Equals(
                            (x.CounterMeasureStatus ?? "").Trim(), "Closed", StringComparison.OrdinalIgnoreCase));
                        if (counterMeasures.Count == 0)
                            throw new InvalidOperationException("Failure Report Status cannot be " + reportStatus +
                                " because no countermeasure has been saved for this delay yet. Save the countermeasures and close them first.");
                        if (notClosed > 0)
                            throw new InvalidOperationException("Failure Report Status cannot be " + reportStatus + " because " +
                                notClosed + " of " + counterMeasures.Count + " countermeasure(s) of this delay are not Closed yet.");
                    }

                    string path = SaveFailureAnalysisFile(FailureAnalysisFile, delayID);
                    try
                    {
                        repo.SaveSmpMaintenanceAnalysis(model, currentUser, path,
                            path == null ? null : Path.GetFileName(FailureAnalysisFile.FileName),
                            FailureAnalysisFileRemarks, increaseMTBFActions, decreaseMTTRActions,
                            clearMtbf: Request.Form.GetValues("IncreaseMTBF") != null && string.IsNullOrWhiteSpace(model.IncreaseMTBF),
                            clearMttr: Request.Form.GetValues("DecreaseMTTR") != null && string.IsNullOrWhiteSpace(model.DecreaseMTTR),
                            clearAdditionalMtbf: Request.Form.GetValues("IncreaseMTBF1") != null && string.IsNullOrWhiteSpace(model.IncreaseMTBF1),
                            clearAdditionalMttr: Request.Form.GetValues("DecreaseMTTR1") != null && string.IsNullOrWhiteSpace(model.DecreaseMTTR1));
                    }
                    catch
                    {
                        if (path != null) DeleteUploadedFile(path);
                        throw;
                    }
                    TempData["Success"] = "Steel Making maintenance analysis saved.";
                    return RedirectToAction("detail", new { id = delayID, source = "SteelMaking" });
                }
                if (!string.Equals(source, "RollingMill", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Select a valid maintenance record source.");

                var current = repo.GetMaintenanceAnalysisByDelayID(delayID);
                if (model.ID > 0 && (current == null || current.ID != model.ID))
                    throw new InvalidOperationException("This analysis has changed. Reload the delay before saving.");
                model.ID = current == null ? 0 : current.ID;

                /*
                 * Keep the existing FailureAnalysis table and its existing
                 * insert/update procedures unchanged.
                 *
                 * The old controller relied on model.ID immediately after
                 * InsertMaintenanceAnalysis(). For a NEW analysis that ID
                 * may still be 0, so dynamic MTBF/MTTR rows could be saved
                 * without the correct AnalysisID.
                 *
                 * We save/update the main analysis first, then read the
                 * active FailureAnalysis row again by DelayID.
                 */
                if (model.ID > 0)
                {
                    model.UpdatedBy =
                        currentUser;

                    model.UpdatedDate =
                        DateTime.Now;

                    repo.UpdateMissingMaintenanceAnalysis(
                        model
                    );
                }
                else
                {
                    model.CreatedBy =
                        currentUser;

                    model.CreatedDate =
                        DateTime.Now;

                    repo.InsertMaintenanceAnalysis(
                        model
                    );
                }

                FailureAnalysisBLL savedAnalysis =
                    repo.GetMaintenanceAnalysisByDelayID(
                        delayID
                    );

                if (
                    savedAnalysis == null ||
                    savedAnalysis.ID <= 0
                )
                {
                    throw new Exception(
                        "Failure Analysis record was not found after save."
                    );
                }

                /*
                 * All dynamic rows are linked to this exact analysis.
                 * Each row receives its own ActionCode inside
                 * sp_InsertFailureAnalysisAction.
                 */
                int savedDynamicActions =
                    SaveMtbfMttrActions(
                        delayID,
                        savedAnalysis.ID,
                        increaseMTBFActions,
                        decreaseMTTRActions
                    );


                // =====================================================
                // FAILURE ANALYSIS ATTACHMENT
                // =====================================================
                if (
                    FailureAnalysisFile != null &&
                    FailureAnalysisFile.ContentLength > 0
                )
                {
                    string originalFileName =
                        Path.GetFileName(
                            FailureAnalysisFile.FileName
                        );

                    string savedRelativePath =
                        SaveFailureAnalysisFile(
                            FailureAnalysisFile,
                            delayID
                        );

                    int attachmentResult =
                        repo.SaveFailureAnalysisFile(
                            delayID,
                            savedRelativePath,
                            originalFileName,
                            FailureAnalysisFileRemarks,
                            currentUser
                        );

                    if (attachmentResult <= 0)
                    {
                        DeleteUploadedFile(
                            savedRelativePath
                        );

                        throw new Exception(
                            "Failure analysis attachment could not be saved."
                        );
                    }
                }


                TempData["Success"] =
                    savedDynamicActions > 0
                        ? "Maintenance analysis and " +
                          savedDynamicActions +
                          " dynamic MTBF/MTTR action(s) saved successfully."
                        : "Maintenance analysis saved successfully.";


                return RedirectToAction(
                    "detail",
                    new
                    {
                        id = delayID, source
                    }
                );
            }
            catch (Exception ex)
            {
                TempData["Error"] =
                    "Unable to save maintenance analysis. Error: " +
                    ex.Message;

                if (delayID > 0)
                {
                    return RedirectToAction(
                        "detail",
                        new
                        {
                            id = delayID, source
                        }
                    );
                }

                return RedirectToAction(
                    "list"
                );
            }
        }


        // =========================================================
        // MTBF / MTTR ACTIONS
        // =========================================================

        private int SaveMtbfMttrActions(
            int delayID,
            int analysisID,
            string[] increaseMTBFActions,
            string[] decreaseMTTRActions)
        {
            if (
                delayID <= 0 ||
                analysisID <= 0
            )
            {
                return 0;
            }

            int savedCount =
                0;

            string currentUser =
                GetCurrentUser();


            // =====================================================
            // MTBF - every box becomes a separate DB row/code
            // =====================================================
            if (increaseMTBFActions != null)
            {
                foreach (
                    string remarks
                    in increaseMTBFActions
                )
                {
                    if (string.IsNullOrWhiteSpace(
                        remarks
                    ))
                    {
                        continue;
                    }

                    FailureAnalysisActionBLL action =
                        new FailureAnalysisActionBLL
                        {
                            DelayID =
                                delayID,

                            AnalysisID =
                                analysisID,

                            ActionType =
                                "IncreaseMTBF",

                            ActionRemarks =
                                remarks.Trim(),

                            StatusID =
                                1,

                            CreatedBy =
                                currentUser,

                            CreatedDate =
                                DateTime.Now
                        };

                    /*
                     * ActionCode is intentionally NOT generated here.
                     * SQL generates it after the identity ActionID exists,
                     * which makes every MTBF/MTTR code concurrency-safe
                     * and unique.
                     */
                    int actionID =
                        repo.InsertFailureAnalysisAction(
                            action
                        );

                    if (actionID <= 0)
                    {
                        throw new Exception(
                            "Dynamic MTBF action could not be saved."
                        );
                    }

                    savedCount++;
                }
            }


            // =====================================================
            // MTTR - every box becomes a separate DB row/code
            // =====================================================
            if (decreaseMTTRActions != null)
            {
                foreach (
                    string remarks
                    in decreaseMTTRActions
                )
                {
                    if (string.IsNullOrWhiteSpace(
                        remarks
                    ))
                    {
                        continue;
                    }

                    FailureAnalysisActionBLL action =
                        new FailureAnalysisActionBLL
                        {
                            DelayID =
                                delayID,

                            AnalysisID =
                                analysisID,

                            ActionType =
                                "DecreaseMTTR",

                            ActionRemarks =
                                remarks.Trim(),

                            StatusID =
                                1,

                            CreatedBy =
                                currentUser,

                            CreatedDate =
                                DateTime.Now
                        };

                    int actionID =
                        repo.InsertFailureAnalysisAction(
                            action
                        );

                    if (actionID <= 0)
                    {
                        throw new Exception(
                            "Dynamic MTTR action could not be saved."
                        );
                    }

                    savedCount++;
                }
            }


            return savedCount;
        }


        // =========================================================
        // EXCEL EXPORT
        // =========================================================

        public ActionResult ExportFailureAnalysisExcel(
            DateTime? fromDate,
            DateTime? toDate,
            string[] plant,
            string[] agency,
            string[] delayType,
            string tab = null,
            // The report page form posts tab-prefixed field names.
            DateTime? steelFromDate = null,
            DateTime? steelToDate = null,
            string[] steelPlant = null,
            string[] steelAgency = null,
            string[] steelDelayType = null,
            DateTime? rollingFromDate = null,
            DateTime? rollingToDate = null,
            string[] rollingPlant = null,
            string[] rollingAgency = null,
            string[] rollingDelayType = null)
        {
            // Use the filters of the tab the user exported from.
            // Previously these were ignored, so the Excel always
            // contained only today's data with no filters.
            bool isRollingTab =
                string.Equals((tab ?? "").Trim(), "rolling", StringComparison.OrdinalIgnoreCase);

            if (isRollingTab)
            {
                fromDate = fromDate ?? rollingFromDate;
                toDate = toDate ?? rollingToDate;
                plant = plant ?? rollingPlant;
                agency = agency ?? rollingAgency;
                delayType = delayType ?? rollingDelayType;
            }
            else
            {
                fromDate = fromDate ?? steelFromDate;
                toDate = toDate ?? steelToDate;
                plant = plant ?? steelPlant;
                agency = agency ?? steelAgency;
                delayType = delayType ?? steelDelayType;
            }

            DateTime startDate =
                fromDate ?? DateTime.Today;

            DateTime endDate =
                toDate ?? DateTime.Today;

            if (startDate.Date > endDate.Date)
            {
                DateTime temp =
                    startDate;

                startDate =
                    endDate;

                endDate =
                    temp;
            }

            string plantCsv =
                plant != null &&
                plant.Length > 0
                    ? string.Join(
                        ",",
                        plant
                            .Where(x =>
                                !string.IsNullOrWhiteSpace(x)
                            )
                            .Select(x => x.Trim())
                            .Distinct(
                                StringComparer.OrdinalIgnoreCase
                            )
                    )
                    : null;

            string agencyCsv =
                agency != null &&
                agency.Length > 0
                    ? string.Join(
                        ",",
                        agency
                            .Where(x =>
                                !string.IsNullOrWhiteSpace(x)
                            )
                            .Select(x => x.Trim())
                            .Distinct(
                                StringComparer.OrdinalIgnoreCase
                            )
                    )
                    : null;

            string delayTypeCsv =
                delayType != null &&
                delayType.Length > 0
                    ? string.Join(
                        ",",
                        delayType
                            .Where(x =>
                                !string.IsNullOrWhiteSpace(x)
                            )
                            .Select(x => x.Trim())
                            .Distinct(
                                StringComparer.OrdinalIgnoreCase
                            )
                    )
                    : null;

            string activeTab =
                string.Equals(
                    tab,
                    "rolling",
                    StringComparison.OrdinalIgnoreCase
                )
                    ? "rolling"
                    : "steel";


            string source =
                activeTab == "rolling"
                    ? "RollingMill"
                    : "SteelMaking";


            var records =
                repo.GetMaintenanceRecordsBySource(
                    startDate.Date,
                    endDate.Date,
                    source,
                    plantCsv,
                    delayTypeCsv,
                    agencyCsv,
                    true
                );

            using (
                var workbook =
                    new XLWorkbook()
            )
            {
                var sheet =
                    workbook.Worksheets.Add(
                        "Failure Analysis"
                    );

                string[] headers =
                {
                    "Delay ID",
                    "Delay Code",
                    "Plant",
                    "Product Size",
                    "Production Date",
                    "Delay Start",
                    "Delay End",
                    "Total Minutes",
                    "Agency",
                    "Area",
                    "Equipment",
                    "Delay Description",
                    "Reason for Occurrence",
                    "Action Taken",
                    "Last PM Date",
                    "Failure Report Status",
                    "Long Term Action to Increase MTBF",
                    "Additional Action to Increase MTBF",
                    "Long Term Action to Decrease MTTR",
                    "Additional Action to Decrease MTTR",
                    "SAP Breakdown No.",
                    "Failure Category 1 (Component)",
                    "Failure Category 2 (Root Cause)"
                };

                for (
                    int column = 0;
                    column < headers.Length;
                    column++
                )
                {
                    sheet.Cell(
                        1,
                        column + 1
                    ).Value =
                        headers[column];
                }

                int rowNumber =
                    2;

                if (records != null)
                {
                    foreach (
                        var item
                        in records
                    )
                    {
                        sheet.Cell(
                            rowNumber,
                            1
                        ).Value =
                            item.ID;

                        sheet.Cell(
                            rowNumber,
                            2
                        ).Value =
                            item.Delaycode;

                        sheet.Cell(
                            rowNumber,
                            3
                        ).Value =
                            item.Plant;

                        sheet.Cell(
                            rowNumber,
                            4
                        ).Value =
                            item.ProductSize;

                        sheet.Cell(
                            rowNumber,
                            5
                        ).Value =
                            item.Date;

                        sheet.Cell(
                            rowNumber,
                            6
                        ).Value =
                            item.StartTime.HasValue
                                ? item.StartTime.Value
                                    .ToString(@"hh\:mm")
                                : "";

                        sheet.Cell(
                            rowNumber,
                            7
                        ).Value =
                            item.EndTime.HasValue
                                ? item.EndTime.Value
                                    .ToString(@"hh\:mm")
                                : "";

                        sheet.Cell(
                            rowNumber,
                            8
                        ).Value =
                            item.TotalDuration;

                        sheet.Cell(
                            rowNumber,
                            9
                        ).Value =
                            item.AgencyName;

                        sheet.Cell(
                            rowNumber,
                            10
                        ).Value =
                            item.Area;

                        sheet.Cell(
                            rowNumber,
                            11
                        ).Value =
                            item.Equipments;

                        sheet.Cell(
                            rowNumber,
                            12
                        ).Value =
                            item.DelayDescription;

                        sheet.Cell(
                            rowNumber,
                            13
                        ).Value =
                            item.ReasonForOccurence;

                        sheet.Cell(
                            rowNumber,
                            14
                        ).Value =
                            item.ActionTaken;

                        sheet.Cell(
                            rowNumber,
                            15
                        ).Value =
                            item.LastPMDate;

                        sheet.Cell(
                            rowNumber,
                            16
                        ).Value =
                            item.FailureReportStatus;

                        sheet.Cell(
                            rowNumber,
                            17
                        ).Value =
                            item.IncreaseMTBF;

                        sheet.Cell(
                            rowNumber,
                            18
                        ).Value =
                            item.IncreaseMTBF1;

                        sheet.Cell(
                            rowNumber,
                            19
                        ).Value =
                            item.DecreaseMTTR;

                        sheet.Cell(
                            rowNumber,
                            20
                        ).Value =
                            item.DecreaseMTTR1;

                        sheet.Cell(
                            rowNumber,
                            21
                        ).Value =
                            item.SAPBreakdownOrder;

                        sheet.Cell(
                            rowNumber,
                            22
                        ).Value =
                            item.FailureCategory1Component;

                        sheet.Cell(
                            rowNumber,
                            23
                        ).Value =
                            item.FailureCategory2RootCause;

                        rowNumber++;
                    }
                }

                var headerRange =
                    sheet.Range(
                        1,
                        1,
                        1,
                        headers.Length
                    );

                headerRange.Style.Fill.BackgroundColor =
                    XLColor.FromHtml(
                        "#0B7285"
                    );

                headerRange.Style.Font.FontColor =
                    XLColor.White;

                headerRange.Style.Font.Bold =
                    true;

                headerRange.Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;

                headerRange.Style.Alignment.Vertical =
                    XLAlignmentVerticalValues.Center;

                headerRange.Style.Alignment.WrapText =
                    true;

                headerRange.Style.Border.OutsideBorder =
                    XLBorderStyleValues.Thin;

                headerRange.Style.Border.InsideBorder =
                    XLBorderStyleValues.Thin;

                if (rowNumber > 2)
                {
                    var dataRange =
                        sheet.Range(
                            2,
                            1,
                            rowNumber - 1,
                            headers.Length
                        );

                    dataRange.Style.Alignment.Vertical =
                        XLAlignmentVerticalValues.Center;

                    dataRange.Style.Alignment.WrapText =
                        true;

                    dataRange.Style.Border.OutsideBorder =
                        XLBorderStyleValues.Thin;

                    dataRange.Style.Border.InsideBorder =
                        XLBorderStyleValues.Thin;

                    for (
                        int row = 2;
                        row < rowNumber;
                        row++
                    )
                    {
                        if (row % 2 == 0)
                        {
                            sheet.Range(
                                row,
                                1,
                                row,
                                headers.Length
                            )
                            .Style.Fill.BackgroundColor =
                                XLColor.FromHtml(
                                    "#CDEBF3"
                                );
                        }
                    }
                }

                sheet.Column(
                    5
                ).Style.DateFormat.Format =
                    "dd-MMM-yyyy";

                sheet.Column(
                    15
                ).Style.DateFormat.Format =
                    "dd-MMM-yyyy";

                sheet.SheetView.FreezeRows(
                    1
                );

                if (sheet.RangeUsed() != null)
                {
                    sheet.RangeUsed()
                        .SetAutoFilter();
                }

                sheet.Columns(
                    1,
                    11
                ).AdjustToContents();

                sheet.Columns(
                    12,
                    headers.Length
                ).Width =
                    30;

                sheet.Row(
                    1
                ).Height =
                    42;

                using (
                    var stream =
                        new MemoryStream()
                )
                {
                    workbook.SaveAs(
                        stream
                    );

                    string fileName =
                        "Failure_Analysis_" +
                        startDate.ToString(
                            "yyyyMMdd"
                        ) +
                        "_to_" +
                        endDate.ToString(
                            "yyyyMMdd"
                        ) +
                        ".xlsx";

                    return File(
                        stream.ToArray(),
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        fileName
                    );
                }
            }
        }

        // =========================================================
        // HELPERS
        // =========================================================

        private string SaveFailureAnalysisFile(
            HttpPostedFileBase uploadedFile,
            int delayID)
        {
            if (
                uploadedFile == null ||
                uploadedFile.ContentLength <= 0
            )
            {
                return null;
            }

            string extension =
                Path.GetExtension(
                    uploadedFile.FileName
                );

            extension =
                string.IsNullOrWhiteSpace(extension)
                    ? ""
                    : extension.ToLowerInvariant();

            HashSet<string> allowedExtensions =
                new HashSet<string>(
                    StringComparer.OrdinalIgnoreCase
                )
                {
                    ".pdf",
                    ".doc",
                    ".docx",
                    ".xls",
                    ".xlsx",
                    ".jpg",
                    ".jpeg",
                    ".png"
                };

            if (!allowedExtensions.Contains(extension))
            {
                throw new Exception(
                    "Only PDF, Word, Excel, JPG, JPEG and PNG files are allowed."
                );
            }

            string uploadDirectory =
                Server.MapPath(
                    "~/Uploads/FailureAnalysis"
                );

            if (!Directory.Exists(uploadDirectory))
            {
                Directory.CreateDirectory(
                    uploadDirectory
                );
            }

            string storedFileName =
                "FA-" +
                delayID +
                "-" +
                DateTime.Now.ToString(
                    "yyyyMMddHHmmssfff"
                ) +
                "-" +
                Guid.NewGuid()
                    .ToString("N")
                    .Substring(0, 8) +
                extension;

            string physicalPath =
                Path.Combine(
                    uploadDirectory,
                    storedFileName
                );

            uploadedFile.SaveAs(
                physicalPath
            );

            return
                "~/Uploads/FailureAnalysis/" +
                storedFileName;
        }


        private void DeleteUploadedFile(
            string relativePath)
        {
            if (string.IsNullOrWhiteSpace(
                relativePath
            ))
            {
                return;
            }

            string physicalPath =
                Server.MapPath(
                    relativePath
                );

            if (System.IO.File.Exists(
                physicalPath
            ))
            {
                System.IO.File.Delete(
                    physicalPath
                );
            }
        }

        private static string ToCsv(
            IEnumerable<string> values)
        {
            if (values == null)
            {
                return null;
            }

            string[] cleanValues =
                values
                    .Where(x =>
                        !string.IsNullOrWhiteSpace(x)
                    )
                    .Select(x =>
                        x.Trim()
                    )
                    .Distinct(
                        StringComparer.OrdinalIgnoreCase
                    )
                    .ToArray();


            return
                cleanValues.Length > 0
                    ? string.Join(
                        ",",
                        cleanValues
                      )
                    : null;
        }


        private bool CanManageEquipment(string operation)
        {
            var grants = HttpContext.Items["PortalFormControllers"] as string[];
            return grants != null
                ? PortalFormAccess.HasPermission(grants, "Maintenance", operation)
                : User.IsInRole("User") || User.IsInRole("Administrator");
        }


        private string GetCurrentUser()
        {
            string currentUser =
                Convert.ToString(
                    Session["UserName"]
                );

            if (
                string.IsNullOrWhiteSpace(
                    currentUser
                ) &&
                User != null &&
                User.Identity != null
            )
            {
                currentUser =
                    User.Identity.Name;
            }

            return
                string.IsNullOrWhiteSpace(
                    currentUser
                )
                    ? "System"
                    : currentUser.Trim();
        }


        // Maps tracker Plant / SourceType values to SMP, RM1 or RM2.
        // Countermeasure status in three groups: Closed, In Progress, everything else (Open, Overdue, blank) = Open.
        private static string CounterMeasureStatusGroup(string status)
        {
            string value = (status ?? "").Trim();
            if (value.Equals("Closed", StringComparison.OrdinalIgnoreCase))
                return "Closed";
            if (value.Equals("In Progress", StringComparison.OrdinalIgnoreCase))
                return "In Progress";
            return "Open";
        }

        // Open = no countermeasure yet, or none started; In Progress = some started or partly closed;
        // Closed = every countermeasure of the delay is Closed.
        private static string DeriveSmpReportStatus(IEnumerable<CounterMeasureFollowupVM> delayRows)
        {
            var statuses = delayRows
                .Where(x => x.CounterMeasureID > 0)
                .Select(x => (x.Status ?? "").Trim())
                .ToList();

            if (statuses.Count == 0)
                return "Open";
            if (statuses.All(s => s.Equals("Closed", StringComparison.OrdinalIgnoreCase)))
                return "Closed";
            if (statuses.Any(s => s.Equals("In Progress", StringComparison.OrdinalIgnoreCase) ||
                                  s.Equals("Closed", StringComparison.OrdinalIgnoreCase)))
                return "In Progress";
            return "Open";
        }

        private static string NormalizeTrackerPlant(string plant, string sourceType = null)
        {
            string value = (plant ?? "").Trim().ToUpperInvariant().Replace(" ", "");

            if (value == "RM1" || value == "ROLLINGMILL1")
                return "RM1";

            if (value == "RM2" || value == "ROLLINGMILL2")
                return "RM2";

            if (value == "SMP" || value == "STEELMAKING" || value == "STEELMAKINGPLANT" ||
                value == "MELTSHOP" || value == "EAF" || value == "LF" || value == "CCM")
                return "SMP";

            if (string.Equals((sourceType ?? "").Trim(), "SteelMaking", StringComparison.OrdinalIgnoreCase))
                return "SMP";

            return value;
        }


        [HttpGet]
        public ActionResult countermeasurelist(
        DateTime? fromDate,
        DateTime? toDate,
        string plant,
        string status)
        {
            try
            {
                if (fromDate > toDate)
                {
                    DateTime? originalFrom = fromDate;
                    fromDate = toDate;
                    toDate = originalFrom;
                }

                /*
                 * No date supplied = show all countermeasures.
                 * If user supplies only one side of the range,
                 * the SP handles the open-ended filter.
                 */
                /*
                 * Load the full tracker once and apply every filter here on
                 * the Delay Date (SMPDelayDaywise.ProductionDate for SMP,
                 * PlantDelay.Date for Rolling Mill). The summary cards and
                 * the table are built from the SAME filtered rows, so the
                 * counts can no longer disagree with the grid.
                 */
                List<CounterMeasureFollowupVM> allRows =
                    repo.GetFollowupTracker(
                        null,
                        null,
                        null,
                        null
                    ) ?? new List<CounterMeasureFollowupVM>();

                string plantFilter = NormalizeTrackerPlant(plant);
                string statusFilter = (status ?? "").Trim();

                // SMP: the report status of a delay comes only from its countermeasures
                // (Closed = every countermeasure Closed). The stored Failure Report Status is not used here.
                foreach (var delayRows in allRows
                    .Where(x => NormalizeTrackerPlant(x.Plant, x.SourceType) == "SMP")
                    .GroupBy(x => x.DelayID))
                {
                    string derived = DeriveSmpReportStatus(delayRows);
                    foreach (var row in delayRows)
                        row.FailureReportStatus = derived;
                }

                List<CounterMeasureFollowupVM> model =
                    allRows
                        .Where(x =>
                            !fromDate.HasValue ||
                            (x.DelayDate.HasValue && x.DelayDate.Value.Date >= fromDate.Value.Date))
                        .Where(x =>
                            !toDate.HasValue ||
                            (x.DelayDate.HasValue && x.DelayDate.Value.Date <= toDate.Value.Date))
                        .Where(x =>
                            plantFilter.Length == 0 ||
                            NormalizeTrackerPlant(x.Plant, x.SourceType) == plantFilter)
                        .Where(x =>
                            statusFilter.Length == 0 ||
                            (x.CounterMeasureID > 0 && string.Equals(
                                CounterMeasureStatusGroup(x.Status), statusFilter,
                                StringComparison.OrdinalIgnoreCase)))
                        .ToList();

                // SMP summary = Failure Report Status by delay, counted directly
                // from SMPDelayDaywise by sp_GetSMPAgencyReportSummary.

                ViewBag.FromDate =
                    fromDate.HasValue
                        ? fromDate.Value.ToString(
                            "yyyy-MM-dd"
                        )
                        : "";

                ViewBag.ToDate =
                    toDate.HasValue
                        ? toDate.Value.ToString(
                            "yyyy-MM-dd"
                        )
                        : "";

                ViewBag.Plant =
                    plant ?? "";

                ViewBag.Status =
                    status ?? "";

                return View(
                    model
                );
            }
            catch (Exception ex)
            {
                TempData["Error"] =
                    "Unable to load Counter Measure Follow-up Tracker. Error: " +
                    ex.Message;

                return View(
                    new List<CounterMeasureFollowupVM>()
                );
            }
        }

    }
}
