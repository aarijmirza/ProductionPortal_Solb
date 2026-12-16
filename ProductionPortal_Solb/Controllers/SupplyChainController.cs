using BAL.Repositories;
using DAL.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Transactions;

namespace ProductionPortal_Solb.Controllers
{
    public class SupplyChainController : Controller
    {
        SupplyChainRepository repo = new SupplyChainRepository();
        // GET: SupplyChain

        [HttpGet]
        public ActionResult List(DateTime? fromDate, DateTime? toDate)
        {
            DateTime from = fromDate ?? DateTime.Today;
            DateTime to = toDate ?? DateTime.Today;

            var data = repo.GetSupplyChainDailyList(from, to);

            ViewBag.FromDate = from.ToString("yyyy-MM-dd");
            ViewBag.ToDate = to.ToString("yyyy-MM-dd");

            return View(data);
        }

        [HttpGet]
        public ActionResult Add(int? id, DateTime? reportDate)
        {
            DateTime selectedDate = (reportDate ?? DateTime.Today).Date;
            var model = id.GetValueOrDefault() > 0
                ? repo.GetSupplyChainDailyByID(id.Value)
                : repo.GetSupplyChainDailyByDate(selectedDate, includePreviousDay: true);

            if (model != null && model.ID > 0 &&
                (id.GetValueOrDefault() > 0 || model.ReportDate?.Date == selectedDate))
            {
                model.ReceivedMaterials = repo.GetReceivedMaterials(model.ID);
                return View(model);
            }

            if (id.GetValueOrDefault() > 0)
            {
                TempData["ErrorMessage"] = "Record not found.";
                return RedirectToAction("List");
            }

            model = model ?? new SupplyChainDailyBLL();
            if (model.ID > 0)
                ViewBag.PrefillDate = model.ReportDate;

            model.ID = 0;
            model.ReportDate = selectedDate;
            model.ReportTime = DateTime.Now.TimeOfDay;
            return View(model);
        }

        //[HttpPost]
        //[ValidateAntiForgeryToken]
        //public ActionResult add(SupplyChainDailyBLL model)
        //{
        //    try
        //    {
        //        if (model == null)
        //        {
        //            TempData["ErrorMessage"] = "Invalid data submitted.";
        //            return RedirectToAction("Add");
        //        }

        //        if (!model.ReportDate.HasValue)
        //        {
        //            TempData["ErrorMessage"] = "Please select report date.";
        //            return View(model);
        //        }

        //        if (!model.ReportTime.HasValue)
        //        {
        //            model.ReportTime = DateTime.Now.TimeOfDay;
        //        }

        //        if (model.ID > 0)
        //        {
        //            model.UpdatedBy = User.Identity.Name;
        //            model.UpdatedDate = DateTime.Now;
        //        }
        //        else
        //        {
        //            model.StatusID = 1;
        //            model.CreatedBy = User.Identity.Name;
        //            model.CreatedDate = DateTime.Now;
        //        }

        //        int result = repo.SaveSupplyChainDaily(model);

        //        if (result < 0)
        //        {
        //            TempData["SuccessMessage"] = "Supply Chain dashboard data saved successfully.";
        //            return RedirectToAction("Add");
        //        }

