/* =====================================================================
   Steel Making - Edit work : STEP 2 (creates 3 NEW stored procedures)
   Database : Production_Solb

   What this script does
     - Creates 3 new procedures only:
         dbo.sp_UpdateElectricArcFurnace
         dbo.sp_UpdateLaddleFurnace
         dbo.sp_UpdateScrapyardBucket
     - Does NOT change, drop or replace any existing procedure.
     - Does NOT delete or modify any data when it is run.
       (Data is changed only later, when a user presses Save on an Edit form.)

   Safety rules built into the procedures
     - Only the active record (StatusID = 1) of the given HeatNo is updated.
     - HeatNo itself is never changed (LF / CCM depend on it).
     - CreatedBy / CreatedDate are kept; UpdatedBy / UpdatedDate are filled.
     - Every update runs inside a transaction; if more than one active row
       would be updated, nothing is saved and an error is raised.

   CCM: no script needed - dbo.sp_UpdateCCMHeatDetail already exists.
   SMP Delay: no script needed - edit updates dbo.SMPDelayDaywise directly.
   ===================================================================== */
USE Production_Solb;
GO

/* ---------------------------------------------------------------------
   Pre-check: stop if any of the new names already exist
   --------------------------------------------------------------------- */
IF OBJECT_ID('dbo.sp_UpdateElectricArcFurnace', 'P') IS NOT NULL
   OR OBJECT_ID('dbo.sp_UpdateLaddleFurnace', 'P') IS NOT NULL
   OR OBJECT_ID('dbo.sp_UpdateScrapyardBucket', 'P') IS NOT NULL
BEGIN
    RAISERROR('One of the new procedures already exists. Script stopped, nothing was changed.', 16, 1);
    SET NOEXEC ON;
END
GO

/* =====================================================================
   1) EAF - dbo.ElectricArcFurnace
   ===================================================================== */
CREATE PROCEDURE dbo.sp_UpdateElectricArcFurnace
(
    @HeatNo               VARCHAR(50),
    @Date                 DATETIME,
    @Group                VARCHAR(50),
    @Shift                VARCHAR(20),
    @Grade                VARCHAR(50),
    @NoofBaskets          DECIMAL(10,3),
    @Scrap                DECIMAL(10,3),
    @DRI                  DECIMAL(10,3),
    @OldHBIDRI            DECIMAL(10,3),
    @HBI                  DECIMAL(10,3),
    @PB                   DECIMAL(10,3),
    @Dumped               DECIMAL(10,3),
    @Lime                 DECIMAL(10,3),
    @Dololime             DECIMAL(10,3),
    @ChargeCoal           DECIMAL(10,3),
    @TotalChargeWeight    DECIMAL(10,3),
    @TotalTappingWeight   DECIMAL(10,3),
    @FeMn                 DECIMAL(10,3),
    @FeSi                 DECIMAL(10,3),
    @SiMn                 DECIMAL(10,3),
    @TotalAlloys          DECIMAL(10,3),
    @LPG                  DECIMAL(10,3),
    @Oxygen               DECIMAL(10,3),
    @InjCarbon            DECIMAL(10,3),
    @EnergyKWH            DECIMAL(10,3),
    @TaptoTap             DECIMAL(10,3),
    @TAT                  DECIMAL(10,3),
    @Carbon               DECIMAL(10,3),
    @FlourSpar            DECIMAL(10,3),
    @AluminumLamps        DECIMAL(10,3),
    @Lime312mm            DECIMAL(10,3),
    @Lime550mm            DECIMAL(10,3),
    @Coke                 DECIMAL(10,3),
    @Magnisia             DECIMAL(10,3),
    @Electrode            DECIMAL(10,3),
    @TotalTls             DECIMAL(10,3),
    @NetTls               DECIMAL(10,3),
    @HeatStart            TIME(7),
    @HeatStop             TIME(7),
    @Yeild                DECIMAL(10,3),
    @PowerOn              DECIMAL(10,3),
    @TappingC             DECIMAL(10,3),
    @TapTemp              DECIMAL(10,3),
    @UnscheduleDelay      DECIMAL(10,3),
    @EffectiveDelay       DECIMAL(10,3),
    @TotalDelay           DECIMAL(10,3),
    @Hearth               DECIMAL(10,3),
    @Wall                 DECIMAL(10,3),
    @Roof                 DECIMAL(10,3),
    @EBT                  DECIMAL(10,3),
    @Gunning              DECIMAL(10,3),
    @Fettling             DECIMAL(10,3),
    @LadleNo              VARCHAR(50),
    @LadleLife            DECIMAL(10,3),
    @SpecEnergy           DECIMAL(10,3),
    @SpecCarbon           DECIMAL(10,3),
    @SpecOxygen           DECIMAL(10,3),
    @UpdatedBy            NVARCHAR(50),
    @UpdatedDate          DATETIME
)
AS
BEGIN
    SET XACT_ABORT ON;

    IF @HeatNo IS NULL OR LTRIM(RTRIM(@HeatNo)) = ''
    BEGIN
        RAISERROR('HeatNo is required.', 16, 1);
        RETURN 0;
    END

    BEGIN TRAN;

    UPDATE dbo.ElectricArcFurnace
    SET [Date] = @Date, [Group] = @Group, Shift = @Shift, Grade = @Grade,
        NoofBaskets = @NoofBaskets, Scrap = @Scrap, DRI = @DRI, OldHBIDRI = @OldHBIDRI,
        HBI = @HBI, PB = @PB, Dumped = @Dumped,
        Lime = @Lime, Dololime = @Dololime, ChargeCoal = @ChargeCoal,
        TotalChargeWeight = @TotalChargeWeight, TotalTappingWeight = @TotalTappingWeight,
        FeMn = @FeMn, FeSi = @FeSi, SiMn = @SiMn, TotalAlloys = @TotalAlloys,
        LPG = @LPG, Oxygen = @Oxygen, InjCarbon = @InjCarbon, EnergyKWH = @EnergyKWH,
        TaptoTap = @TaptoTap, TAT = @TAT, Carbon = @Carbon,
        FlourSpar = @FlourSpar, AluminumLamps = @AluminumLamps,
        Lime312mm = @Lime312mm, Lime550mm = @Lime550mm, Coke = @Coke,
        Magnisia = @Magnisia, Electrode = @Electrode, TotalTls = @TotalTls, NetTls = @NetTls,
        HeatStart = @HeatStart, HeatStop = @HeatStop, Yeild = @Yeild, PowerOn = @PowerOn,
        TappingC = @TappingC, TapTemp = @TapTemp,
        UnscheduleDelay = @UnscheduleDelay, EffectiveDelay = @EffectiveDelay, TotalDelay = @TotalDelay,
        Hearth = @Hearth, Wall = @Wall, Roof = @Roof, EBT = @EBT,
        Gunning = @Gunning, Fettling = @Fettling,
        LadleNo = @LadleNo, LadleLife = @LadleLife,
        SpecEnergy = @SpecEnergy, SpecCarbon = @SpecCarbon, SpecOxygen = @SpecOxygen,
        UpdatedBy = @UpdatedBy, UpdatedDate = @UpdatedDate
    WHERE HeatNo = @HeatNo
      AND StatusID = 1;

    DECLARE @rows INT = @@ROWCOUNT;
    IF @rows > 1
    BEGIN
        ROLLBACK TRAN;
        RAISERROR('More than one active EAF record found for this HeatNo. Nothing was saved.', 16, 1);
        RETURN 0;
    END

    COMMIT TRAN;
    RETURN @rows;
