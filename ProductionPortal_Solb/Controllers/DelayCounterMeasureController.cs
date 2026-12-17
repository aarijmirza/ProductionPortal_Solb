using BAL.Repositories;
using DAL.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Transactions;
using System.Web;
using System.Web.Mvc;
using static DAL.Models.ViewModel;

namespace ProductionPortal_Solb.Controllers
{
    [Authorize]
    public class DelayCounterMeasureController : Controller
    {
        public const int EvidenceMaximumSizeMb = 100;
        private readonly DelayCounterMeasureRepository repo;

        public DelayCounterMeasureController()
        {
            repo =
                new DelayCounterMeasureRepository();
        }


        // =========================================================
        // ADD / DETAIL PAGE
        // =========================================================

        [HttpGet]
        public ActionResult add(
            int plantDelayID, string source = "RollingMill", int? editId = null)
        {
            source = NormalizeSource(source);

            try
            {
                if (plantDelayID <= 0)
                {
                    TempData["Error"] =
                        "Invalid Plant Delay ID.";

                    return RedirectToAction(
                        "list",
                        "Maintenance"
                    );
                }

                DelayCounterMeasureVM model =
                    repo.GetPageData(
                        plantDelayID,
                        source
                    );

                if (model == null)
                {
                    TempData["Error"] =
                        "Delay record could not be loaded.";

                    return RedirectToAction(
                        "list",
                        "Maintenance"
                    );
                }

                FailureAnalysisBLL analysis =
                    repo.GetFailureAnalysisByDelayID(
                        plantDelayID,
                        source
                    );

                if (editId.HasValue)
                {
                    var edit = model.ExistingCounterMeasures?.FirstOrDefault(item =>
                        item.ID == editId.Value && analysis != null && item.AnalysisID == analysis.ID);
                    if (edit == null)
                        return HttpNotFound("Countermeasure not found for this delay.");
                    ViewBag.EditCountermeasure = edit;
                }

                ViewBag.Source = source;
                ViewBag.CanChangeStatus = CanChangeStatus();
                ViewBag.FailureReport = new DelayRespository().GetFailureAnalysisFileByDelayID(plantDelayID, source);
                ViewBag.Analysis =
                    analysis;

                if (
                    analysis == null ||
                    analysis.ID <= 0
                )
                {
                    ViewBag.AnalysisMessage =
                        "Failure Analysis must be saved before adding countermeasures.";
                }

                return View(model);
            }
            catch (Exception ex)
            {
                TempData["Error"] =
                    "Unable to load countermeasure page. Error: " +
                    ex.Message;

                return RedirectToAction(
                    "list",
                    "Maintenance"
                );
            }
        }


