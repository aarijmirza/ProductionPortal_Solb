# Production Portal issue changelog

Source: PORTAL ISSEUS -24-Noc-26.docx. Application edits are in the existing Visual Studio solution. SQL procedure changes were applied to Production_Solb. No table schema changes were required.

| Issue | Files or SQL changed | Verification and remaining work |
|---|---|---|
| 1 | CMDDashboardController.cs, Views/CMDDashboard/dashboard.cshtml. Uses SMPReportsRepository and sp_GetSMPDashboardFromDayWiseProduction. | Live Nov 1–24 returned 0 MT MTD and 86,547 MT YTD. CMD uses those same fields. A nonzero November plan requires source data in SMPDayWiseProduction. The working daily plan path was retained. |
| 2 | sp_GetCMDPerformanceDashboard, reads BundlingSection and BilletDischarging. | CMD YTD for Nov 24 matched the Finished Product Shift Summary at 6,496 MT RM1 and 150,906.625 MT RM2. Eligibility uses matching active plant, shift, heat and day. The YTD card is the affected scope. |
| 3 | sp_GetCMDPerformanceDashboard. | Excluded Unspecified Equipment before ranking. November evaluation returned five valid RM2 rows. Existing delay entries were preserved for Operations to correct. |
| 4 | sp_GetCMDPerformanceDashboard, reads SMPDelayDaywise and the existing FailureAnalysis source. The CMD Razor view renders the five highest-ranked causes per plant. | Live SQL returned SMP RCA rows in January, February, March and August. Existing legacy matches take precedence for the same date and delay code. |
| 5 | sp_GetCMDPerformanceDashboard, MaintenanceRepository.cs, CMDPerformanceDashboardVM.cs, Views/CMDDashboard/dashboard.cshtml. | Included source-specific SMP actions and displayed the selected-range closure separately from the existing accumulated chart. Live procedure returned 139 selected actions in August and 8 for Nov 1–24. |
| 6 | sp_GetCounterMeasureFollowupTracker, MaintenanceController.cs, Views/Maintenance/countermeasurelist.cshtml. | Plant/filter state is preserved. The SQL no longer switches source classification when a plant is selected. Live RM2 open and closed filters returned 20 and 34 distinct action IDs respectively in the tested Aug–Nov range. |
| 7 | sp_GetFailureAnalysisFileByDelayID, sp_GetCounterMeasureFollowupTracker, DelayRepository.cs, CounterMeasureFollowupVM.cs, DelayCounterMeasureController.cs, Views/DelayCounterMeasure/add.cshtml, Views/Maintenance/countermeasurelist.cshtml. | Source Failure Reports appear separately from evidence. Verified stored metadata for SMP delay 384. No linked Failure Report was present in the tested tracker result, and physical file retrieval remains unverified. |
| 8 | DelayCounterMeasureController.cs, DelayCounterMeasureRepository.cs, Views/DelayCounterMeasure/add.cshtml, sp_SaveDelayCounterMeasure, reads/writes DelayCounterMeasure. | Restored the MVC route, kept the source on redirects, and exposed the standard SAP fields. Live insert/read tests preserved SAP and status for each source. Test rows were rolled back. Ambiguous overlapping Steel Making and Rolling Mill identities are rejected to prevent misattribution. Browser save/reload remains unverified. |
| 9 | sp_GetCounterMeasureFollowupTracker, DelayRepository.cs, CounterMeasureFollowupVM.cs, Views/Maintenance/countermeasurelist.cshtml. | Report Delay Code now comes from the same source delay as the detail page. Live Aug–Nov tracker returned 129 populated codes. |
| 10 | MaintenanceController.cs, Views/Maintenance/countermeasurelist.cshtml, sp_GetCounterMeasureFollowupTracker. | Tested reversed date range with plant/status. The empty table now delegates its message to DataTables. |
| 11 | sp_GetCounterMeasureFollowupTracker and Views/Maintenance/countermeasurelist.cshtml. | Source Delay ID and Counter Measure ID are separately labeled. Delay 1330 has four distinct actions. The tested Open and Closed action-ID sets had no overlap. |
| 12 | No historical records were inserted or inferred. Inspected DelayCounterMeasure and sp_GetCounterMeasureFollowupTracker. | The live tracker returned zero rows for January–July 2026. The earliest stored creation date is August 19, 2026 and no creation dates are null. Recovering earlier actions requires historical source records. |
| 13 | Views/CMDDashboard/dashboard.cshtml. | Reused assets/images/logo.png inside the PDF capture region and confirmed the asset exists. PDF output was not visually verified. |

