SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF COL_LENGTH(N'dbo.SupplyChainDaily', N'BilletDispatch') IS NULL ALTER TABLE dbo.SupplyChainDaily ADD BilletDispatch decimal(18,3) NULL;
IF COL_LENGTH(N'dbo.SupplyChainDaily', N'PlainBarDispatch') IS NULL ALTER TABLE dbo.SupplyChainDaily ADD PlainBarDispatch decimal(18,3) NULL;
IF COL_LENGTH(N'dbo.SupplyChainDaily', N'RebarInCoilDispatch') IS NULL ALTER TABLE dbo.SupplyChainDaily ADD RebarInCoilDispatch decimal(18,3) NULL;
IF COL_LENGTH(N'dbo.SupplyChainDaily', N'PlainBarStock') IS NULL ALTER TABLE dbo.SupplyChainDaily ADD PlainBarStock decimal(18,3) NULL;
EXEC(N'ALTER PROCEDURE [dbo].[sp_SaveSupplyChainDaily]
    @ID INT = 0,
    @ReportDate DATETIME = NULL,

    @Scrap DECIMAL(18,3) = NULL,
    @DRI DECIMAL(18,3) = NULL,
    @HBI DECIMAL(18,3) = NULL,

    @Billet DECIMAL(18,3) = NULL,
    @Rebar DECIMAL(18,3) = NULL,
    @WireRodCoil DECIMAL(18,3) = NULL,
    @RebarInCoil DECIMAL(18,3) = NULL,
    @EpoxyRebar DECIMAL(18,3) = NULL,
    @ShortBar DECIMAL(18,3) = NULL,

    @DailyDispatch DECIMAL(18,3) = NULL,
    @DailyDispatchTarget DECIMAL(18,3) = NULL,
    @DailyTruck INT = NULL,
    @DailyTruckTarget INT = NULL,

    @WTDDispatch DECIMAL(18,3) = NULL,
    @WTDDispatchTarget DECIMAL(18,3) = NULL,
    @WTDTruck DECIMAL(18,3) = NULL,
    @WTDTruckTarget DECIMAL(18,3) = NULL,

    @MTDDispatch DECIMAL(18,3) = NULL,
    @MTDDispatchTarget DECIMAL(18,3) = NULL,
    @MTDTruck DECIMAL(18,3) = NULL,
    @MTDTruckTarget DECIMAL(18,3) = NULL,

    @RawMaterialsReceived DECIMAL(18,3) = NULL,
    @SubRawMaterialsReceived DECIMAL(18,3) = NULL,
    @RefractoryMaterialsReceived DECIMAL(18,3) = NULL,
    @FuelOilReceived DECIMAL(18,3) = NULL,
    @OtherReceived DECIMAL(18,3) = NULL,

    @MillScale DECIMAL(18,3) = NULL,
    @Slag DECIMAL(18,3) = NULL,
    @Dust DECIMAL(18,3) = NULL,
    @Sludge DECIMAL(18,3) = NULL,

    @StatusID INT = NULL,
    @CreatedBy NVARCHAR(50) = NULL,
    @CreatedDate DATETIME = NULL,
    @UpdatedBy NVARCHAR(50) = NULL,
    @UpdatedDate DATETIME = NULL,

    @Result INT OUTPUT,
    @RebarDispatch DECIMAL(18,3) = NULL,
    @WireRodDispatch DECIMAL(18,3) = NULL,
    @BilletDispatch DECIMAL(18,3) = NULL,
    @PlainBarDispatch DECIMAL(18,3) = NULL,
    @RebarInCoilDispatch DECIMAL(18,3) = NULL,
    @PlainBarStock DECIMAL(18,3) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SET @Result = 0;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.SupplyChainDaily
        WHERE ID = @ID
          AND @ID > 0
    )
    BEGIN
        UPDATE dbo.SupplyChainDaily
        SET
            ReportDate = @ReportDate,

            Scrap = @Scrap,
            DRI = @DRI,
            HBI = @HBI,

            Billet = @Billet,
            Rebar = @Rebar,
            WireRodCoil = @WireRodCoil,
            RebarInCoil = @RebarInCoil,
            EpoxyRebar = @EpoxyRebar,
            ShortBar = @ShortBar,

            RebarDispatch = COALESCE(@RebarDispatch, RebarDispatch),
            WireRodDispatch = COALESCE(@WireRodDispatch, WireRodDispatch),
            BilletDispatch = COALESCE(@BilletDispatch, BilletDispatch),
            PlainBarDispatch = COALESCE(@PlainBarDispatch, PlainBarDispatch),
            RebarInCoilDispatch = COALESCE(@RebarInCoilDispatch, RebarInCoilDispatch),
            PlainBarStock = COALESCE(@PlainBarStock, PlainBarStock),
            DailyDispatch = @DailyDispatch,
            DailyDispatchTarget = @DailyDispatchTarget,
            DailyTruck = @DailyTruck,
            DailyTruckTarget = @DailyTruckTarget,

            WTDDispatch = @WTDDispatch,
            WTDDispatchTarget = @WTDDispatchTarget,
            WTDTruck = @WTDTruck,
            WTDTruckTarget = @WTDTruckTarget,

            MTDDispatch = @MTDDispatch,
            MTDDispatchTarget = @MTDDispatchTarget,
            MTDTruck = @MTDTruck,
            MTDTruckTarget = @MTDTruckTarget,

            RawMaterialsReceived = @RawMaterialsReceived,
            SubRawMaterialsReceived = @SubRawMaterialsReceived,
            RefractoryMaterialsReceived = @RefractoryMaterialsReceived,
            FuelOilReceived = @FuelOilReceived,
            OtherReceived = @OtherReceived,

            MillScale = @MillScale,
            Slag = @Slag,
            Dust = @Dust,
            Sludge = @Sludge,

            StatusID = ISNULL(@StatusID, StatusID),
            UpdatedBy = @UpdatedBy,
            UpdatedDate = ISNULL(@UpdatedDate, GETDATE())
        WHERE ID = @ID;

        SET @Result = @ID;

        RETURN;
    END;

    INSERT INTO dbo.SupplyChainDaily
    (
        ReportDate,
        Scrap,
        DRI,
        HBI,
        Billet,
        Rebar,
        WireRodCoil,
        RebarInCoil,
        EpoxyRebar,
        ShortBar,

        RebarDispatch,
        WireRodDispatch,
        BilletDispatch,
        PlainBarDispatch,
        RebarInCoilDispatch,
        PlainBarStock,
        DailyDispatch,
        DailyDispatchTarget,
        DailyTruck,
        DailyTruckTarget,

        WTDDispatch,
        WTDDispatchTarget,
        WTDTruck,
        WTDTruckTarget,

        MTDDispatch,
        MTDDispatchTarget,
        MTDTruck,
        MTDTruckTarget,

        RawMaterialsReceived,
        SubRawMaterialsReceived,
        RefractoryMaterialsReceived,
        FuelOilReceived,
        OtherReceived,

        MillScale,
        Slag,
        Dust,
        Sludge,

        StatusID,
        CreatedBy,
        CreatedDate
    )
    VALUES
    (
        @ReportDate,
        @Scrap,
        @DRI,
        @HBI,
        @Billet,
        @Rebar,
        @WireRodCoil,
        @RebarInCoil,
        @EpoxyRebar,
        @ShortBar,

        @RebarDispatch,
        @WireRodDispatch,
        @BilletDispatch,
        @PlainBarDispatch,
        @RebarInCoilDispatch,
        @PlainBarStock,
        @DailyDispatch,
        @DailyDispatchTarget,
        @DailyTruck,
        @DailyTruckTarget,

        @WTDDispatch,
        @WTDDispatchTarget,
        @WTDTruck,
        @WTDTruckTarget,

        @MTDDispatch,
        @MTDDispatchTarget,
        @MTDTruck,
        @MTDTruckTarget,

        @RawMaterialsReceived,
        @SubRawMaterialsReceived,
        @RefractoryMaterialsReceived,
        @FuelOilReceived,
        @OtherReceived,

        @MillScale,
        @Slag,
        @Dust,
        @Sludge,

        ISNULL(@StatusID, 1),
        @CreatedBy,
        ISNULL(@CreatedDate, GETDATE())
    );

    SET @Result =
        CAST(
            SCOPE_IDENTITY()
            AS INT
        );
END;');
COMMIT TRANSACTION;
