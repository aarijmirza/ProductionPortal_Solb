

ALTER PROCEDURE dbo.sp_QC_SaveInspectionRM
(
    @ID INT = 0,
    @BilletBoardingID INT = NULL,
    @MTCID INT = NULL,

    @Site NVARCHAR(20) = NULL,
    @ProductionDate DATE = NULL,
    @ProductionShift NVARCHAR(50) = NULL,

    @HeatNo NVARCHAR(50) = NULL,
    @Specification NVARCHAR(200) = NULL,
    @SteelGrade NVARCHAR(100) = NULL,

    @BarSize DECIMAL(18,4) = NULL,
    @Length DECIMAL(18,4) = NULL,
    @WeightPerBundle DECIMAL(18,4) = NULL,
    @NominalWeight DECIMAL(18,5) = NULL,
    @CrossSectionArea DECIMAL(18,5) = NULL,

    @NoOfBarsPerBundle INT = NULL,
    @NoOfBundles INT = NULL,

    @BendTestObserved BIT = 0,
    @IsWireRodOrCoil BIT = 0,
    @ProductType NVARCHAR(50) = NULL,

    @YieldStrength DECIMAL(18,4) = NULL,
    @TensileStrength DECIMAL(18,4) = NULL,
    @TensileYieldRatio DECIMAL(18,6) = NULL,
    @Elongation DECIMAL(18,4) = NULL,
    @GaugeLength DECIMAL(18,4) = NULL,

    @C DECIMAL(18,5) = NULL,
    @Si DECIMAL(18,5) = NULL,
    @Mn DECIMAL(18,5) = NULL,
    @P DECIMAL(18,5) = NULL,
    @S DECIMAL(18,5) = NULL,
    @Cu DECIMAL(18,5) = NULL,
    @Ni DECIMAL(18,5) = NULL,
    @Cr DECIMAL(18,5) = NULL,
    @Mo DECIMAL(18,5) = NULL,
    @V DECIMAL(18,5) = NULL,
    @B DECIMAL(18,5) = NULL,
    @N DECIMAL(18,5) = NULL,
    @Ceq DECIMAL(18,5) = NULL,

    @StatusID INT = 1,
    @CreatedBy NVARCHAR(100) = NULL,
    @CreatedDate DATETIME = NULL,

    /*
       Optional for old repository versions.
       New repository can omit this parameter.
    */
    @Result INT = NULL OUTPUT
)
AS
BEGIN
    SET NOCOUNT ON
    SET XACT_ABORT ON

    DECLARE @SavedID INT
    SET @SavedID = 0

    SET @HeatNo =
        NULLIF(
            LTRIM(
                RTRIM(
                    ISNULL(
                        @HeatNo,
                        N''
                    )
                )
            ),
            N''
        )

    SET @ProductType =
        NULLIF(
            LTRIM(
                RTRIM(
                    ISNULL(
                        @ProductType,
                        N''
                    )
                )
            ),
            N''
        )

    /*
       Keep ProductType selected by user.
       Do NOT clear it merely because checkbox is false.
       MTC generation can use this saved value.
    */


    /* --------------------------------------------------------
       UPDATE existing record
       -------------------------------------------------------- */

    IF ISNULL(@ID, 0) > 0
    BEGIN
        UPDATE dbo.QCInspectionRM
        SET
            BilletBoardingID = @BilletBoardingID,
            MTCID = CASE
                        WHEN ISNULL(@MTCID,0) > 0
                            THEN @MTCID
                        ELSE ID
                    END,

            Site = @Site,
            ProductionDate = @ProductionDate,
            ProductionShift = @ProductionShift,

            HeatNo = @HeatNo,
            Specification = @Specification,
            SteelGrade = @SteelGrade,

            BarSize = @BarSize,
            [Length] = @Length,
            WeightPerBundle = @WeightPerBundle,
            NominalWeight = @NominalWeight,
            CrossSectionArea = @CrossSectionArea,

            NoOfBarsPerBundle = @NoOfBarsPerBundle,
            NoOfBundles = @NoOfBundles,

            BendTestObserved =
                ISNULL(
                    @BendTestObserved,
                    0
                ),

            IsWireRodOrCoil =
                ISNULL(
                    @IsWireRodOrCoil,
                    0
                ),

            ProductType = @ProductType,

            YieldStrength = @YieldStrength,
            TensileStrength = @TensileStrength,
            TensileYieldRatio = @TensileYieldRatio,
            Elongation = @Elongation,
            GaugeLength = @GaugeLength,

            C = @C,
            Si = @Si,
            Mn = @Mn,
            P = @P,
            S = @S,
            Cu = @Cu,
            Ni = @Ni,
            Cr = @Cr,
            Mo = @Mo,
            V = @V,
            B = @B,
            N = @N,
            Ceq = @Ceq,

            StatusID =
                ISNULL(
                    @StatusID,
                    StatusID
                ),

            UpdatedBy = @CreatedBy,
            UpdatedDate = GETDATE()

        WHERE ID = @ID
          AND ISNULL(StatusID, 1) <> 3
          AND UPPER(LTRIM(RTRIM(HeatNo))) = UPPER(@HeatNo)
          AND (NULLIF(LTRIM(RTRIM(Site)), N'') IS NULL
               OR UPPER(LTRIM(RTRIM(Site))) = UPPER(LTRIM(RTRIM(@Site))))

        IF @@ROWCOUNT = 0
        BEGIN
            RAISERROR(N'The inspection record belongs to a different heat or plant. Select the heat again before saving.', 16, 1)
            RETURN
        END

        SET @SavedID = @ID
    END
    ELSE
    BEGIN

        /* ----------------------------------------------------
           INSERT new record
           ---------------------------------------------------- */

        INSERT INTO dbo.QCInspectionRM
        (
            BilletBoardingID,
            MTCID,

            Site,
            ProductionDate,
            ProductionShift,

            HeatNo,
            Specification,
            SteelGrade,

            BarSize,
            [Length],
            WeightPerBundle,
            NominalWeight,
            CrossSectionArea,

            NoOfBarsPerBundle,
            NoOfBundles,

            BendTestObserved,
            IsWireRodOrCoil,
            ProductType,

            YieldStrength,
            TensileStrength,
            TensileYieldRatio,
            Elongation,
            GaugeLength,

            C,
            Si,
            Mn,
            P,
            S,
            Cu,
            Ni,
            Cr,
            Mo,
            V,
            B,
            N,
            Ceq,

            StatusID,
            CreatedBy,
            CreatedDate
        )
        VALUES
        (
            @BilletBoardingID,
            NULL,

            @Site,
            @ProductionDate,
            @ProductionShift,

            @HeatNo,
            @Specification,
            @SteelGrade,

            @BarSize,
            @Length,
            @WeightPerBundle,
            @NominalWeight,
            @CrossSectionArea,

            @NoOfBarsPerBundle,
            @NoOfBundles,

            ISNULL(
                @BendTestObserved,
                0
            ),

            ISNULL(
                @IsWireRodOrCoil,
                0
            ),

            @ProductType,

            @YieldStrength,
            @TensileStrength,
            @TensileYieldRatio,
            @Elongation,
            @GaugeLength,

            @C,
            @Si,
            @Mn,
            @P,
            @S,
            @Cu,
            @Ni,
            @Cr,
            @Mo,
            @V,
            @B,
            @N,
            @Ceq,

            ISNULL(
                @StatusID,
                1
            ),

            @CreatedBy,

            ISNULL(
                @CreatedDate,
                GETDATE()
            )
        )

        SET @SavedID =
            CONVERT(
                INT,
                SCOPE_IDENTITY()
            )

        /*
           Keep MTCID self-linked for the current QC/MTC flow.
        */
        UPDATE dbo.QCInspectionRM
        SET MTCID = @SavedID
        WHERE ID = @SavedID
    END


    /* --------------------------------------------------------
       Support OLD OUTPUT-parameter repository
       -------------------------------------------------------- */
    SET @Result = @SavedID


    /* --------------------------------------------------------
       Support NEW DataTable repository
       -------------------------------------------------------- */
    SELECT
        @SavedID AS ID
END
