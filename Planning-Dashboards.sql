/*
    Planning & Control dashboards - Production_Solb
      1. SMP / RM1 / RM2 production plan (campaign, daily plan, grade/size plan)
      2. Raw material planning & continuity (yearly plan, metallic mix, material register)
      3. Commercial (sales orders, sales plan, collections)
    Creates new tables only and fills the first plan / materials / month from the
    14-Dec-2026 PDF reports. Nothing existing is changed or deleted. Safe to run more than once.
*/
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.PlanCampaign', N'U') IS NULL
CREATE TABLE dbo.PlanCampaign
(
    ID          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PlanCampaign PRIMARY KEY,
    Name        NVARCHAR(100) NOT NULL,
    StartDate   DATE NOT NULL,
    EndDate     DATE NOT NULL,
    PreparedBy  NVARCHAR(100) NULL,
    Remarks     NVARCHAR(MAX) NULL,
    StatusID    INT NOT NULL CONSTRAINT DF_PlanCampaign_Status DEFAULT (1),
    CreatedBy   NVARCHAR(100) NULL,
    CreatedDate DATETIME NOT NULL CONSTRAINT DF_PlanCampaign_Created DEFAULT (GETDATE()),
    UpdatedBy   NVARCHAR(100) NULL,
    UpdatedDate DATETIME NULL
);

IF OBJECT_ID(N'dbo.PlanCampaignDaily', N'U') IS NULL
CREATE TABLE dbo.PlanCampaignDaily
(
    ID          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PlanCampaignDaily PRIMARY KEY,
    CampaignID  INT NOT NULL,
    Plant       NVARCHAR(10) NOT NULL,      -- SMP, RM1, RM2
    PlanDate    DATE NOT NULL,
    PlanMT      DECIMAL(18,3) NOT NULL,
    CONSTRAINT UQ_PlanCampaignDaily UNIQUE (CampaignID, Plant, PlanDate)
);

IF OBJECT_ID(N'dbo.PlanCampaignItem', N'U') IS NULL
CREATE TABLE dbo.PlanCampaignItem
(
    ID          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PlanCampaignItem PRIMARY KEY,
    CampaignID  INT NOT NULL,
    Plant       NVARCHAR(10) NOT NULL,      -- SMP (grade), RM1 / RM2 (size)
    ItemName    NVARCHAR(100) NOT NULL,     -- e.g. AISI 1008, R 12, WR 5.5, RIC 8
    Profile     NVARCHAR(10) NULL,          -- RB, WR, RC, PB (rolling mill items, matched with Bundling Section)
    Size        NVARCHAR(20) NULL,          -- 12, 5.5 ... (mm)
    PlanMT      DECIMAL(18,3) NOT NULL,
    ManualActualMT DECIMAL(18,3) NULL,      -- SMP grades: actual entered by Planning
    SortOrder   INT NOT NULL CONSTRAINT DF_PlanCampaignItem_Sort DEFAULT (0)
);

IF OBJECT_ID(N'dbo.RawMatPlanYear', N'U') IS NULL
CREATE TABLE dbo.RawMatPlanYear
(
    PlanYear        INT NOT NULL CONSTRAINT PK_RawMatPlanYear PRIMARY KEY,
    SelectedQuarter TINYINT NOT NULL CONSTRAINT DF_RawMatPlanYear_Q DEFAULT (1),
    DriPct          DECIMAL(9,3) NOT NULL,
    HbiPct          DECIMAL(9,3) NOT NULL,
    ScrapPct        DECIMAL(9,3) NOT NULL,
    MetallicYieldPct DECIMAL(9,3) NOT NULL,
    DailyUseBasisDays INT NOT NULL CONSTRAINT DF_RawMatPlanYear_Days DEFAULT (365),
    PreparedBy      NVARCHAR(100) NULL,
    UpdatedBy       NVARCHAR(100) NULL,
    UpdatedDate     DATETIME NULL
);

IF OBJECT_ID(N'dbo.RawMatPlanMonth', N'U') IS NULL
CREATE TABLE dbo.RawMatPlanMonth
(
    PlanYear       INT NOT NULL,
    PlanMonth      TINYINT NOT NULL,
    ProductionMT   DECIMAL(18,3) NOT NULL,
    ProductionDays INT NOT NULL,
    CONSTRAINT PK_RawMatPlanMonth PRIMARY KEY (PlanYear, PlanMonth)
);

