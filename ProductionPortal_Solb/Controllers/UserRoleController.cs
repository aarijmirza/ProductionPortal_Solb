using BAL.Repositories;
using DAL.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Principal;
using System.Threading;
using System.Web;
using System.Web.Mvc;

namespace ProductionPortal_Solb.Controllers
{
    [Authorize(Roles = "Administrator")]
    public class UserRoleController : Controller
    {
        private readonly UserRoleRepository roles = new UserRoleRepository();
        private static readonly HashSet<string> ReservedRoleNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Administrator", "User", "Rolling Mill User", "Rolling Mill", "Rolling Mill 1", "Rolling Mill 2", "QC User", "Sher",
            "Supply Chain", "Utility", "Steel Making", "Steel Making User", "WBOperator"
        };

        public ActionResult list()
        {
            return View(roles.GetAll());
        }

        [HttpGet]
        public ActionResult add(int? id)
        {
            var role = id.HasValue ? roles.GetAll().FirstOrDefault(r => r.ID == id && r.StatusID == 1) : new UserRoleBLL { FormControllers = "" };
            if (role == null || string.Equals(role.RoleName, "Administrator", StringComparison.OrdinalIgnoreCase))
                return HttpNotFound();

            return View(role);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Save(int id, string roleName, bool? useFormPermissions, string[] forms)
        {
            var existing = id == 0 ? null : roles.GetAll().FirstOrDefault(r => r.ID == id && r.StatusID == 1);
            if (id != 0 && (existing == null || string.Equals(existing.RoleName, "Administrator", StringComparison.OrdinalIgnoreCase)))
                return HttpNotFound();

            var selectedPermissions = PortalFormAccess.PermissionKeys
                .Intersect(forms ?? new string[0], StringComparer.OrdinalIgnoreCase).ToArray();
            bool applyPermissions = id == 0 || existing?.FormControllers != null ||
                selectedPermissions.Length > 0 || useFormPermissions.GetValueOrDefault();

            var role = new UserRoleBLL {
                ID = id,
                RoleName = (roleName ?? "").Trim(),
                CreatedBy = User.Identity.Name,
                FormControllers = applyPermissions
                    ? string.Join(",", selectedPermissions.Concat(new[] { PortalFormAccess.RawMaterialSplitMarker, PortalFormAccess.SidebarSplitMarker, PortalFormAccess.UtilityDashboardSplitMarker, PortalFormAccess.EhssSplitMarker }))
                    : null
            };
            if (string.IsNullOrWhiteSpace(role.RoleName) || role.RoleName.Length > 100 || role.RoleName.IndexOf('|') >= 0)
                ModelState.AddModelError("RoleName", "Enter a role name of up to 100 characters without a vertical bar.");
            if (string.Equals(role.RoleName, "Administrator", StringComparison.OrdinalIgnoreCase))
                ModelState.AddModelError("RoleName", "Administrator is a reserved role.");

            if (ModelState.IsValid && roles.Save(role) == 1)
            {
                TempData["Success"] = "Role saved successfully.";
                return RedirectToAction("list");
            }

            if (ModelState.IsValid)
                ModelState.AddModelError("", "Role could not be saved. Check whether the name is already in use or the role is protected.");
            return View("add", role);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Delete(int id)
        {
            if (roles.Delete(id) == 1)
                TempData["Success"] = "Role deactivated.";
            else
                TempData["Error"] = "Role could not be deactivated. Remove active user assignments first. Administrator is protected.";
            return RedirectToAction("list");
        }
    }

    public sealed class PortalFormAccess : ActionFilterAttribute, IAuthorizationFilter
    {
        // A form module grant covers its read and write actions. Existing action-level authorization still applies.
        public static readonly IReadOnlyDictionary<string, string> Forms =
            new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
                { "Scrapyard", "list" }, { "Meltshop", "EAFlist" }, { "CCM", "list" },
                { "CCMProduction", "list" }, { "SMPProductionDelay", "Index" },
                { "SMPDayWiseProduction", "Index" }, { "SMPReports", "list" }, { "SMPDailyDashboard", "SMPDailyDashboard" },
                { "BilletBoard", "Add" }, { "Boarding", "BilletBoard" }, { "Quality", "BilletBoard" },
                { "RMMechanical", "QCInspectionRMadd" }, { "RMMTC", "Index" },
                { "RollingMill", "AddDetails" }, { "RMReports", "list" }, { "Reporting", "ReportingSection" }, { "ShiftProductionDashboard", "ShiftProductionDashboard" },
                { "SupplyChainReport", "SupplyChainReport" }, { "RMMonthlyPerformanceReport", "RMMonthlyPerformanceReport" },
                { "Delay", "SMPlist" }, { "Maintenance", "list" },
                { "DelayCounterMeasure", "" }, { "Executive", "dashboard" }, { "FGReport", "FGReport" },
                { "Home", "Index" }, { "CMDDashboard", "dashboard" },
                { "OperationsKpi", "Index" }, { "SupplyChain", "list" }, { "Stock", "Stocklist" },
                { "Target", "list" }, { "Consumption", "list" }, { "UtilityDailyReport", "UtilityDailyReport" }, { "FerroAlloy", "list" },
                { "Fluorspar", "list" }, { "CokeCoal", "Index" }, { "LimeReactivity", "list" },
                { "SlagByProduct", "SlagByProductList" }, { "HBIDRI", "HBIDRIlist" },
                { "LadleFurnace", "LFlist" }, { "CCMYield", "CCMYieldlist" },
                { "HeatChemistry", "HeatChemistry" }, { "QCInspection", "AddInspectionRM" },
                { "BilletCharging", "Charging" }, { "FurnaceDischarge", "Discharging" },
                { "HourlyData", "RMHourlyDischarge" }, { "BundleSection", "BundleSection" },
                { "RollingMillDelay", "list" }, { "CountermeasureReport", "countermeasurelist" },
                { "MaterialStock", "add" }, { "Security", "KPIAdd" },
                { "EhssMonthly", "EhssInput" }, { "SherMandate", "SherKpiInput" }, { "SecurityGate", "GateInput" },
                { "MedicalClinic", "ClinicInput" }, { "FireEmergency", "FireInput" }, { "EhssDashboard", "EhssDashboard" },
                { "HsePerformance", "HseInput" }, { "EnvironmentPerformance", "ENVInput" },
                { "ProductionPlanning", "ProductionDashboard" }, { "RawMaterialPlanning", "RawMaterialDashboard" }, { "CommercialDashboard", "CommercialDashboard" }
            });

