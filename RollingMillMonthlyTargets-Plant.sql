IF DB_NAME() <> N'Production_Solb'
BEGIN
    RAISERROR('Run this migration on Production_Solb.', 16, 1);
    RETURN;
END;

SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF COL_LENGTH('dbo.RollingMillTargets', 'Plant') IS NULL
    ALTER TABLE dbo.RollingMillTargets ADD Plant nvarchar(3) NULL;

IF OBJECT_ID('dbo.CK_RollingMillTargets_Plant', 'C') IS NULL
    EXEC(N'ALTER TABLE dbo.RollingMillTargets ADD CONSTRAINT CK_RollingMillTargets_Plant CHECK (Plant IN (N''RM1'', N''RM2''));');

EXEC(N'CREATE UNIQUE INDEX UX_RollingMillTargets_Period_Size_Profile ON dbo.RollingMillTargets ([Month], [Year], Size, Profile, Plant) WHERE StatusID = 1 WITH (DROP_EXISTING = ON);');

EXEC(N'ALTER PROCEDURE dbo.sp_InsertRollingMillTargets
(
    @Month NVARCHAR(20),
    @Year NVARCHAR(4),
    @Size NVARCHAR(50),
    @Profile NVARCHAR(50),

    @YeildPercentageRBTarget DECIMAL(18,2),
    @YeildPercentageWRTarget DECIMAL(18,2),
    @YeildPercentagePBTarget DECIMAL(18,2),
    @YeildPercentageRICTarget DECIMAL(18,2),

    @RRRPercentageTarget DECIMAL(18,2),
    @TonperhourTarget DECIMAL(18,2),
    @FuelOilTarget DECIMAL(18,2),
    @ElectricityTarget DECIMAL(18,2),
    @WaterTarget DECIMAL(18,2),
    @ProductionTarget DECIMAL(18,2),

    @GuidePassTarget DECIMAL(18,2),
    @RollShopTarget DECIMAL(18,2),
    @ElectricalTarget DECIMAL(18,2),
    @MechanicalTarget DECIMAL(18,2),
    @CraneTarget DECIMAL(18,2),
    @DispatchTarget DECIMAL(18,2),
    @QualityTarget DECIMAL(18,2),
    @UtilityTarget DECIMAL(18,2),
    @OthersTarget DECIMAL(18,2),
    @SizeChangeTarget DECIMAL(18,2),
    @DownDayTarget DECIMAL(18,2),
    @PowerFailureTarget DECIMAL(18,2),
    @NoBilletTarget DECIMAL(18,2),
    @AnnualShutdownTarget DECIMAL(18,2),

    @CreatedBy NVARCHAR(100),
    @Plant NVARCHAR(3) = NULL
)
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.RollingMillTargets
        WHERE [Month] = @Month
          AND [Year] = @Year
          AND ISNULL(Size, '''') = ISNULL(@Size, '''')
          AND ISNULL(Profile, '''') = ISNULL(@Profile, '''')
          AND (Plant = @Plant OR (Plant IS NULL AND @Plant IS NULL))
          AND StatusID = 1
    )
    BEGIN
        RAISERROR(
            ''Target already exists for selected plant, month, year, size and profile.'',
            16,
            1
        );

        RETURN;
    END;

    INSERT INTO dbo.RollingMillTargets
    (
        Plant,
        [Month],
        [Year],
        Size,
        Profile,

        YeildPercentageRBTarget,
        YeildPercentageWRTarget,
        YeildPercentagePBTarget,
        YeildPercentageRICTarget,

        RRRPercentageTarget,
        TonperhourTarget,
        FuelOilTarget,
        ElectricityTarget,
        WaterTarget,
        ProductionTarget,

        GuidePassTarget,
        RollShopTarget,
        ElectricalTarget,
        MechanicalTarget,
        CraneTarget,
        DispatchTarget,
        QualityTarget,
        UtilityTarget,
        OthersTarget,
        SizeChangeTarget,
        DownDayTarget,
        PowerFailureTarget,
        NoBilletTarget,
        AnnualShutdownTarget,

        StatusID,
        CreatedBy,
        CreatedDate
    )
    VALUES
    (
        @Plant,
        @Month,
        @Year,
        @Size,
        @Profile,

        @YeildPercentageRBTarget,
        @YeildPercentageWRTarget,
        @YeildPercentagePBTarget,
        @YeildPercentageRICTarget,

        @RRRPercentageTarget,
        @TonperhourTarget,
        @FuelOilTarget,
        @ElectricityTarget,
        @WaterTarget,
        @ProductionTarget,

        @GuidePassTarget,
        @RollShopTarget,
        @ElectricalTarget,
        @MechanicalTarget,
        @CraneTarget,
        @DispatchTarget,
        @QualityTarget,
        @UtilityTarget,
        @OthersTarget,
        @SizeChangeTarget,
        @DownDayTarget,
        @PowerFailureTarget,
        @NoBilletTarget,
        @AnnualShutdownTarget,

        1,
        @CreatedBy,
        GETDATE()
    );

    SELECT CAST(SCOPE_IDENTITY() AS INT) AS ID;
END;
');

EXEC(N'ALTER PROCEDURE dbo.sp_UpdateRollingMillTargets
(
    @ID INT,

    @Month NVARCHAR(20),
    @Year NVARCHAR(4),
    @Size NVARCHAR(50),
    @Profile NVARCHAR(50),

    @YeildPercentageRBTarget DECIMAL(18,2),
    @YeildPercentageWRTarget DECIMAL(18,2),
    @YeildPercentagePBTarget DECIMAL(18,2),
    @YeildPercentageRICTarget DECIMAL(18,2),

    @RRRPercentageTarget DECIMAL(18,2),
    @TonperhourTarget DECIMAL(18,2),
    @FuelOilTarget DECIMAL(18,2),
    @ElectricityTarget DECIMAL(18,2),
    @WaterTarget DECIMAL(18,2),
    @ProductionTarget DECIMAL(18,2),

    @GuidePassTarget DECIMAL(18,2),
    @RollShopTarget DECIMAL(18,2),
    @ElectricalTarget DECIMAL(18,2),
    @MechanicalTarget DECIMAL(18,2),
    @CraneTarget DECIMAL(18,2),
    @DispatchTarget DECIMAL(18,2),
    @QualityTarget DECIMAL(18,2),
    @UtilityTarget DECIMAL(18,2),
    @OthersTarget DECIMAL(18,2),
    @SizeChangeTarget DECIMAL(18,2),
    @DownDayTarget DECIMAL(18,2),
    @PowerFailureTarget DECIMAL(18,2),
    @NoBilletTarget DECIMAL(18,2),
    @AnnualShutdownTarget DECIMAL(18,2),
    @Plant NVARCHAR(3) = NULL
)
AS
BEGIN
    SET NOCOUNT OFF;

    IF @Plant IS NULL SELECT @Plant = Plant FROM dbo.RollingMillTargets WHERE ID = @ID;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.RollingMillTargets
        WHERE [Month] = @Month
          AND [Year] = @Year
          AND ISNULL(Size, '''') = ISNULL(@Size, '''')
          AND ISNULL(Profile, '''') = ISNULL(@Profile, '''')
          AND ID <> @ID
          AND (Plant = @Plant OR (Plant IS NULL AND @Plant IS NULL))
          AND StatusID = 1
    )
    BEGIN
        RAISERROR(
            ''Target already exists for selected plant, month, year, size and profile.'',
            16,
            1
        );

        RETURN;
    END;

    UPDATE dbo.RollingMillTargets
    SET
        Plant = @Plant,
        [Month] = @Month,
        [Year] = @Year,
        Size = @Size,
        Profile = @Profile,

        YeildPercentageRBTarget = @YeildPercentageRBTarget,
        YeildPercentageWRTarget = @YeildPercentageWRTarget,
        YeildPercentagePBTarget = @YeildPercentagePBTarget,
        YeildPercentageRICTarget = @YeildPercentageRICTarget,

        RRRPercentageTarget = @RRRPercentageTarget,
        TonperhourTarget = @TonperhourTarget,
        FuelOilTarget = @FuelOilTarget,
        ElectricityTarget = @ElectricityTarget,
        WaterTarget = @WaterTarget,
        ProductionTarget = @ProductionTarget,

        GuidePassTarget = @GuidePassTarget,
        RollShopTarget = @RollShopTarget,
        ElectricalTarget = @ElectricalTarget,
        MechanicalTarget = @MechanicalTarget,
        CraneTarget = @CraneTarget,
        DispatchTarget = @DispatchTarget,
        QualityTarget = @QualityTarget,
        UtilityTarget = @UtilityTarget,
        OthersTarget = @OthersTarget,
        SizeChangeTarget = @SizeChangeTarget,
        DownDayTarget = @DownDayTarget,
        PowerFailureTarget = @PowerFailureTarget,
        NoBilletTarget = @NoBilletTarget,
        AnnualShutdownTarget = @AnnualShutdownTarget

    WHERE ID = @ID
      AND StatusID = 1;
END;
');

EXEC(N'ALTER PROCEDURE [dbo].[sp_GetAllRollingMillTargets]
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        ID,
        Plant,
        [Month],
        [Year],
		[Size],
		[Profile],

        YeildPercentageRBTarget,
        YeildPercentageWRTarget,
        YeildPercentagePBTarget,
        YeildPercentageRICTarget,

        RRRPercentageTarget,
        TonperhourTarget,

        FuelOilTarget,
        ElectricityTarget,
        WaterTarget,
        ProductionTarget,

        GuidePassTarget,
        RollShopTarget,
        ElectricalTarget,
        MechanicalTarget,
        CraneTarget,
        DispatchTarget,
        QualityTarget,
        UtilityTarget,
        OthersTarget,
        SizeChangeTarget,
        DownDayTarget,
        PowerFailureTarget,
        NoBilletTarget,
        AnnualShutdownTarget,

        StatusID,
        CreatedBy,
        CreatedDate

    FROM dbo.RollingMillTargets
    WHERE StatusID = 1

    ORDER BY
        CAST([Year] AS INT) DESC,
        CASE [Month]
            WHEN ''January'' THEN 1
            WHEN ''February'' THEN 2
            WHEN ''March'' THEN 3
            WHEN ''April'' THEN 4
            WHEN ''May'' THEN 5
            WHEN ''June'' THEN 6
            WHEN ''July'' THEN 7
            WHEN ''August'' THEN 8
            WHEN ''September'' THEN 9
            WHEN ''October'' THEN 10
            WHEN ''November'' THEN 11
            WHEN ''December'' THEN 12
            ELSE 13
        END DESC;
END;
');

EXEC(N'ALTER PROCEDURE dbo.sp_GetRollingMillTargetByMonthYear
(
    @Month NVARCHAR(20),
    @Year NVARCHAR(4),
    @Plant NVARCHAR(3) = NULL
)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP 1
        ID,
        Plant,
        [Month],
        [Year],
        Size,
        Profile,

        YeildPercentageRBTarget,
        YeildPercentageWRTarget,
        YeildPercentagePBTarget,
        YeildPercentageRICTarget,

        RRRPercentageTarget,
        TonperhourTarget,
        FuelOilTarget,
        ElectricityTarget,
        WaterTarget,
        ProductionTarget,

        GuidePassTarget,
        RollShopTarget,
        ElectricalTarget,
        MechanicalTarget,
        CraneTarget,
        DispatchTarget,
        QualityTarget,
        UtilityTarget,
        OthersTarget,
        SizeChangeTarget,
        DownDayTarget,
        PowerFailureTarget,
        NoBilletTarget,
        AnnualShutdownTarget,

        StatusID,
        CreatedBy,
        CreatedDate
    FROM dbo.RollingMillTargets
    WHERE [Month] = @Month
      AND [Year] = @Year
      AND StatusID = 1
      AND (Plant = @Plant OR Plant IS NULL)
    ORDER BY CASE WHEN Plant = @Plant THEN 0 ELSE 1 END, ID DESC;
END;
');

COMMIT TRANSACTION;