IF OBJECT_ID(N'dbo.RawMatMaterial', N'U') IS NULL
CREATE TABLE dbo.RawMatMaterial
(
    ID              INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_RawMatMaterial PRIMARY KEY,
    ItemCode        NVARCHAR(30) NULL,
    Material        NVARCHAR(100) NOT NULL,
    MaterialGroup   NVARCHAR(50) NOT NULL,
    UOM             NVARCHAR(10) NOT NULL,      -- MT or KG
    SpecificUse     DECIMAL(18,4) NULL,         -- kg (or UOM-kg) per ton of billet; metallics use the mix when MetallicKind is set
    StockQty        DECIMAL(18,3) NULL,         -- manual stock in UOM
    StockDate       DATE NULL,
    OnOrderQty      DECIMAL(18,3) NULL,
    ReorderCoverDays DECIMAL(9,2) NULL,         -- lead time + safety days covered by the reorder point
    MetallicKind    NVARCHAR(10) NULL,          -- DRI, HBI, SCRAP
    UseLiveStock    BIT NOT NULL CONSTRAINT DF_RawMatMaterial_Live DEFAULT (0),   -- stock from latest Supply Chain daily report
    ActualColumn    NVARCHAR(50) NULL,          -- SMP Day Wise Production column with actual kg/t
    UnitPrice       DECIMAL(18,2) NULL,         -- SAR per UOM (optional, for budget)
    SortOrder       INT NOT NULL CONSTRAINT DF_RawMatMaterial_Sort DEFAULT (0),
    StatusID        INT NOT NULL CONSTRAINT DF_RawMatMaterial_Status DEFAULT (1),
    UpdatedBy       NVARCHAR(100) NULL,
    UpdatedDate     DATETIME NULL
);

IF OBJECT_ID(N'dbo.CommercialMonthly', N'U') IS NULL
CREATE TABLE dbo.CommercialMonthly
(
    PeriodYear        INT NOT NULL,
    PeriodMonth       TINYINT NOT NULL,
    OrdersLcRebar     DECIMAL(18,3) NULL,
    OrdersLcWireRod   DECIMAL(18,3) NULL,
    OrdersCashRebar   DECIMAL(18,3) NULL,
    OrdersCashWireRod DECIMAL(18,3) NULL,
    PlanLcRebar       DECIMAL(18,3) NULL,
    PlanLcWireRod     DECIMAL(18,3) NULL,
    PlanCashRebar     DECIMAL(18,3) NULL,
    PlanCashWireRod   DECIMAL(18,3) NULL,
    CollectionCash    DECIMAL(18,2) NULL,
    CollectionSteefco DECIMAL(18,2) NULL,
    CollectionLc      DECIMAL(18,2) NULL,
    Remarks           NVARCHAR(MAX) NULL,
    UpdatedBy         NVARCHAR(100) NULL,
    UpdatedDate       DATETIME NULL,
    CONSTRAINT PK_CommercialMonthly PRIMARY KEY (PeriodYear, PeriodMonth)
);