END
GO

/* =====================================================================
   2) LF - dbo.LaddleFurnace
   ===================================================================== */
CREATE PROCEDURE dbo.sp_UpdateLaddleFurnace
    @HeatNo            NVARCHAR(50),
    @Date              DATETIME,
    @Grade             NVARCHAR(50),
    @RecarburizerSilo  DECIMAL(18,3) = NULL,
    @RecarburizerBags  DECIMAL(18,3) = NULL,
    @FeSi              DECIMAL(18,3) = NULL,
    @FeMn              DECIMAL(18,3) = NULL,
    @SiMn              DECIMAL(18,3) = NULL,
    @TotalAlloys       DECIMAL(18,3) = NULL,
    @Lime312mm         DECIMAL(18,3) = NULL,
    @Dololime          DECIMAL(18,3) = NULL,
    @MgO               DECIMAL(18,3) = NULL,
    @FlourSpar         DECIMAL(18,3) = NULL,
    @RiceHusk          DECIMAL(18,3) = NULL,
    @SynSlag           DECIMAL(18,3) = NULL,
    @CaSi              DECIMAL(18,3) = NULL,
    @CafeWire          DECIMAL(18,3) = NULL,
    @Cac2              DECIMAL(18,3) = NULL,
    @Electrode         DECIMAL(18,3) = NULL,
    @KWH               DECIMAL(18,3) = NULL,
    @Nitrogen          DECIMAL(18,3) = NULL,
    @Argon             DECIMAL(18,3) = NULL,
    @LMForCasting      DECIMAL(18,3) = NULL,
    @UpdatedBy         NVARCHAR(50),
    @UpdatedDate       DATETIME