A pre-existing CCM Razor reference to the removed Strand property was updated to use the five model strands. The .NET Debug solution build passed. Targeted Razor compilation passed for the CMD dashboard, Counter Measure tracker and detail, and CCM detail views. Whole-site Razor precompilation remains blocked by pre-existing model references in EAFdetails.cshtml. Local route checks require an authenticated portal session.

## Signed-in verification on 26 November 2026

- Issues 1–5: November CMD rendered 0 MT SMP MTD plan, 86,547 MT SMP YTD plan, 6,496 MT RM1 YTD actual, and 150,907 MT RM2 YTD actual (rounded from 150,906.625). The equipment placeholder was absent, the RCA panel rendered its available November rows, and RM2 selected-range closure was 12.5%. No active SMP production rows exist for November 1–24.
- Issues 6, 9–11: The browser normalized reversed dates and returned 34 Closed and 20 Open RM2 actions. All 129 Delay Codes in the test window matched the underlying action-to-delay relationship. The RM2 filter sets did not overlap.
- Issues 7–8: Restored missing dbo.sp_GetMaintenanceRecordBySourceID for Steel Making and Rolling Mill in the live database. The signed-in SMP detail for delay 384 opened its stored 1600 × 900 Failure Report image. Rolling Mill delay 1330 loaded four existing actions with SAP values and their current statuses. The save-write step was verified by the prior rolled-back SQL test. No new live browser test action was submitted.
- Issue 12: The live table contains zero records created before August 2026.
- Issue 13: Downloaded the exported November PDF and inspected the embedded report header. The SOLB Steel logo is visible.

## Steel Making tracker filter follow-up

Updated dbo.sp_GetCounterMeasureFollowupTracker so FailureAnalysis-linked Steel Making actions remain visible with the SMP plant filter. The report's plant comes from the delay record even when its analysis uses the shared FailureAnalysis table. For January 1 through November 26, the SMP and Steel Making filters each returned the same 70 action IDs as Steel Making under All Plants. SMP + Closed returned 32. All Plants retained 129 actions and RM2 retained 59, with the same IDs before and after. Verified in live SQL.

## Counter Measure source reconciliation

Removed text-based collapse in dbo.sp_GetCounterMeasureFollowupTracker. The report now returns one row per eligible saved action ID, even when two actions share a description. Different SAP numbers and statuses were present on such rows. Exact ID reconciliation for January 1 through November 26 verified 105 Steel Making, 104 RM2 and zero RM1 actions. SMP Open and Closed ID sets had no overlap. No historical Steel Making action had an unambiguous same-delay-code and same-date mapping to SMPDelayDaywise, and no active action had a verified native SMP link. The historical actions retain their original FailureAnalysis and PlantDelay links. No source rows or IDs were changed.

## Approved SMP-only tracker cutover

With explicit user approval, dbo.sp_GetCounterMeasureFollowupTracker now uses SMPDelayDaywise for SMP delay and analysis records. The tracker view labels rows without a linked saved action as Analysis only and excludes them from the action-status summary. Linked saved actions retain their own IDs and status. For January 1 through November 26, 266 SMP delay IDs and codes matched the source. RM1 and RM2 result IDs were unchanged (0 and 104). The 105 legacy Steel Making actions remain stored and are excluded from tracker output. Targeted tracker Razor compilation passed.

## Separate MTBF and MTTR rows

The live tracker returns Increase MTBF and Decrease MTTR separately from SMPDelayDaywise for SMP and from the latest active FailureAnalysis for Rolling Mill. Existing saved actions and statuses remain visible. Source actions without matching saved actions are marked Analysis only and excluded from saved-action status counts. Live SQL confirmed example pairs at SS-SMP-001, DLY-2026-0210 (RM1) and DLY-2026-0009 (RM2), and identical saved action IDs and statuses before and after. The Debug build and tracker Razor compilation passed.

## SMP countermeasure tracker source and report status