-- ---------- First data (only when the tables are still empty) ----------
IF NOT EXISTS (SELECT 1 FROM dbo.PlanCampaign)
BEGIN
    DECLARE @C INT;
    INSERT dbo.PlanCampaign (Name, StartDate, EndDate, PreparedBy, CreatedBy)
    VALUES (N'Plan 1 | Dec-2026 to Jan-2027', '2026-12-08', '2027-01-06', N'Mohammed Althamash', N'Setup');
    SET @C = SCOPE_IDENTITY();

    INSERT dbo.PlanCampaignDaily (CampaignID, Plant, PlanDate, PlanMT)
    SELECT @C, v.Plant, v.PlanDate, v.PlanMT FROM (VALUES
    (N'SMP', '2026-12-08', 1400),
    (N'SMP', '2026-12-09', 1820),
    (N'SMP', '2026-12-10', 2240),
    (N'SMP', '2026-12-11', 2240),
    (N'SMP', '2026-12-12', 2240),
    (N'SMP', '2026-12-13', 2240),
    (N'SMP', '2026-12-14', 2240),
    (N'SMP', '2026-12-15', 2240),
    (N'SMP', '2026-12-16', 0),
    (N'SMP', '2026-12-17', 1820),
    (N'SMP', '2026-12-18', 2240),
    (N'SMP', '2026-12-19', 2240),
    (N'SMP', '2026-12-20', 2240),
    (N'SMP', '2026-12-21', 2240),
    (N'SMP', '2026-12-22', 2240),
    (N'SMP', '2026-12-23', 0),
    (N'SMP', '2026-12-24', 1820),
    (N'SMP', '2026-12-25', 2240),
    (N'SMP', '2026-12-26', 2240),
    (N'SMP', '2026-12-27', 2240),
    (N'SMP', '2026-12-28', 2240),
    (N'SMP', '2026-12-29', 2240),
    (N'SMP', '2026-12-30', 2240),
    (N'SMP', '2026-12-31', 2240),
    (N'SMP', '2027-01-01', 2240),
    (N'SMP', '2027-01-02', 1580),
    (N'SMP', '2027-01-03', 0),
    (N'SMP', '2027-01-04', 0),
    (N'SMP', '2027-01-05', 0),
    (N'SMP', '2027-01-06', 0),
    (N'RM1', '2026-12-08', 0),
    (N'RM1', '2026-12-09', 0),
    (N'RM1', '2026-12-10', 0),
    (N'RM1', '2026-12-11', 0),
    (N'RM1', '2026-12-12', 0),
    (N'RM1', '2026-12-13', 800),
    (N'RM1', '2026-12-14', 800),
    (N'RM1', '2026-12-15', 800),
    (N'RM1', '2026-12-16', 800),
    (N'RM1', '2026-12-17', 800),
    (N'RM1', '2026-12-18', 800),
    (N'RM1', '2026-12-19', 800),
    (N'RM1', '2026-12-20', 800),
    (N'RM1', '2026-12-21', 800),
    (N'RM1', '2026-12-22', 800),
    (N'RM1', '2026-12-23', 800),
    (N'RM1', '2026-12-24', 800),
    (N'RM1', '2026-12-25', 800),
    (N'RM1', '2026-12-26', 800),
    (N'RM1', '2026-12-27', 800),
    (N'RM1', '2026-12-28', 800),
    (N'RM1', '2026-12-29', 800),
    (N'RM1', '2026-12-30', 800),
    (N'RM1', '2026-12-31', 800),
    (N'RM1', '2027-01-01', 800),
    (N'RM1', '2027-01-02', 670),
    (N'RM1', '2027-01-03', 0),
    (N'RM1', '2027-01-04', 0),
    (N'RM1', '2027-01-05', 0),
    (N'RM1', '2027-01-06', 0),
    (N'RM2', '2026-12-08', 0),
    (N'RM2', '2026-12-09', 0),
    (N'RM2', '2026-12-10', 0),
    (N'RM2', '2026-12-11', 0),
    (N'RM2', '2026-12-12', 0),
    (N'RM2', '2026-12-13', 1000),
    (N'RM2', '2026-12-14', 1200),
    (N'RM2', '2026-12-15', 1600),
    (N'RM2', '2026-12-16', 1600),
    (N'RM2', '2026-12-17', 1600),
    (N'RM2', '2026-12-18', 1600),
    (N'RM2', '2026-12-19', 1600),
    (N'RM2', '2026-12-20', 1600),
    (N'RM2', '2026-12-21', 1600),
    (N'RM2', '2026-12-22', 1600),
    (N'RM2', '2026-12-23', 0),
    (N'RM2', '2026-12-24', 1600),
    (N'RM2', '2026-12-25', 1600),
    (N'RM2', '2026-12-26', 1600),
    (N'RM2', '2026-12-27', 1600),
    (N'RM2', '2026-12-28', 1600),
    (N'RM2', '2026-12-29', 1600),
    (N'RM2', '2026-12-30', 0),
    (N'RM2', '2026-12-31', 1600),
    (N'RM2', '2027-01-01', 1600),
    (N'RM2', '2027-01-02', 1600),
    (N'RM2', '2027-01-03', 1600),
    (N'RM2', '2027-01-04', 1600),
    (N'RM2', '2027-01-05', 1600),
    (N'RM2', '2027-01-06', 130)
    ) v(Plant, PlanDate, PlanMT);

    INSERT dbo.PlanCampaignItem (CampaignID, Plant, ItemName, Profile, Size, PlanMT, ManualActualMT, SortOrder)
    SELECT @C, v.Plant, v.ItemName, v.Profile, v.Size, v.PlanMT, v.ActualMT, v.SortOrder FROM (VALUES
    (N'SMP', N'AISI 1008', NULL, NULL, 31080, 831.536, 1),
    (N'SMP', N'ASTM A615 Gr60', NULL, NULL, 15020, 5863.142, 2),
    (N'SMP', N'ASTM A615 Gr80', NULL, NULL, 1540, 550.069, 3),
    (N'SMP', N'AISI 1012', NULL, NULL, 560, 158.175, 4),
    (N'SMP', N'AISI 1006', NULL, NULL, 2100, 2183.771, 5),
    (N'SMP', N'BS4449', NULL, NULL, 700, 663.948, 6),
    (N'RM1', N'R 12', N'RB', N'12', 3960, NULL, 7),
    (N'RM1', N'R 16', N'RB', N'16', 3930, NULL, 8),
    (N'RM1', N'R 14', N'RB', N'14', 2940, NULL, 9),
    (N'RM1', N'R 10', N'RB', N'10', 1500, NULL, 10),
    (N'RM1', N'R 25', N'RB', N'25', 1290, NULL, 11),
    (N'RM1', N'R 32', N'RB', N'32', 1250, NULL, 12),
    (N'RM1', N'R 20', N'RB', N'20', 1800, NULL, 13),
    (N'RM2', N'WR 11', N'WR', N'11', 12450, NULL, 14),
    (N'RM2', N'WR 9', N'WR', N'9', 7500, NULL, 15),
    (N'RM2', N'WR 8', N'WR', N'8', 5000, NULL, 16),
    (N'RM2', N'WR 10', N'WR', N'10', 4500, NULL, 17),
    (N'RM2', N'WR 6.5', N'WR', N'6.5', 2020, NULL, 18),
    (N'RM2', N'WR 5.5', N'WR', N'5.5', 1510, NULL, 19),
    (N'RM2', N'WR 7', N'WR', N'7', 930, NULL, 20),
    (N'RM2', N'RIC 12', N'RC', N'12', 140, NULL, 21),
    (N'RM2', N'RIC 16', N'RC', N'16', 140, NULL, 22),
    (N'RM2', N'RIC 8', N'RC', N'8', 140, NULL, 23)
    ) v(Plant, ItemName, Profile, Size, PlanMT, ActualMT, SortOrder);