        //        TempData["ErrorMessage"] = "Data not saved. Please try again.";
        //        return View(model);
        //    }
        //    catch (Exception ex)
        //    {
        //        TempData["ErrorMessage"] = "Error: " + ex.Message;
        //        return View(model);
        //    }
        //}

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Add(
    SupplyChainDailyBLL data)
        {
            if (data == null)
            {
                TempData["ErrorMessage"] =
                    "Invalid data submitted.";

                return RedirectToAction(
                    "Add"
                );
            }

            if (!data.ReportDate.HasValue)
                ModelState.AddModelError("ReportDate", "Select a report date.");
            if (data.RebarDispatch < 0 || data.WireRodDispatch < 0 || data.BilletDispatch < 0 ||
                data.PlainBarDispatch < 0 || data.RebarInCoilDispatch < 0 || data.PlainBarStock < 0)
                ModelState.AddModelError("", "Product dispatch and stock amounts must be zero or greater.");
            if (!ModelState.IsValid)
                return View(data);

            try
            {
                data.ReceivedMaterials =
                    data.ReceivedMaterials
                    ?? new List<SupplyChainReceivedMaterialBLL>();

                /*
                    Remove empty rows.
                */
                data.ReceivedMaterials =
                    data.ReceivedMaterials
                        .Where(x =>
                            x != null &&
                            !string.IsNullOrWhiteSpace(
                                x.ItemName
                            )
                        )
                        .ToList();

                /*
                    Recalculate parent totals from dynamic rows.
                */
                data.RawMaterialsReceived =
                    data.ReceivedMaterials
                        .Where(x =>
                            x.MaterialType ==
                                "Raw Material"
                        )
                        .Sum(x =>
                            x.Quantity
                        );

                data.SubRawMaterialsReceived =
                    data.ReceivedMaterials
                        .Where(x =>
                            x.MaterialType ==
                                "Sub Raw Material"
                        )
                        .Sum(x =>
                            x.Quantity
                        );

                string userName =
                    User != null &&
                    User.Identity != null
                        ? User.Identity.Name
                        : "";

                int supplyChainDailyID;

                using (var transaction = new TransactionScope())
                {
                    if (data.ID > 0)
                    {
                        var existing = repo.GetSupplyChainDailyByID(data.ID);
                        if (existing == null || existing.ID <= 0 || existing.ReportDate?.Date != data.ReportDate.Value.Date)
                            throw new InvalidOperationException("Reload the saved report before editing it.");

                        data.UpdatedBy = userName;
                        data.UpdatedDate = DateTime.Now;
                    }
                    else
                    {
                        if (repo.GetSupplyChainDailyByDate(data.ReportDate.Value) != null)
                            throw new InvalidOperationException("A report already exists for that date. Open it from the list.");

                        data.CreatedBy = userName;
                        data.CreatedDate = DateTime.Now;
                    }

                    supplyChainDailyID = repo.SaveSupplyChainDaily(data);
                    if (supplyChainDailyID <= 0)
                        throw new InvalidOperationException("Supply Chain report was not saved.");

                    if (data.ID > 0)
                        repo.DeleteReceivedMaterials(supplyChainDailyID);

                    foreach (var item in data.ReceivedMaterials)
                    {
                        item.SupplyChainDailyID = supplyChainDailyID;
                        item.StatusID = 1;
                        item.CreatedBy = userName;
                        item.CreatedDate = DateTime.Now;
                        repo.InsertReceivedMaterial(item);
                    }

                    transaction.Complete();
                }

                TempData["SuccessMessage"] =
                    data.ID > 0
                        ? "Supply Chain report updated successfully."
                        : "Supply Chain report saved successfully.";

                return RedirectToAction(
                    "Add",
                    new
                    {
                        id = supplyChainDailyID
                    }
                );
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] =
                    "Unable to save report. " +
                    ex.Message;

                return RedirectToAction(
                    "Add",
                    new
                    {
                        id =
                            data.ID > 0
                                ? (int?)data.ID
                                : null
                    }
                );
            }
        }


        /*
            In GET Add/Edit action, after loading the main record:
        */
        //public ActionResult Add(
        //    int? id)
        //{
        //    SupplyChainDailyBLL model =
        //        id.HasValue &&
        //        id.Value > 0
        //            ? repo.GetByID(
        //                id.Value
        //            )
        //            : new SupplyChainDailyBLL
        //            {
        //                ReportDate =
        //                    DateTime.Today
        //            };

        //    if (model == null)
        //    {
        //        model =
        //            new SupplyChainDailyBLL
        //            {
        //                ReportDate =
        //                    DateTime.Today
        //            };
        //    }

        //    model.ReceivedMaterials =
        //        model.ID > 0
        //            ? repo.GetReceivedMaterials(
        //                model.ID
        //            )
        //            : new List<SupplyChainReceivedMaterialBLL>();

        //    return View(
        //        model
        //    );
        //}

    }
}