The SMP branch of dbo.sp_GetCounterMeasureFollowupTracker now uses only dbo.SMPDelayDaywise. DelayRepository and CounterMeasureFollowupVM carry native analysis details to the maintenance tracker. The SMP filter shows failure report status, counts each delay once and omits follow-up-only columns. Verified 515 tracker rows, 132 distinct closed report delays and both actions for SS-SMP-389. RM1 and RM2 tracker results matched before and after. Debug build and tracker Razor compilation passed.

## Maintenance Analysis and Counter Measure fields by plant

MaintenanceController, DelayRepository, DelayCounterMeasureRepository, PlantDelayBLL, CounterMeasureFollowupVM, and the Maintenance detail and tracker views now route the analysis form by its explicit source and display follow-up fields for both plants. dbo.sp_SaveSMPMaintenanceAnalysis writes the SMP form and its additional action entries to dbo.SMPDelayDaywise. Rolling Mill uses the existing FailureAnalysis save procedures. dbo.DelayCounterMeasure now has separate parent keys for SMP and Rolling Mill. Updated dbo.sp_GetMaintenanceRecordBySourceID, dbo.sp_SaveDelayCounterMeasure, dbo.sp_GetCounterMeasuresByPlantDelayID, dbo.sp_GetDelayCounterMeasureByID and dbo.sp_GetCounterMeasureFollowupTracker. Rollback tests on SMP delay 169 and RM2 delay 1892 exercised analysis saves, separate actions and populated follow-up fields. Repeated SMP additional action was returned once. Debug build and both Maintenance Razor views compiled. Signed-in browser form submission remains unverified.

## Agency summary completeness
SMP agency totals now use sp_GetSMPAgencyReportSummary over active SMPDelayDaywise records. DelayRepository, CounterMeasureFollowupVM, MaintenanceController and the tracker view group by agency, retain zero matches for filters and display unrecorded statuses. Verified 9 agencies, 389 delays, 132 closed, 257 without status, and the Closed/date filter. Build and tracker Razor compilation passed.

## Document recheck on 8 December 2026

| Issue | Current verification |
|---|---|
| 1 | CMD accumulated plan and SMP production source agree. Nov 1–24 plan is 0 MT and YTD plan is 86,547 MT. November has zero active SMP daily production rows. An approved November daily plan is required to fill the source. |
| 2 | CMD now reads Finished Product Shift Summary for selected-period, month-to-date and year-to-date RM actuals. The November 24 YTD totals matched 6,496 MT for RM1 and 150,941.315 MT for RM2. |
| 3 | No unspecified equipment ranked in the seven months tested. Interactive delay forms now reject the placeholder and require equipment on mechanical and electrical delays. |
| 4 | SMP RCA returned entries in January, February, March and August. The SMP source has no active delays for September through November 24. |
| 5 | The selected-period closure query returned August, September, October and November results where stored actions existed. November 1–24 returned one closed RM2 action out of five. |
| 6 | The SMP tracker uses Failure Report Status for both grid and summary. A Closed filter returned 47 distinct reports in both. |
| 7 | Chrome opened the existing Failure Report for SMP delay 384 from the countermeasure page. Tracker output also contained its link. |
| 8 | Controller rollback tests on SMP 376 and RM 1814 saved SAP order, suborder and status, retained the source link and rejected duplicate inserts. The new SAP Order No. tracker column returned the saved order and status for both sources. |
| 9 | All 1,041 tracker rows in the test range matched their source delay code by source and ID. |
| 10 | Reversed dates normalized to Aug 1–Nov 24. RM2 returned 15 Open and 37 Closed countermeasures. |
| 11 | Open and Closed action IDs had zero overlap. Historical delay 1330 has four distinct action IDs. |
| 12 | Jan–Jul displays 616 analysis rows and zero saved actions. The earliest source countermeasure creation date is August 19. Original Jan–Jul countermeasure records are required for a historical backfill. |
| 13 | Downloaded and opened the November CMD PDF in Chrome. The SOLB Steel logo was visible on the first page. |

Debug solution build passed. The affected report and entry views passed targeted Razor compilation.

## RM dashboard production parity

The Rolling Mill Shift Production Dashboard now uses the same finished-product weight as CMD and the Finished Product Shift Summary, once per plant, date, shift and heat. The August 31 YTD actual matches at 6,496 MT for RM1 and 103,996.742 MT for RM2. The November 24 YTD RM2 actual matches at 150,941.315 MT. Daily and month-to-date values also matched at both cutoffs. The two March heats causing the prior 195.436 MT difference now use the same finished weights.