END;

IF NOT EXISTS (SELECT 1 FROM dbo.RawMatPlanYear WHERE PlanYear = 2027)
    INSERT dbo.RawMatPlanYear (PlanYear, SelectedQuarter, DriPct, HbiPct, ScrapPct, MetallicYieldPct, DailyUseBasisDays, PreparedBy)
    VALUES (2027, 1, 90, 0, 10, 87, 365, N'Mohammed Althamash');

INSERT dbo.RawMatPlanMonth (PlanYear, PlanMonth, ProductionMT, ProductionDays)
SELECT 2027, v.M, v.MT, v.D FROM (VALUES
    (1, 50000, 26), (2, 40000, 24), (3, 0, 27), (4, 0, 26), (5, 0, 27), (6, 0, 26), (7, 0, 27), (8, 0, 27), (9, 0, 26), (10, 0, 27), (11, 0, 26), (12, 0, 27)
) v(M, MT, D)
WHERE NOT EXISTS (SELECT 1 FROM dbo.RawMatPlanMonth x WHERE x.PlanYear = 2027 AND x.PlanMonth = v.M);

IF NOT EXISTS (SELECT 1 FROM dbo.RawMatMaterial)
    INSERT dbo.RawMatMaterial (ItemCode, Material, MaterialGroup, UOM, SpecificUse, StockQty, StockDate, OnOrderQty, ReorderCoverDays, MetallicKind, UseLiveStock, ActualColumn, SortOrder)
    VALUES
    (N'4500000046', N'DRI', N'Metallics', N'MT', NULL, 29238.01, '2026-12-14', 0, 59, N'DRI', 1, N'DRI_HBI', 1),
    (N'4500000008', N'HBI', N'Metallics', N'MT', NULL, 200.03, '2026-12-14', 0, 0, N'HBI', 1, NULL, 2),
    (N'4500000038', N'Pig Iron', N'Metallics', N'MT', 0, 60.0, '2026-12-14', 0, 0, NULL, 0, NULL, 3),
    (N'4500000035', N'Scrap', N'Metallics', N'MT', NULL, 4436.53, '2026-12-14', 0, 29, N'SCRAP', 1, N'ScrapCharge', 4),
    (N'4700000344', N'Dololime (3-12 mm)', N'Fluxes', N'MT', 3.0, 28.38, '2026-12-14', 0, 29, NULL, 0, NULL, 5),
    (N'4700000028', N'Dololime (8-50 mm)', N'Fluxes', N'MT', 40.0, 180.0, '2026-12-14', 0, 29, NULL, 0, N'DoloLime', 6),
    (N'4700000022', N'Fluorspar (CaF2)', N'Fluxes', N'MT', 0.5, 79.1, '2026-12-14', 0, 74, NULL, 0, N'Flourspar', 7),
    (N'4700000030', N'Lime (3-12 mm)', N'Fluxes', N'MT', 10.0, 33.65, '2026-12-14', 0, 29, NULL, 0, N'LFLime', 8),
    (N'4700000031', N'Lime (5-50 mm)', N'Fluxes', N'MT', 40.0, 443.56, '2026-12-14', 0, 29, NULL, 0, N'Lime', 9),
    (N'4700000002', N'Fe-Mn HC', N'Ferro Alloys', N'MT', 0.5, 95.33, '2026-12-14', 0, 90, NULL, 0, NULL, 10),
    (N'4700000003', N'Fe-Si 75%', N'Ferro Alloys', N'MT', 2.0, 325.3, '2026-12-14', 0, 90, NULL, 0, N'FeSi', 11),
    (N'4700000001', N'Fe-Si-Mn', N'Ferro Alloys', N'MT', 11.0, 1267.39, '2026-12-14', 0, 90, NULL, 0, N'SiMn', 12),
    (N'4700000293', N'Fe-Vn', N'Ferro Alloys', N'KG', 0.01, 8770.0, '2026-12-14', 0, 90, NULL, 0, NULL, 13),
    (N'4700000008', N'Calcined Carbon', N'Carbons', N'MT', 21.0, 398.79, '2026-12-14', 1200, 66, NULL, 0, N'CalcinedCarbon', 14),
    (N'4700000007', N'Charge Coal', N'Carbons', N'MT', 12.0, 809.99, '2026-12-14', 0, 66, NULL, 0, N'ChargeCoal', 15),
    (N'4700000032', N'Recarburizer BB', N'Carbons', N'MT', 1.0, 300.77, '2026-12-14', 0, 66, NULL, 0, NULL, 16),
    (N'4700000006', N'Graphite Electrodes for EAF', N'Electrodes', N'MT', 2.0, 571.28, '2026-12-14', 0, 135, NULL, 0, N'EAFElectrode', 17),
    (N'4700000005', N'Graphite Electrodes for LF', N'Electrodes', N'MT', 0.7, 120.34, '2026-12-14', 0, 135, NULL, 0, N'LRFElectrode', 18),
    (N'4700000281', N'Slag Door Electrode', N'Electrodes', N'MT', 0.02, 20.71, '2026-12-14', 0, 136, NULL, 0, NULL, 19),
    (N'4700000339', N'Aluminum Lump', N'Deoxidisers', N'MT', 0.8, 41.62, '2026-12-14', 0, 66, NULL, 0, NULL, 20),
    (N'4700000009', N'Aluminum Sticks', N'Deoxidisers', N'MT', 0.25, 13.69, '2026-12-14', 12.88, 66, NULL, 0, NULL, 21),
    (N'4700000012', N'Aluminum Wire', N'Deoxidisers', N'MT', 0.03, 34.68, '2026-12-14', 0, 66, NULL, 0, NULL, 22),
    (N'4700000282', N'CaSi wire', N'Deoxidisers', N'MT', 0.8, 78.27, '2026-12-14', 0, 81, NULL, 0, NULL, 23),
    (N'4700000004', N'Rice Husk', N'Deoxidisers', N'MT', 0.2, 46.93, '2026-12-14', 0, 66, NULL, 0, N'RiceHusk', 24),
    (N'5600003574', N'Tundish Cover Powder', N'Deoxidisers', N'KG', 0.02, 18000.0, '2026-12-14', 0, 66, NULL, 0, NULL, 25);