        // =========================================================
        // SAVE MULTIPLE COUNTERMEASURES
        // Each row is linked to the active FailureAnalysis.ID.
        // Each row may have its own Evidence attachment.
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SaveMultiple(
            DelayCounterMeasureVM model, string source = "RollingMill")
        {
            source = NormalizeSource(source);
            int plantDelayID = model != null ? model.PlantDelayID : 0;
            var uploadedPaths = new List<string>();
            int? editId = model?.CounterMeasures?.Count == 1 && model.CounterMeasures[0]?.ID > 0
                ? (int?)model.CounterMeasures[0].ID : null;

            try
            {
                if (!ModelState.IsValid || model == null || plantDelayID <= 0)
                    throw new ArgumentException("Check the countermeasure fields and enter a valid date.");

                var analysis = repo.GetFailureAnalysisByDelayID(plantDelayID, source);
                if (analysis == null || analysis.ID <= 0)
                    throw new ArgumentException("Failure Analysis is required before saving countermeasures.");

                var rows = model.CounterMeasures;
                if (rows == null || rows.Count == 0)
                    throw new ArgumentException("At least one countermeasure is required.");

                var statuses = new[] { "Open", "In Progress", "Closed", "Overdue" };
                var descriptions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var editedIds = new HashSet<int>();
                var existing = repo.GetByPlantDelayID(plantDelayID, source)
                    .Where(item => item.AnalysisID == analysis.ID).ToList();

                for (int index = 0; index < rows.Count; index++)
                {
                    var item = rows[index];
                    if (item == null || item.ID < 0 || string.IsNullOrWhiteSpace(item.CounterMeasure))
                        throw new ArgumentException("Enter a description for every countermeasure or remove the empty entry.");

                    item.CounterMeasure = item.CounterMeasure.Trim();
                    if (!descriptions.Add(item.CounterMeasure) || (item.ID > 0 && !editedIds.Add(item.ID)))
                        throw new ArgumentException("Remove duplicate countermeasures from the form.");

                    var current = existing.SingleOrDefault(saved => saved.ID == item.ID);
                    var status = string.IsNullOrWhiteSpace(item.CounterMeasureStatus)
                        ? (current?.CounterMeasureStatus ?? "Open") : statuses.FirstOrDefault(value => string.Equals(value,
                            item.CounterMeasureStatus.Trim(), StringComparison.OrdinalIgnoreCase));
                    if (status == null)
                        throw new ArgumentException("Select a valid countermeasure status.");
                    item.CounterMeasureStatus = status;

                    if ((item.SAPOrderNo ?? "").Trim().Length > 100 ||
                        (item.SubOrderNumber ?? "").Trim().Length > 50 ||
                        (item.Responsible ?? "").Trim().Length > 150)
                        throw new ArgumentException("SAP order, suborder or responsible exceeds its maximum length.");

                    if (existing.Any(saved => saved.ID != item.ID && string.Equals(
                        (saved.CounterMeasure ?? "").Trim(), item.CounterMeasure, StringComparison.OrdinalIgnoreCase)))
                        throw new ArgumentException("Countermeasure " + (index + 1) + " already exists for this analysis.");

                    if (item.ID > 0 && current == null)
                        throw new ArgumentException("An edited countermeasure does not belong to the selected analysis.");

                    item.PlantDelayID = plantDelayID;
                    item.AnalysisID = analysis.ID;
                    item.CounterMeasureCode = current == null ? null : current.CounterMeasureCode;
                    item.CounterMeasureA = analysis.FailureCategory1Component;
                    item.IncreaseMTBF = analysis.IncreaseMTBF;
                    item.DecreaseMTTR = analysis.DecreaseMTTR;
                    item.IncreaseMTBF1 = analysis.IncreaseMTBF1;
                    item.DecreaseMTTR1 = analysis.DecreaseMTTR1;
                    item.RootCause = analysis.FailureCategory2RootCause;
                    item.SAPBreakdownOrder = analysis.SAPBreakdownOrder;
                    item.FailureReportStatus = analysis.FailureReportStatus;
                    item.EvidenceFile = null;
                    item.EvidenceFileName = null;

                    var file = Request.Files["EvidenceFiles[" + index + "]"];
                    var previousStatus = current?.CounterMeasureStatus ?? "Open";
                    if (!string.Equals(status, previousStatus, StringComparison.OrdinalIgnoreCase) && !CanChangeStatus())
                        throw new ArgumentException("Only CMD Admin can change the countermeasure status.");
                    if (!string.Equals(status, previousStatus, StringComparison.OrdinalIgnoreCase) &&
                        (string.IsNullOrWhiteSpace(item.SAPOrderNo) ||
                         string.IsNullOrWhiteSpace(item.SubOrderNumber) ||
                         string.IsNullOrWhiteSpace(item.Responsible) ||
                         !item.TargetDate.HasValue ||
                         string.IsNullOrWhiteSpace(item.EvidenceForCompletion) ||
                         ((file == null || file.ContentLength <= 0) && string.IsNullOrWhiteSpace(current?.EvidenceFile)) ||
                         (status != "Closed" && string.IsNullOrWhiteSpace(item.ReasonForNotClosing))))
                    {
                        throw new ArgumentException("Complete all countermeasure fields and attach evidence before changing the status.");
                    }
                    if (status == "Closed")
                        item.ReasonForNotClosing = null;

                    string path = SaveEvidenceFile(file, plantDelayID, analysis.ID, index);
                    if (path != null)
                    {
                        uploadedPaths.Add(path);
                        item.EvidenceFile = path;
                        item.EvidenceFileName = Path.GetFileName(file.FileName);
                        if (item.EvidenceFileName.Length > 255)
                            throw new ArgumentException("The evidence attachment filename cannot exceed 255 characters.");
                    }
                }

                string currentUser = GetCurrentUser();
                using (var transaction = new TransactionScope())
                {
                    for (int index = 0; index < rows.Count; index++)
                    {
                        if (repo.Save(rows[index], currentUser, source) <= 0)
                            throw new InvalidOperationException("Countermeasure " + (index + 1) + " could not be saved.");
                    }
                    transaction.Complete();
                }

                TempData["Success"] = rows.Count +
                    " countermeasure(s) saved/updated successfully against Analysis ID " + analysis.ID + ".";
            }
            catch (Exception ex)
            {
                foreach (string path in uploadedPaths)
                    DeleteUploadedFile(path);

                TempData["Error"] = "Unable to save countermeasures. " + ex.Message;
                return RedirectToAction("add", new { plantDelayID, source, editId });
            }

            return RedirectToAction("add", new { plantDelayID, source });
        }