        public static readonly IReadOnlyList<string> Operations = Array.AsReadOnly(new[] { "Detail", "Add", "Edit", "Delete" });
        public static readonly IReadOnlyList<string> ReportModules = Array.AsReadOnly(new[] {
            "Home", "Executive", "FGReport", "CMDDashboard", "Reporting", "RMReports", "SMPReports",
            "SMPDailyDashboard", "ShiftProductionDashboard", "SupplyChainReport", "RMMonthlyPerformanceReport", "CountermeasureReport", "UtilityDailyReport", "EhssDashboard"
        });

        public static IEnumerable<string> PermissionKeys => Forms.Keys.SelectMany(module =>
            Operations.Where(operation => !ReportModules.Contains(module) || operation == "Detail")
                .Select(operation => module + ":" + operation));

        private static readonly IReadOnlyDictionary<string, string> ReportControllers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "FGReport", "Executive" },
            { "UtilityDailyReport", "Consumption" },
            { "SMPDailyDashboard", "SMPReports" },
            { "ShiftProductionDashboard", "Reporting" },
            { "SupplyChainReport", "Reporting" },
            { "RMMonthlyPerformanceReport", "Reporting" },
            { "EhssDashboard", "Security" }
        };

        internal const string RawMaterialSplitMarker = "~RawMaterialSplit";
        internal const string SidebarSplitMarker = "~SidebarSplit";
        internal const string UtilityDashboardSplitMarker = "~UtilityDashboardSplit";
        // Roles saved after the EHSS forms were split into their own permissions carry this marker.
        // Older roles keep their access to the EHSS pages through their "EHSS Detail" (Security) grant.
        internal const string EhssSplitMarker = "~EhssSplit";

        private static readonly HashSet<string> EhssModules = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "EhssMonthly", "SherMandate", "SecurityGate", "MedicalClinic", "FireEmergency", "EhssDashboard", "HsePerformance", "EnvironmentPerformance"
        };

        private static readonly IReadOnlyDictionary<string, string> FormControllers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "SlagByProduct", "Quality" }, { "HBIDRI", "Quality" },
            { "LadleFurnace", "Meltshop" }, { "CCMYield", "CCM" },
            { "HeatChemistry", "Quality" }, { "QCInspection", "Quality" },
            { "BilletCharging", "RollingMill" }, { "FurnaceDischarge", "RollingMill" },
            { "HourlyData", "RollingMill" }, { "BundleSection", "RollingMill" },
            { "RollingMillDelay", "Delay" }, { "CountermeasureReport", "Maintenance" },
            { "MaterialStock", "Stock" },
            { "EhssMonthly", "Security" }, { "SherMandate", "Security" }, { "SecurityGate", "Security" },
            { "MedicalClinic", "Security" }, { "FireEmergency", "Security" }, { "HsePerformance", "Security" }, { "EnvironmentPerformance", "Security" },
            { "ProductionPlanning", "Planning" }, { "RawMaterialPlanning", "Planning" }, { "CommercialDashboard", "Planning" }
        };

        private static readonly IReadOnlyDictionary<string, string> DisplayNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Scrapyard", "Scrapyard" }, { "Meltshop", "Electric Arc Furnace" }, { "LadleFurnace", "Laddle Furnace" },
            { "CCMProduction", "Billet Yard Report" }, { "SMPDayWiseProduction", "Day Wise Production" },
            { "SMPProductionDelay", "Day Wise Delays" }, { "CCMYield", "CCM Yield Break Down" },
            { "Delay", "Delay Record" }, { "RollingMillDelay", "Delay Record" },
            { "HeatChemistry", "Heat Chemistry" }, { "QCInspection", "QC Inspection Data - RM" },
            { "Quality", "Billet Boarding" }, { "RMMechanical", "RM Mechanical Test Result" }, { "RMMTC", "MTC Form" },
            { "RollingMill", "Rolling Mill Details" }, { "Target", "Rolling Mill Targets" },
            { "BilletCharging", "Billet Charging" }, { "FurnaceDischarge", "Furnace Discharge" },
            { "HourlyData", "Hourly Data Breakdown" }, { "BundleSection", "Bundle Section" },
            { "Maintenance", "Delay Analysis Report" }, { "CountermeasureReport", "Counter Measure Report" },
            { "DelayCounterMeasure", "Countermeasure Entry" }, { "Stock", "Supply Chain Stock" },
            { "MaterialStock", "Material Stock" }, { "SupplyChain", "Supply Chain Report" },
            { "Consumption", "Consumptions" }, { "UtilityDailyReport", "Utility Dashboard" }, { "Security", "EHSS Detail" },
            { "EhssMonthly", "EHSS Monthly Report & Input" }, { "SherMandate", "SHER Mandate Dashboard & KPIs" },
            { "SecurityGate", "Security & Gate Operations" }, { "HsePerformance", "HSE Performance Dashboard & Input" }, { "EnvironmentPerformance", "Environment Dashboard & Input" },
            { "ProductionPlanning", "SMP / RM Production Plan Dashboard & Input" }, { "RawMaterialPlanning", "Raw Material Planning & Continuity" },
            { "CommercialDashboard", "Commercial (Sales Operations) Dashboard & Input" }, { "MedicalClinic", "Medical Clinic Monthly Report" },
            { "FireEmergency", "Fire & Emergency Services Daily Log" }, { "EhssDashboard", "EHSS Dashboard (all EHSS reports)" }, { "OperationsKpi", "Operations KPI" },
            { "SlagByProduct", "Slag & By Products" }, { "HBIDRI", "DRI / HBI Analysis" },
            { "LimeReactivity", "Lime Reactivity Analysis" }, { "FerroAlloy", "Ferro Alloy Analysis" },
            { "Fluorspar", "Flurospar Analysis" }, { "CokeCoal", "Coke & Coal Analysis" },
            { "Home", "Production Dashboard" }, { "Executive", "Executive Dashboard" },
            { "FGReport", "Production, Dispatch & Stock" }, { "CMDDashboard", "CMD Dashboard" },
            { "SMPDailyDashboard", "SMP Daily Dashboard" }, { "ShiftProductionDashboard", "Shift Production Dashboard" },
            { "SupplyChainReport", "Supply Chain Dashboard" }, { "RMMonthlyPerformanceReport", "RM Monthly Performance Report" },
            { "SMPReports", "SMP Reports" }, { "RMReports", "Rolling Mill Reports" }, { "Reporting", "Operation Dashboard" }
        };

        public static string GetDisplayName(string module) =>
            DisplayNames.TryGetValue(module, out var name) ? name : module;


        private static readonly IReadOnlyDictionary<string, string> AddPages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Scrapyard", "add" }, { "Meltshop", "EAFadd" }, { "LadleFurnace", "LFadd" }, { "CCMYield", "AddYieldRecord" }, { "CCM", "add" }, { "CCMProduction", "Add" },
            { "BilletBoard", "Add" }, { "Boarding", "AddBillet" }, { "Quality", "AddBillet" },
            { "RMMechanical", "QCInspectionRMadd" }, { "RollingMill", "AddDetails" }, { "Delay", "SMPadd" },
            { "HeatChemistry", "AddChemistry" }, { "QCInspection", "AddInspectionRM" },
            { "BilletCharging", "AddCharge" }, { "FurnaceDischarge", "AddDischarge" }, { "HourlyData", "RMHourlyDischarge" },
            { "BundleSection", "AddBundleSection" }, { "RollingMillDelay", "add" }, { "MaterialStock", "add" },
            { "SlagByProduct", "AddSlagByProduct" }, { "HBIDRI", "AddHBIDRIAnalysis" },
            { "SupplyChain", "Add" }, { "Stock", "stockadd" }, { "Target", "add" }, { "Consumption", "add" },
            { "FerroAlloy", "Add" }, { "Fluorspar", "Add" }, { "CokeCoal", "Add" }, { "LimeReactivity", "Add" }
        };

        private static readonly HashSet<string> DetailActions = ActionSet(@"
            list index details detail dashboard FGReport BilletBoard EAFlist LFlist EAFdetails LFdetails
            DailyHeatSummary LFDailyHeatSummary SMPDelayReport CCMDailyHeatSummary CCMReportPDF CCMYeildPDF CCMYieldlist
            DownloadAllPdf DownloadPdf DailySummary IntegratedReport CombinedSummary CombinedSummaryExcel ProductionSummary SMPDailyDashboard StatisticReport
            UtilityDailyReport GenerateDelayReportPDF SMPdelaydetails SMPdetails SMPlist countermeasurelist
            ExportFailureAnalysisExcel Download DailyProductionRM DownloadDailyPlantStatistics DownloadDailyProductionPDF
            DownloadSMPDailyReport DownloadSMPIntegratedPDF ReportingSection RMMonthlyPerformanceReport Safe
            ShiftProductionDashboard ShiftProductionReport SMPDailySummary SupplyChainPrint SupplyChainReport
            FinishedProductShiftSummaryReport FurnaceChargingDischargingSummary PrintMTC Charging Discharging KPIlist
            ShiftProduction RMConsumptionlist BundleSection Stocklist Inspectionlist InspectionRMlist
            SlagByProductList SlagByProductDetail SlagByProductPDF HBIDRIlist HBIDRIAnalysisDetail HBIDRIAnalysisPDF
            BilletBoardPDF Boardingdetails Chemistrydetails QCInspectionRM HeatChemistry castmillCertificate EhssReport EhssInput
            SherDashboard SherKpiInput SherKpiSetup SherInitiatives SherActions
            GateDashboard GateInput EhssDashboard ClinicReport ClinicInput FireDashboard FireInput HseDashboard HseInput ENVDashboard ENVInput ENVTemplate
            ProductionDashboard ProductionPlanInput ProductionPlanTargets RawMaterialDashboard RawMaterialInput CommercialDashboard CommercialInput");

        private static readonly HashSet<string> LookupActions = ActionSet(@"
            GetProductionByDate GetEquipmentByArea GetBoardingDetails GetChemistryByHeat GetMTCDetails
            GetMTCRowsJson CheckDuplicateHeatNos CheckDuplicateHeatNosForBilletSave GetBilletBoardingByHeat
            GetChargingByHeat GetShiftMessage SetSelectedDateAjax SetSelectedShift GetDailyTargetByDate");

        private static readonly HashSet<string> CreateActions = ActionSet(@"
            SMPadd EAFadd LFadd AddSmpEquipment AddEntry AddDelayPopupDetail CreateNew
            AddInspection AddInspectionRM AddChemistry AddBundleSection
            AddShiftProduction stockadd");

        private static readonly HashSet<string> SharedSaveActions = ActionSet(@"
            SaveDaily UploadExcel InsertMaintenanceAnalysis RMHourlyDischarge SaveHeader EhssSave SherKpiSave SherAssessmentSave SherCopyYear GateSave ClinicSave FireSave HseSave ENVSave ENVUpload ProductionPlanSave RawMaterialSave CommercialSave");

        private static HashSet<string> ActionSet(string names) =>
            new HashSet<string>(names.Split((char[])null, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);

        public static bool HasPermission(IEnumerable<string> grants, string module, string operation)
        {
            if (grants.Contains(module + ":" + operation, StringComparer.OrdinalIgnoreCase) ||
                grants.Contains(module, StringComparer.OrdinalIgnoreCase))
                return true;

            if (EhssModules.Contains(module))
                return !grants.Contains(EhssSplitMarker, StringComparer.OrdinalIgnoreCase) &&
                    (grants.Contains("Security:" + operation, StringComparer.OrdinalIgnoreCase) ||
                     grants.Contains("Security", StringComparer.OrdinalIgnoreCase));

            if (module == "UtilityDailyReport" && operation == "Detail" &&
                !grants.Contains(UtilityDashboardSplitMarker, StringComparer.OrdinalIgnoreCase))
                return HasPermission(grants, "Consumption", "Detail");

            var marker = module == "SlagByProduct" || module == "HBIDRI" ? RawMaterialSplitMarker : SidebarSplitMarker;
            return FormControllers.TryGetValue(module, out var legacyController) &&
                !grants.Contains(marker, StringComparer.OrdinalIgnoreCase) &&
                (grants.Contains(legacyController + ":" + operation, StringComparer.OrdinalIgnoreCase) ||
                 grants.Contains(legacyController, StringComparer.OrdinalIgnoreCase));
        }


        public static bool TryGetMenuRoute(string[] grants, string module, out string controller, out string action)
        {
            if (!FormControllers.TryGetValue(module, out controller) && !ReportControllers.TryGetValue(module, out controller))
                controller = module;
            action = null;
            if (HasPermission(grants, module, "Detail") && Forms.TryGetValue(module, out action) && !string.IsNullOrEmpty(action))
                return true;
            return HasPermission(grants, module, "Add") && AddPages.TryGetValue(module, out action);
        }

        public void OnAuthorization(AuthorizationContext context)
        {
            var controller = context.ActionDescriptor.ControllerDescriptor.ControllerName;
            var http = context.HttpContext;
            if (string.Equals(controller, "Login", StringComparison.OrdinalIgnoreCase) ||
                http.User?.Identity?.IsAuthenticated != true)
                return;

            var access = int.TryParse(Convert.ToString(http.Items["UserID"]), out int userId)
                ? new UserRepository().GetActiveAccess(userId)
                : null;
            if (access == null)
            {
                context.Result = new HttpUnauthorizedResult();
                return;
            }

            var principal = new GenericPrincipal(http.User.Identity, new[] { access.RoleName });
            http.User = principal;
            Thread.CurrentPrincipal = principal;

            if (access.FormControllers == null || principal.IsInRole("Administrator"))
                return;

            if (controller.Equals("User", StringComparison.OrdinalIgnoreCase) ||
                controller.Equals("UserRole", StringComparison.OrdinalIgnoreCase))
            {
                context.Result = new HttpStatusCodeResult(403);
                return;
            }

            http.Items["PortalFormControllers"] = access.FormControllers.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        }


        public override void OnActionExecuting(ActionExecutingContext context)
        {
            var grants = context.HttpContext.Items["PortalFormControllers"] as string[];
            if (grants == null)
                return;

            var controller = context.ActionDescriptor.ControllerDescriptor.ControllerName;
            var action = context.ActionDescriptor.ActionName;
            var permissionAction = action.Equals("SupplyChainPrint", StringComparison.OrdinalIgnoreCase)
                ? "SupplyChainReport" : action;
            var module = ReportControllers.TryGetValue(permissionAction, out var reportController) &&
                controller.Equals(reportController, StringComparison.OrdinalIgnoreCase)
                ? permissionAction : controller;

            module = ResolveFormModule(controller, action, module);
            if (controller.Equals("BilletBoard", StringComparison.OrdinalIgnoreCase))
                module = "Quality";

            if (controller == "Home" && action.Equals("Forms", StringComparison.OrdinalIgnoreCase))
                return;
            if (controller == "Home" && !HasPermission(grants, module, "Detail"))
            {
                context.Result = new RedirectToRouteResult(new System.Web.Routing.RouteValueDictionary(new { controller = "Home", action = "Forms" }));
                return;
            }

            // Reports opened from the SMP Reports / Rolling Mill Reports pages run on other controllers.
            // The report page's Detail permission covers them.
            string reportPage;
            if (ReportPageActions.TryGetValue(controller + "/" + action, out reportPage) &&
                HasPermission(grants, reportPage, "Detail"))
                return;

            // The extra delay-detail popup is used by both the SMP and the Rolling Mill delay pages.
            string[] sharedModules;
            if (SharedAddActions.TryGetValue(controller + "/" + action, out sharedModules) &&
                sharedModules.Any(shared => HasPermission(grants, shared, "Add")))
                return;

            bool sharedMechanicalLookup = module == "QCInspection" && LookupActions.Contains(action) &&
                new[] { "Detail", "Add", "Edit" }.Any(operation => HasPermission(grants, "RMMechanical", operation));
            bool stockSave = module == "MaterialStock" &&
                context.HttpContext.Request.HttpMethod.Equals("POST", StringComparison.OrdinalIgnoreCase);
            if (stockSave)
                module = "Stock";
            if (!sharedMechanicalLookup && (!Forms.ContainsKey(module) || !CanExecute(context, grants, module, action)))
                context.Result = new HttpStatusCodeResult(403);
        }

        private static readonly IReadOnlyDictionary<string, string> ReportPageActions =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Reporting/ShiftProductionReport", "RMReports" },
                { "Meltshop/DailyHeatSummary", "SMPReports" },
                { "Meltshop/LFDailyHeatSummary", "SMPReports" },
                { "CCM/CCMDailyHeatSummary", "SMPReports" },
                { "Security/EhssReport", "EhssDashboard" },
                { "Security/SherDashboard", "EhssDashboard" },
                { "Security/GateDashboard", "EhssDashboard" },
                { "Security/ClinicReport", "EhssDashboard" },
                { "Security/FireDashboard", "EhssDashboard" },
                { "Security/HseDashboard", "EhssDashboard" },
                { "Security/ENVDashboard", "EhssDashboard" }
            };

        private static readonly IReadOnlyDictionary<string, string[]> SharedAddActions =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                { "Delay/AddDelayPopupDetail", new[] { "Delay", "RollingMillDelay" } }
            };

        private static readonly IReadOnlyDictionary<string, string> SidebarActions =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Quality/HeatChemistry", "HeatChemistry" }, { "Quality/AddChemistry", "HeatChemistry" },
                { "Quality/Chemistrydetails", "HeatChemistry" }, { "Quality/GetChemistryByHeat", "HeatChemistry" },
                { "Quality/AddInspectionRM", "QCInspection" }, { "Quality/InspectionRMlist", "QCInspection" },
                { "Quality/AddInspection", "QCInspection" }, { "Quality/Inspectionlist", "QCInspection" },
                { "Quality/QCInspectionRM", "QCInspection" }, { "Quality/QCInspectionRMadd", "QCInspection" },
                { "Quality/DeleteQCInspectionRM", "QCInspection" }, { "Quality/GenerateMTC", "QCInspection" },
                { "Quality/GetBoardingDetails", "QCInspection" }, { "Quality/GetMTCDetails", "QCInspection" },
                { "Quality/GetMTCRowsJson", "QCInspection" },
                { "Meltshop/LFlist", "LadleFurnace" }, { "Meltshop/LFadd", "LadleFurnace" },
                { "Meltshop/LFdetails", "LadleFurnace" }, { "Meltshop/LFdelete", "LadleFurnace" },
                { "Meltshop/LFedit", "LadleFurnace" },
                { "Meltshop/LFDailyHeatSummary", "LadleFurnace" },
                { "CCM/CCMYieldlist", "CCMYield" }, { "CCM/DeleteYieldRecord", "CCMYield" }, { "CCM/AddYieldRecord", "CCMYield" }, { "CCM/CCMYeildPDF", "CCMYield" },
                { "RollingMill/Charging", "BilletCharging" }, { "RollingMill/AddCharge", "BilletCharging" },
                { "RollingMill/deleteCharging", "BilletCharging" }, { "RollingMill/GetBilletBoardingByHeat", "BilletCharging" },
                { "RollingMill/Discharging", "FurnaceDischarge" }, { "RollingMill/AddDischarge", "FurnaceDischarge" },
                { "RollingMill/deleteDischarging", "FurnaceDischarge" }, { "RollingMill/GetChargingByHeat", "FurnaceDischarge" },
                { "RollingMill/RMHourlyDischarge", "HourlyData" },
                { "RollingMill/BundleSection", "BundleSection" }, { "RollingMill/AddBundleSection", "BundleSection" },
                { "RollingMill/InsertBundleSection", "BundleSection" }, { "RollingMill/deleteBundle", "BundleSection" },
                { "Delay/list", "RollingMillDelay" }, { "Delay/add", "RollingMillDelay" },
                { "Delay/delete", "RollingMillDelay" }, { "Delay/AddEntry", "RollingMillDelay" },
                { "Maintenance/countermeasurelist", "CountermeasureReport" },
                { "Stock/add", "MaterialStock" },
                { "Security/EhssReport", "EhssMonthly" }, { "Security/EhssInput", "EhssMonthly" }, { "Security/EhssSave", "EhssMonthly" },
                { "Security/SherDashboard", "SherMandate" }, { "Security/SherAssessmentSave", "SherMandate" }, { "Security/SherKpiInput", "SherMandate" }, { "Security/SherKpiSave", "SherMandate" },
                { "Security/SherKpiSetup", "SherMandate" }, { "Security/AddSherKpi", "SherMandate" }, { "Security/DeleteSherKpi", "SherMandate" }, { "Security/SherCopyYear", "SherMandate" },
                { "Security/SherInitiatives", "SherMandate" }, { "Security/AddSherInitiative", "SherMandate" }, { "Security/DeleteSherInitiative", "SherMandate" }, { "Security/SherActions", "SherMandate" },
                { "Security/AddSherAction", "SherMandate" }, { "Security/DeleteSherAction", "SherMandate" },
                { "Security/GateDashboard", "SecurityGate" }, { "Security/GateInput", "SecurityGate" }, { "Security/GateSave", "SecurityGate" },
                { "Security/ClinicReport", "MedicalClinic" }, { "Security/ClinicInput", "MedicalClinic" }, { "Security/ClinicSave", "MedicalClinic" },
                { "Security/FireDashboard", "FireEmergency" }, { "Security/FireInput", "FireEmergency" }, { "Security/FireSave", "FireEmergency" },
                { "Security/HseDashboard", "HsePerformance" }, { "Security/HseInput", "HsePerformance" }, { "Security/HseSave", "HsePerformance" },
                { "Security/ENVDashboard", "EnvironmentPerformance" }, { "Security/ENVInput", "EnvironmentPerformance" }, { "Security/ENVSave", "EnvironmentPerformance" }, { "Security/ENVUpload", "EnvironmentPerformance" }, { "Security/ENVTemplate", "EnvironmentPerformance" },
                { "Planning/ProductionDashboard", "ProductionPlanning" }, { "Planning/ProductionPlanInput", "ProductionPlanning" },
                { "Planning/ProductionPlanTargets", "ProductionPlanning" }, { "Planning/ProductionPlanSave", "ProductionPlanning" },
                { "Planning/RawMaterialDashboard", "RawMaterialPlanning" }, { "Planning/RawMaterialInput", "RawMaterialPlanning" }, { "Planning/RawMaterialSave", "RawMaterialPlanning" },
                { "Planning/CommercialDashboard", "CommercialDashboard" }, { "Planning/CommercialInput", "CommercialDashboard" }, { "Planning/CommercialSave", "CommercialDashboard" }
            };

        private static string ResolveFormModule(string controller, string action, string defaultModule)
        {
            if (controller.Equals("Quality", StringComparison.OrdinalIgnoreCase))
            {
                if (action.IndexOf("SlagByProduct", StringComparison.OrdinalIgnoreCase) >= 0)
                    return "SlagByProduct";
                if (action.IndexOf("HBIDRI", StringComparison.OrdinalIgnoreCase) >= 0)
                    return "HBIDRI";
            }

            return SidebarActions.TryGetValue(controller + "/" + action, out var module) ? module : defaultModule;
        }


        private static bool CanExecute(ActionExecutingContext context, string[] grants, string module, string action)
        {
            bool billetEndpoint = context.ActionDescriptor.ControllerDescriptor.ControllerName.Equals("BilletBoard", StringComparison.OrdinalIgnoreCase);
            Func<string, bool> has = operation => HasPermission(grants, module, operation) ||
                (billetEndpoint && HasPermission(grants, "BilletBoard", operation));
            if (action.IndexOf("delete", StringComparison.OrdinalIgnoreCase) >= 0 || action == "RemoveHeat" || action == "CancelReset")
                return has("Delete");
            if (LookupActions.Contains(action))
                return has("Detail") || has("Add") || has("Edit");
            if (module == "Security" && (action == "KPIAdd" || action == "FSadd"))
                return has("Detail") || has("Add");
            if (context.HttpContext.Request.HttpMethod.Equals("GET", StringComparison.OrdinalIgnoreCase) &&
                (action == "AddInspectionRM" || (module == "RollingMill" && action == "AddDetails") || module == "HourlyData" || module == "MaterialStock" ||
                (module == "RMMechanical" && action == "QCInspectionRMadd")) && has("Detail"))
                return true;
            if (DetailActions.Contains(action))
                return has("Detail");
            if (action.Equals("SMPedit", StringComparison.OrdinalIgnoreCase) || action.Equals("EAFedit", StringComparison.OrdinalIgnoreCase) ||
                action.Equals("LFedit", StringComparison.OrdinalIgnoreCase) || action.StartsWith("Edit", StringComparison.OrdinalIgnoreCase) ||
                action.StartsWith("Update", StringComparison.OrdinalIgnoreCase) ||
                action == "FinalizeMTC" || action == "GenerateMTC" || action == "AddHeat" || action == "AddHeats")
                return has("Edit");

            if (action == "SaveMultiple")
            {
                var measures = context.ActionParameters.Values.OfType<ViewModel.DelayCounterMeasureVM>()
                    .FirstOrDefault()?.CounterMeasures;
                return measures != null && measures.All(item => item != null && has(item.ID > 0 ? "Edit" : "Add"));
            }

            if (module == "OperationsKpi" && action == "Save")
                return has("Add") && has("Edit");
            if (SharedSaveActions.Contains(action) || (module == "RollingMill" && action == "AddDetails" && !context.HttpContext.Request.HttpMethod.Equals("GET", StringComparison.OrdinalIgnoreCase)))
                return has("Add") && has("Edit");
            if (CreateActions.Contains(action))
                return has("Add");

            if (action.Equals("Add", StringComparison.OrdinalIgnoreCase) ||
                action.Equals("Save", StringComparison.OrdinalIgnoreCase) || action == "InsertBundleSection" ||
                action.StartsWith("Add", StringComparison.OrdinalIgnoreCase) || action == "QCInspectionRMadd")
                return has(HasRecordId(context.ActionParameters) ? "Edit" : "Add");

            return false;
        }

        private static bool HasRecordId(IDictionary<string, object> parameters)
        {
            foreach (var parameter in parameters)
            {
                if (parameter.Value == null)
                    continue;
                if (parameter.Key.Equals("id", StringComparison.OrdinalIgnoreCase) ||
                    parameter.Key.Equals("dailyId", StringComparison.OrdinalIgnoreCase) ||
                    parameter.Key.Equals("editId", StringComparison.OrdinalIgnoreCase) ||
                    parameter.Key.Equals("inspectionID", StringComparison.OrdinalIgnoreCase))
                {
                    if (Convert.ToInt32(parameter.Value) > 0)
                        return true;
                    continue;
                }

                object model = parameter.Value;
                var master = model.GetType().GetProperty("Master");
                if (master != null)
                    model = master.GetValue(model);
                var id = model?.GetType().GetProperty("ID");
                if (id != null && Convert.ToInt32(id.GetValue(model)) > 0)
                    return true;
            }

            return false;
        }
    }
}