IF NOT EXISTS (SELECT 1 FROM dbo.CommercialMonthly WHERE PeriodYear = 2026 AND PeriodMonth = 11)
    INSERT dbo.CommercialMonthly (PeriodYear, PeriodMonth, OrdersLcRebar, OrdersLcWireRod, OrdersCashRebar, OrdersCashWireRod,
                                  PlanLcRebar, PlanLcWireRod, PlanCashRebar, PlanCashWireRod, CollectionCash, CollectionSteefco, CollectionLc, UpdatedBy, UpdatedDate)
    VALUES (2026, 11, 70598, 15448, 0, 9287, 10000, 6000, 0, 11000, 16589132, 3200000, NULL, N'Setup', GETDATE());

COMMIT TRANSACTION;

SELECT (SELECT COUNT(*) FROM dbo.PlanCampaign) AS Campaigns,
       (SELECT COUNT(*) FROM dbo.PlanCampaignDaily) AS DailyPlanRows,
       (SELECT COUNT(*) FROM dbo.PlanCampaignItem) AS PlanItems,
       (SELECT COUNT(*) FROM dbo.RawMatMaterial) AS Materials,
       (SELECT COUNT(*) FROM dbo.RawMatPlanMonth) AS PlanMonths,
       (SELECT COUNT(*) FROM dbo.CommercialMonthly) AS CommercialMonths;