AS
BEGIN
    SET XACT_ABORT ON;

    IF @HeatNo IS NULL OR LTRIM(RTRIM(@HeatNo)) = ''
    BEGIN
        RAISERROR('HeatNo is required.', 16, 1);
        RETURN 0;
    END

    BEGIN TRAN;

    UPDATE dbo.LaddleFurnace
    SET [Date] = @Date, Grade = @Grade,
        RecarburizerSilo = @RecarburizerSilo, RecarburizerBags = @RecarburizerBags,
        FeSi = @FeSi, FeMn = @FeMn, SiMn = @SiMn, TotalAlloys = @TotalAlloys,
        Lime312mm = @Lime312mm, Dololime = @Dololime, MgO = @MgO, FlourSpar = @FlourSpar,
        RiceHusk = @RiceHusk, SynSlag = @SynSlag,
        CaSi = @CaSi, CafeWire = @CafeWire, Cac2 = @Cac2,
        Electrode = @Electrode, KWH = @KWH, Nitrogen = @Nitrogen, Argon = @Argon,
        LMForCasting = @LMForCasting,
        UpdatedBy = @UpdatedBy, UpdatedDate = @UpdatedDate
    WHERE HeatNo = @HeatNo
      AND StatusID = 1;

    DECLARE @rows INT = @@ROWCOUNT;
    IF @rows > 1
    BEGIN
        ROLLBACK TRAN;
        RAISERROR('More than one active LF record found for this HeatNo. Nothing was saved.', 16, 1);
        RETURN 0;
    END

    COMMIT TRAN;
    RETURN @rows;
END
GO

/* =====================================================================
   3) Scrapyard - dbo.Scrapyard (one row per HeatNo + Bucket)
      - Active bucket row exists  -> it is updated.
      - Bucket not present yet     -> a new row is added (same as Add form).
      Buckets are never deleted by this procedure.
   ===================================================================== */
CREATE PROCEDURE dbo.sp_UpdateScrapyardBucket
    @HeatNo       NVARCHAR(50),
    @Bucket       NVARCHAR(50),
    @Date         DATE,
    @Time         TIME,
    @LightScrap   DECIMAL(18,2),
    @HMS          DECIMAL(18,2),
    @ReturnMetal  DECIMAL(18,2),
    @ReturnBar    DECIMAL(18,2),
    @MetalSkull   DECIMAL(18,2),
    @DRI          DECIMAL(18,2),
    @Coal         DECIMAL(18,2),
    @Lime         DECIMAL(18,2),
    @Dololime     DECIMAL(18,2),
    @UpdatedBy    NVARCHAR(50),
    @UpdatedDate  DATETIME
AS
BEGIN
    SET XACT_ABORT ON;

    IF @HeatNo IS NULL OR LTRIM(RTRIM(@HeatNo)) = ''
       OR @Bucket IS NULL OR LTRIM(RTRIM(@Bucket)) = ''
    BEGIN
        RAISERROR('HeatNo and Bucket are required.', 16, 1);
        RETURN 0;
    END

    BEGIN TRAN;

    UPDATE dbo.Scrapyard
    SET [Date] = @Date, [Time] = @Time,
        LightScrap = @LightScrap, HMS = @HMS, ReturnMetal = @ReturnMetal,
        ReturnBar = @ReturnBar, MetalSkull = @MetalSkull, DRI = @DRI,
        Coal = @Coal, Lime = @Lime, Dololime = @Dololime,
        UpdatedBy = @UpdatedBy, UpdatedDate = @UpdatedDate
    WHERE HeatNo = @HeatNo
      AND Bucket = @Bucket
      AND StatusID = 1;

    DECLARE @rows INT = @@ROWCOUNT;

    IF @rows > 1
    BEGIN
        ROLLBACK TRAN;
        RAISERROR('More than one active Scrapyard row found for this HeatNo and Bucket. Nothing was saved.', 16, 1);
        RETURN 0;
    END

    IF @rows = 0
    BEGIN
        INSERT INTO dbo.Scrapyard
            ([Date], [Time], HeatNo, Bucket, LightScrap, HMS, ReturnMetal,
             ReturnBar, MetalSkull, DRI, Coal, Lime, Dololime, StatusID,
             CreatedDate, CreatedBy)
        VALUES
            (@Date, @Time, @HeatNo, @Bucket, @LightScrap, @HMS, @ReturnMetal,
             @ReturnBar, @MetalSkull, @DRI, @Coal, @Lime, @Dololime, 1,
             @UpdatedDate, @UpdatedBy);
        SET @rows = @@ROWCOUNT;
    END

    COMMIT TRAN;
    RETURN @rows;
END
GO

SET NOEXEC OFF;
GO

/* ---------------------------------------------------------------------
   Check: the 3 procedures should now show as created
   --------------------------------------------------------------------- */
SELECT name, create_date
FROM sys.procedures
WHERE name IN ('sp_UpdateElectricArcFurnace', 'sp_UpdateLaddleFurnace', 'sp_UpdateScrapyardBucket')
ORDER BY name;
GO