        // =========================================================
        // DELETE
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult Delete(
            int id)
        {
            try
            {
                if (id <= 0)
                {
                    return Json(
                        new
                        {
                            success = false,
                            message =
                                "Invalid countermeasure ID."
                        }
                    );
                }

                DelayCounterMeasureBLL item =
                    repo.GetByID(id);

                if (item == null)
                {
                    return Json(
                        new
                        {
                            success = false,
                            message =
                                "Countermeasure not found."
                        }
                    );
                }

                bool deleted =
                    repo.Delete(
                        id,
                        GetCurrentUser()
                    );

                return Json(
                    new
                    {
                        success =
                            deleted,

                        message =
                            deleted
                                ? "Countermeasure deleted successfully."
                                : "Countermeasure could not be deleted."
                    }
                );
            }
            catch (Exception ex)
            {
                return Json(
                    new
                    {
                        success = false,
                        message = ex.Message
                    }
                );
            }
        }


        // =========================================================
        // EVIDENCE FILE
        // =========================================================

        private string SaveEvidenceFile(
            HttpPostedFileBase uploadedFile,
            int plantDelayID,
            int analysisID,
            int rowIndex)
        {
            const int maximumFileSize =
                EvidenceMaximumSizeMb * 1024 * 1024;


            if (
                uploadedFile == null ||
                uploadedFile.ContentLength <= 0
            )
            {
                return null;
            }


            if (
                uploadedFile.ContentLength >
                maximumFileSize
            )
            {
                throw new Exception(
                    $"Evidence attachment size cannot exceed {EvidenceMaximumSizeMb} MB."
                );
            }


            string extension =
                Path.GetExtension(
                    uploadedFile.FileName
                );

            extension =
                string.IsNullOrWhiteSpace(
                    extension
                )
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


            if (!allowedExtensions.Contains(
                extension
            ))
            {
                throw new Exception(
                    "Evidence attachment must be PDF, Word, Excel, JPG, JPEG or PNG."
                );
            }


            string uploadDirectory =
                Server.MapPath(
                    "~/Uploads/CounterMeasureEvidence"
                );


            if (!Directory.Exists(
                uploadDirectory
            ))
            {
                Directory.CreateDirectory(
                    uploadDirectory
                );
            }


            string storedFileName =
                "CM-EVID-" +
                plantDelayID +
                "-FA" +
                analysisID +
                "-R" +
                (rowIndex + 1) +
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
                "~/Uploads/CounterMeasureEvidence/" +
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


        // Links send SourceType as "SMP", "Steel Making" or "SteelMaking".
        // The stored procedures expect exactly "SteelMaking" or "RollingMill".
        private static string NormalizeSource(string source)
        {
            string value = (source ?? "").Trim().Replace(" ", "");

            if (value.Equals("SMP", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("SteelMaking", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("SteelMakingPlant", StringComparison.OrdinalIgnoreCase))
            {
                return "SteelMaking";
            }

            return "RollingMill";
        }


        // Only CMD Admin (and Administrator) may change a countermeasure status.
        private bool CanChangeStatus()
        {
            return User != null && (User.IsInRole("CMD Admin") || User.IsInRole("Administrator"));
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
                    : currentUser;
        }
    }
}
