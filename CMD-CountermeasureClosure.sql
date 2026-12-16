SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF COL_LENGTH(N'dbo.DelayCounterMeasure', N'ClosedAt') IS NULL
    ALTER TABLE dbo.DelayCounterMeasure ADD ClosedAt datetime2(0) NULL;
IF OBJECT_ID(N'dbo.trg_DelayCounterMeasure_TrackClosedAt', N'TR') IS NULL
    EXEC(N'CREATE TRIGGER dbo.trg_DelayCounterMeasure_TrackClosedAt
           ON dbo.DelayCounterMeasure AFTER INSERT, UPDATE AS BEGIN SET NOCOUNT ON; END;');
EXEC(N'ALTER TRIGGER dbo.trg_DelayCounterMeasure_TrackClosedAt
ON dbo.DelayCounterMeasure
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT UPDATE(CounterMeasureStatus) RETURN;

    UPDATE target
    SET ClosedAt = CASE
        WHEN UPPER(LTRIM(RTRIM(newRow.CounterMeasureStatus))) = N''CLOSED'' THEN GETDATE()
        ELSE NULL END
    FROM dbo.DelayCounterMeasure target
    JOIN inserted newRow ON newRow.ID = target.ID
    LEFT JOIN deleted oldRow ON oldRow.ID = newRow.ID
    WHERE
        CASE WHEN UPPER(LTRIM(RTRIM(newRow.CounterMeasureStatus))) = N''CLOSED'' THEN 1 ELSE 0 END
        <>
        CASE WHEN UPPER(LTRIM(RTRIM(oldRow.CounterMeasureStatus))) = N''CLOSED'' THEN 1 ELSE 0 END;
END;');
EXEC(N'
/* PERFORMANCE OPTIMIZED VERSION
   - RM1/RM2 actual: BundlingSection.TheoriticalWeight
   - PlantDelay scan reduced to Selected/MTD range only
   - Temp-table indexes added
   - FailureAnalysis restricted to relevant MTD delays
   - CounterMeasure date filter made index-friendly
   Result-set order and column contract are unchanged.
*/

ALTER PROCEDURE [dbo].[sp_GetCMDPerformanceDashboard]
(
    @FromDate DATE = NULL,
    @ToDate   DATE = NULL
)
AS
BEGIN
    SET NOCOUNT ON;

    SET @FromDate =
        ISNULL(
            @FromDate,
            CAST(GETDATE() AS DATE)
        );

    SET @ToDate =
        ISNULL(
            @ToDate,
            @FromDate
        );

    IF @FromDate > @ToDate
    BEGIN
        DECLARE @SwapDate DATE;

        SET @SwapDate = @FromDate;
        SET @FromDate = @ToDate;
        SET @ToDate = @SwapDate;
    END;


    DECLARE @SelectedDays INT;
    DECLARE @PreviousPeriodFrom DATE;
    DECLARE @PreviousPeriodTo DATE;

    DECLARE @MTDStart DATE;
    DECLARE @PreviousMonthStart DATE;
    DECLARE @PreviousMonthEnd DATE;
    DECLARE @PreviousMTDEnd DATE;

    DECLARE @YTDStart DATE;
    DECLARE @PreviousYTDStart DATE;
    DECLARE @PreviousYTDEnd DATE;

    DECLARE @DataStart DATE;
    DECLARE @DelayDataStart DATE;
    DECLARE @ClosureDataStart DATE;
    DECLARE @ToDateExclusive DATETIME;

    SET @SelectedDays =
        DATEDIFF(DAY, @FromDate, @ToDate) + 1;

    SET @PreviousPeriodTo =
        DATEADD(DAY, -1, @FromDate);

    SET @PreviousPeriodFrom =
        DATEADD(DAY, -@SelectedDays, @FromDate);

    SET @MTDStart =
        DATEADD(
            MONTH,
            DATEDIFF(MONTH, 0, @ToDate),
            0
        );

    SET @PreviousMonthStart =
        DATEADD(MONTH, -1, @MTDStart);

    SET @PreviousMonthEnd =
        DATEADD(DAY, -1, @MTDStart);

    SET @PreviousMTDEnd =
        DATEADD(
            DAY,
            DATEDIFF(DAY, @MTDStart, @ToDate),
            @PreviousMonthStart
        );

    IF @PreviousMTDEnd > @PreviousMonthEnd
    BEGIN
        SET @PreviousMTDEnd = @PreviousMonthEnd;
    END;

    SET @YTDStart =
        DATEADD(
            YEAR,
            DATEDIFF(YEAR, 0, @ToDate),
            0
        );

    SET @PreviousYTDStart =
        DATEADD(YEAR, -1, @YTDStart);

    SET @PreviousYTDEnd =
        DATEADD(YEAR, -1, @ToDate);

    SET @DataStart = @PreviousPeriodFrom;

    IF @PreviousMonthStart < @DataStart
    BEGIN
        SET @DataStart = @PreviousMonthStart;
    END;

    IF @PreviousYTDStart < @DataStart
    BEGIN
        SET @DataStart = @PreviousYTDStart;
    END;

    IF @FromDate < @DataStart
    BEGIN
        SET @DataStart = @FromDate;
    END;

    /*
       IMPORTANT PERFORMANCE SPLIT
       ---------------------------
       @DataStart is intentionally wide because production comparison
       needs previous period / previous month / previous YTD data.

       Delay charts do NOT need previous-year delay rows.  Loading
       PlantDelay from @DataStart was the largest avoidable scan in the
       dashboard.  Only selected-period + MTD delay rows are required.
    */
    SET @DelayDataStart =
        CASE
            WHEN @FromDate < @MTDStart THEN @FromDate
            ELSE @MTDStart
        END;

    SET @ClosureDataStart =
        CASE
            WHEN @FromDate < @YTDStart THEN @FromDate
            ELSE @YTDStart
        END;

    SET @ToDateExclusive = DATEADD(DAY, 1, CAST(@ToDate AS DATETIME));


    /* ============================================================
       NORMALIZED PRODUCTION DATA
       ============================================================ */

    SELECT
        P.ProductionDate,
        P.Plant,
        SUM(P.ProductionTon) AS ProductionTon,
        SUM(P.FinishedReportTon) AS FinishedReportTon
    INTO #Production
    FROM
    (
        SELECT
            CAST(S.[Date] AS DATE) AS ProductionDate,
            N''SMP'' AS Plant,
            CAST(ISNULL(S.TotalCastedTon, 0) AS DECIMAL(18, 4)) AS ProductionTon,
            CAST(ISNULL(S.TotalCastedTon, 0) AS DECIMAL(18, 4)) AS FinishedReportTon
        FROM dbo.SMPDayWiseProduction S
        WHERE S.[Date] >= @DataStart
          AND S.[Date] < @ToDateExclusive
          AND ISNULL(S.StatusID, 1) = 1

        UNION ALL

        /*
           RM1 / RM2 ACTUAL FINISHED PRODUCTION
           Source: dbo.BundlingSection.TheoriticalWeight
        */
        SELECT
            CAST(B.[Date] AS DATE) AS ProductionDate,

            CASE
                WHEN NP.NormalizedPlant IN
                (
                    N''RM2'',
                    N''RM02'',
                    N''ROLLINGMILL2'',
                    N''ROLLINGMILL02'',
                    N''2'',
                    N''02''
                )
                  OR NP.NormalizedPlant LIKE N''%RM2%''
                  OR NP.NormalizedPlant LIKE N''%RM02%''
                  OR NP.NormalizedPlant LIKE N''%ROLLINGMILL2%''
                  OR NP.NormalizedPlant LIKE N''%ROLLINGMILL02%''
                    THEN N''RM2''

                WHEN NP.NormalizedPlant IN
                (
                    N''RM1'',
                    N''RM01'',
                    N''ROLLINGMILL1'',
                    N''ROLLINGMILL01'',
                    N''ROLLINGMILL'',
                    N''1'',
                    N''01''
                )
                  OR NP.NormalizedPlant LIKE N''%RM1%''
                  OR NP.NormalizedPlant LIKE N''%RM01%''
                  OR NP.NormalizedPlant LIKE N''%ROLLINGMILL1%''
                  OR NP.NormalizedPlant LIKE N''%ROLLINGMILL01%''
                    THEN N''RM1''

                ELSE N''''
            END AS Plant,

            CAST(ISNULL(B.TheoriticalWeight, 0) AS DECIMAL(18, 4)) AS ProductionTon,
            CASE WHEN NULLIF(LTRIM(RTRIM(B.HeatNo)), N'''') IS NOT NULL
                  AND EXISTS
                  (
                      SELECT 1
                      FROM dbo.BilletDischarging D
                      WHERE D.[Date] >= CAST(B.[Date] AS DATE)
                        AND D.[Date] < DATEADD(DAY, 1, CAST(B.[Date] AS DATE))
                        AND ISNULL(D.StatusID, 1) = 1
                        AND LTRIM(RTRIM(ISNULL(D.Plant, N''''))) = LTRIM(RTRIM(ISNULL(B.Plant, N'''')))
                        AND LTRIM(RTRIM(ISNULL(D.Shift, N''''))) = LTRIM(RTRIM(ISNULL(B.Shift, N'''')))
                        AND LTRIM(RTRIM(D.HeatNo)) = LTRIM(RTRIM(B.HeatNo))
                  )
                 THEN CONVERT(DECIMAL(18, 3), ISNULL(B.TheoriticalWeight, 0))
                 ELSE 0
            END AS FinishedReportTon
        FROM dbo.BundlingSection B
        CROSS APPLY
        (
            SELECT
                UPPER(
                    REPLACE(
                        REPLACE(
                            REPLACE(
                                REPLACE(
                                    REPLACE(
                                        LTRIM(RTRIM(ISNULL(B.Plant, N''''))),
                                        N'' '',
                                        N''''
                                    ),
                                    N''-'',
                                    N''''
                                ),
                                N''_'',
                                N''''
                            ),
                            N''/'',
                            N''''
                        ),
                        N''.'',
                        N''''
                    )
                ) AS NormalizedPlant
        ) NP
        WHERE B.[Date] >= @DataStart
          AND B.[Date] < @ToDateExclusive
          AND ISNULL(B.StatusID, 1) = 1
    ) P
    WHERE P.Plant IN (N''SMP'', N''RM1'', N''RM2'')
    GROUP BY
        P.ProductionDate,
        P.Plant;

    /* Small covering index reused by Selected / MTD / YTD calculations. */
    CREATE CLUSTERED INDEX IX_TMP_Production_DatePlant
        ON #Production (ProductionDate, Plant);


    DECLARE @SelectedSMP DECIMAL(18, 4);
    DECLARE @SelectedRM1 DECIMAL(18, 4);
    DECLARE @SelectedRM2 DECIMAL(18, 4);
    DECLARE @SelectedPreviousTotal DECIMAL(18, 4);
    DECLARE @SelectedCurrentTotal DECIMAL(18, 4);

    DECLARE @MTDSMP DECIMAL(18, 4);
    DECLARE @MTDRM1 DECIMAL(18, 4);
    DECLARE @MTDRM2 DECIMAL(18, 4);
    DECLARE @MTDPreviousTotal DECIMAL(18, 4);
    DECLARE @MTDCurrentTotal DECIMAL(18, 4);

    DECLARE @YTDSMP DECIMAL(18, 4);
    DECLARE @YTDRM1 DECIMAL(18, 4);
    DECLARE @YTDRM2 DECIMAL(18, 4);
    DECLARE @YTDPreviousTotal DECIMAL(18, 4);
    DECLARE @YTDCurrentTotal DECIMAL(18, 4);

    DECLARE @SelectedSMPPlan DECIMAL(18, 4);
    DECLARE @MTDSMPPlan DECIMAL(18, 4);
    DECLARE @YTDSMPPlan DECIMAL(18, 4);


    SELECT
        @SelectedSMP =
            ISNULL(
                SUM(
                    CASE
                        WHEN P.Plant = N''SMP''
                         AND P.ProductionDate BETWEEN @FromDate AND @ToDate
                            THEN P.ProductionTon
                        ELSE 0
                    END
                ),
                0
            ),

        @SelectedRM1 =
            ISNULL(
                SUM(
                    CASE
                        WHEN P.Plant = N''RM1''
                         AND P.ProductionDate BETWEEN @FromDate AND @ToDate
                            THEN P.ProductionTon
                        ELSE 0
                    END
                ),
                0
            ),

        @SelectedRM2 =
            ISNULL(
                SUM(
                    CASE
                        WHEN P.Plant = N''RM2''
                         AND P.ProductionDate BETWEEN @FromDate AND @ToDate
                            THEN P.ProductionTon
                        ELSE 0
                    END
                ),
                0
            ),

        @SelectedPreviousTotal =
            ISNULL(
                SUM(
                    CASE
                        WHEN P.ProductionDate
                                BETWEEN @PreviousPeriodFrom AND @PreviousPeriodTo
                            THEN P.ProductionTon
                        ELSE 0
                    END
                ),
                0
            ),

        @MTDSMP =
            ISNULL(
                SUM(
                    CASE
                        WHEN P.Plant = N''SMP''
                         AND P.ProductionDate BETWEEN @MTDStart AND @ToDate
                            THEN P.ProductionTon
                        ELSE 0
                    END
                ),
                0
            ),

        @MTDRM1 =
            ISNULL(
                SUM(
                    CASE
                        WHEN P.Plant = N''RM1''
                         AND P.ProductionDate BETWEEN @MTDStart AND @ToDate
                            THEN P.ProductionTon
                        ELSE 0
                    END
                ),
                0
            ),

        @MTDRM2 =
            ISNULL(
                SUM(
                    CASE
                        WHEN P.Plant = N''RM2''
                         AND P.ProductionDate BETWEEN @MTDStart AND @ToDate
                            THEN P.ProductionTon
                        ELSE 0
                    END
                ),
                0
            ),

        @MTDPreviousTotal =
            ISNULL(
                SUM(
                    CASE
                        WHEN P.ProductionDate
                                BETWEEN @PreviousMonthStart AND @PreviousMTDEnd
                            THEN P.ProductionTon
                        ELSE 0
                    END
                ),
                0
            ),

        @YTDSMP =
            ISNULL(
                SUM(
                    CASE
                        WHEN P.Plant = N''SMP''
                         AND P.ProductionDate BETWEEN @YTDStart AND @ToDate
                            THEN P.ProductionTon
                        ELSE 0
                    END
                ),
                0
            ),

        @YTDRM1 =
            ISNULL(
                SUM(
                    CASE
                        WHEN P.Plant = N''RM1''
                         AND P.ProductionDate BETWEEN @YTDStart AND @ToDate
                            THEN P.FinishedReportTon
                        ELSE 0
                    END
                ),
                0
            ),

        @YTDRM2 =
            ISNULL(
                SUM(
                    CASE
                        WHEN P.Plant = N''RM2''
                         AND P.ProductionDate BETWEEN @YTDStart AND @ToDate
                            THEN P.FinishedReportTon
                        ELSE 0
                    END
                ),
                0
            ),

        @YTDPreviousTotal =
            ISNULL(
                SUM(
                    CASE
                        WHEN P.ProductionDate
                                BETWEEN @PreviousYTDStart AND @PreviousYTDEnd
                            THEN P.ProductionTon
                        ELSE 0
                    END
                ),
                0
            )
    FROM #Production P;


    /*
       SMP production plans for the same three reporting periods.
       The result keeps the existing ComparisonPercentage column name
       so the current repository/model mapping continues to work.
       The View treats this value as SMP Plan, not as a percentage.
    */
    SELECT
        @SelectedSMPPlan =
            ISNULL(
                SUM(
                    CASE
                        WHEN CAST(S.[Date] AS DATE)
                                BETWEEN @FromDate AND @ToDate
                            THEN ISNULL(S.ProductionPlan, 0)
                        ELSE 0
                    END
                ),
                0
            ),

        @MTDSMPPlan =
            ISNULL(
                SUM(
                    CASE
                        WHEN CAST(S.[Date] AS DATE)
                                BETWEEN @MTDStart AND @ToDate
                            THEN ISNULL(S.ProductionPlan, 0)
                        ELSE 0
                    END
                ),
                0
            ),

        @YTDSMPPlan =
            ISNULL(
                SUM(
                    CASE
                        WHEN CAST(S.[Date] AS DATE)
                                BETWEEN @YTDStart AND @ToDate
                            THEN ISNULL(S.ProductionPlan, 0)
                        ELSE 0
                    END
                ),
                0
            )
    FROM dbo.SMPDayWiseProduction S
    WHERE S.[Date] >=
        CASE
            WHEN @FromDate < @YTDStart THEN @FromDate
            ELSE @YTDStart
        END
      AND S.[Date] < @ToDateExclusive
      AND ISNULL(S.StatusID, 1) = 1;

    SET @SelectedCurrentTotal =
        ISNULL(@SelectedSMP, 0)
        + ISNULL(@SelectedRM1, 0)
        + ISNULL(@SelectedRM2, 0);

    SET @MTDCurrentTotal =
        ISNULL(@MTDSMP, 0)
        + ISNULL(@MTDRM1, 0)
        + ISNULL(@MTDRM2, 0);

    SET @YTDCurrentTotal =
        ISNULL(@YTDSMP, 0)
        + ISNULL(@YTDRM1, 0)
        + ISNULL(@YTDRM2, 0);


    /* ============================================================
       RESULT SET 1 - SELECTED PERIOD PRODUCTION
       ============================================================ */

    SELECT
        ISNULL(@SelectedSMP, 0) AS SMP,
        ISNULL(@SelectedRM1, 0) AS RM1,
        ISNULL(@SelectedRM2, 0) AS RM2,
        ISNULL(@SelectedSMPPlan, 0) AS ComparisonPercentage;


    /* ============================================================
       RESULT SET 2 - MTD PRODUCTION
       ============================================================ */

    SELECT
        ISNULL(@MTDSMP, 0) AS SMP,
        ISNULL(@MTDRM1, 0) AS RM1,
        ISNULL(@MTDRM2, 0) AS RM2,
        ISNULL(@MTDSMPPlan, 0) AS ComparisonPercentage;


    /* ============================================================
       RESULT SET 3 - YTD PRODUCTION
       ============================================================ */

    SELECT
        ISNULL(@YTDSMP, 0) AS SMP,
        ISNULL(@YTDRM1, 0) AS RM1,
        ISNULL(@YTDRM2, 0) AS RM2,
        ISNULL(@YTDSMPPlan, 0) AS ComparisonPercentage;


    /* ============================================================
       NORMALIZED DELAY DATA
       ============================================================ */

    SELECT
        X.ID,
        X.[DelayDate],
        X.Plant,
        X.Shift,
        X.DelayCategory,
        X.DelayType,
        X.IsScheduled,
        X.TotalDuration,
        X.DelayCode,
        X.EquipmentCode,
        X.Component,
        X.Description,
        X.ReasonForOccurrence,
        X.ActionTaken
    INTO #DelaySource
    FROM
    (
        SELECT
            PD.ID,
            CAST(PD.[Date] AS DATE) AS DelayDate,

            CASE
                WHEN ND.NormalizedPlant LIKE N''%RM2%''
                  OR ND.NormalizedPlant LIKE N''%RM02%''
                  OR ND.NormalizedPlant LIKE N''%ROLLINGMILL2%''
                  OR ND.NormalizedPlant LIKE N''%ROLLINGMILL02%''
                  OR ND.NormalizedArea LIKE N''%RM2%''
                  OR ND.NormalizedArea LIKE N''%RM02%''
                    THEN N''RM2''

                WHEN ND.NormalizedPlant LIKE N''%RM1%''
                  OR ND.NormalizedPlant LIKE N''%RM01%''
                  OR ND.NormalizedPlant LIKE N''%ROLLINGMILL1%''
                  OR ND.NormalizedPlant LIKE N''%ROLLINGMILL01%''
                  OR ND.NormalizedPlant IN
                     (
                         N''RM'',
                         N''ROLLINGMILL'',
                         N''1'',
                         N''01''
                     )
                  OR ND.NormalizedArea LIKE N''%RM1%''
                  OR ND.NormalizedArea LIKE N''%RM01%''
                  OR ND.NormalizedArea IN
                     (
                         N''RM'',
                         N''ROLLINGMILL'',
                         N''1'',
                         N''01''
                     )
                    THEN N''RM1''

                WHEN ND.NormalizedPlant LIKE N''%STEELMAK%''
                  OR ND.NormalizedPlant LIKE N''%STEELMELT%''
                  OR ND.NormalizedPlant LIKE N''%SMP%''
                  OR ND.NormalizedArea IN (N''EAF'', N''LF'', N''CCM'', N''SMP'')
                    THEN N''SMP''

                ELSE N''''
            END AS Plant,

            ISNULL(PD.Shift, N'''') AS Shift,
            ISNULL(PD.AgencyName, N'''') AS AgencyName,
            ISNULL(PD.DelayType, N'''') AS DelayType,

            CASE
                WHEN ND.NormalizedAgency LIKE N''%MECHAN%''
                    THEN N''Mechanical''

                WHEN ND.NormalizedAgency LIKE N''%ELECTR%''
                    THEN N''Electrical''

                WHEN ND.NormalizedAgency LIKE N''%CRANE%''
                    THEN N''Cranes''

                WHEN ND.NormalizedAgency LIKE N''%UTILIT%''
                    THEN N''Utility''

                ELSE NULL
            END AS DelayCategory,

            CASE
                WHEN ND.NormalizedDelayType LIKE N''%UNSCHEDULED%''
                    THEN 0

                WHEN ND.NormalizedDelayType LIKE N''%SCHEDULED%''
                  OR ND.NormalizedDelayType LIKE N''%PLANNED%''
                    THEN 1

                ELSE 0
            END AS IsScheduled,

            CAST(ISNULL(PD.TotalDuration, 0) AS DECIMAL(18, 4)) AS TotalDuration,
            ISNULL(PD.Delaycode, N'''') AS DelayCode,
            ISNULL(PD.Equipments, N'''') AS EquipmentCode,
            ISNULL(PD.Component, N'''') AS Component,
            ISNULL(PD.DelayDescription, N'''') AS Description,
            ISNULL(PD.ReasonForOccurence, N'''') AS ReasonForOccurrence,
            ISNULL(PD.ActionTaken, N'''') AS ActionTaken
        FROM dbo.PlantDelay PD
        CROSS APPLY
        (
            SELECT
                UPPER(
                    REPLACE(
                        REPLACE(
                            REPLACE(
                                REPLACE(
                                    REPLACE(
                                        LTRIM(RTRIM(ISNULL(PD.Plant, N''''))),
                                        N'' '',
                                        N''''
                                    ),
                                    N''-'',
                                    N''''
                                ),
                                N''_'',
                                N''''
                            ),
                            N''/'',
                            N''''
                        ),
                        N''.'',
                        N''''
                    )
                ) AS NormalizedPlant,

                UPPER(
                    REPLACE(
                        REPLACE(
                            REPLACE(
                                REPLACE(
                                    REPLACE(
                                        LTRIM(RTRIM(ISNULL(PD.Area, N''''))),
                                        N'' '',
                                        N''''
                                    ),
                                    N''-'',
                                    N''''
                                ),
                                N''_'',
                                N''''
                            ),
                            N''/'',
                            N''''
                        ),
                        N''.'',
                        N''''
                    )
                ) AS NormalizedArea,

                UPPER(
                    REPLACE(
                        REPLACE(
                            REPLACE(
                                REPLACE(
                                    REPLACE(
                                        LTRIM(RTRIM(ISNULL(PD.AgencyName, N''''))),
                                        N'' '',
                                        N''''
                                    ),
                                    N''-'',
                                    N''''
                                ),
                                N''_'',
                                N''''
                            ),
                            N''/'',
                            N''''
                        ),
                        N''.'',
                        N''''
                    )
                ) AS NormalizedAgency,

                UPPER(
                    REPLACE(
                        REPLACE(
                            REPLACE(
                                REPLACE(
                                    REPLACE(
                                        LTRIM(RTRIM(ISNULL(PD.DelayType, N''''))),
                                        N'' '',
                                        N''''
                                    ),
                                    N''-'',
                                    N''''
                                ),
                                N''_'',
                                N''''
                            ),
                            N''/'',
                            N''''
                        ),
                        N''.'',
                        N''''
                    )
                ) AS NormalizedDelayType
        ) ND
        WHERE PD.[Date] >= @DelayDataStart
          AND PD.[Date] < @ToDateExclusive
          AND ISNULL(PD.StatusID, 1) = 1
    ) X
    WHERE X.Plant IN (N''SMP'', N''RM1'', N''RM2'');

    /*
       These indexes make DTD/MTD aggregation and the selected-range
       sections reuse the already-normalized rows instead of rescanning.
    */
    CREATE CLUSTERED INDEX IX_TMP_DelaySource_DatePlant
        ON #DelaySource (DelayDate, Plant, ID);

    CREATE NONCLUSTERED INDEX IX_TMP_DelaySource_Agency
        ON #DelaySource (Plant, DelayDate, IsScheduled, DelayCategory)
        INCLUDE (TotalDuration);


    /*
       All delay-based report sections are restricted to these four
       normalized agencies. Scheduled rows from every agency remain in
       #DelaySource only so available time can be calculated correctly.
    */
    SELECT
        D.ID,
        D.DelayDate,
        D.Plant,
        D.Shift,
        D.DelayCategory AS AgencyName,
        D.DelayCategory,
        D.DelayType,
        D.IsScheduled,
        D.TotalDuration,
        D.DelayCode,
        D.EquipmentCode,
        D.Component,
        D.Description,
        D.ReasonForOccurrence,
        D.ActionTaken
    INTO #Delays
    FROM #DelaySource D
    WHERE D.DelayCategory IN
          (
              N''Mechanical'',
              N''Electrical'',
              N''Cranes'',
              N''Utility''
          );

    CREATE CLUSTERED INDEX IX_TMP_Delays_DatePlant
        ON #Delays (DelayDate, Plant, ID);


    CREATE TABLE #Plants
    (
        Plant NVARCHAR(10) NOT NULL
    );

    INSERT INTO #Plants (Plant) VALUES (N''SMP'');
    INSERT INTO #Plants (Plant) VALUES (N''RM1'');
    INSERT INTO #Plants (Plant) VALUES (N''RM2'');


    DECLARE @DTDBaseMinutes DECIMAL(18, 4);
    DECLARE @MTDBaseMinutes DECIMAL(18, 4);

    /*
       DTD base time = 1440 minutes.
       MTD base time = elapsed calendar days * 1440 minutes.

       Available Minutes = Base Minutes - Scheduled/Planned Delay Minutes.
       Downtime % = Unscheduled Agency Delay Minutes / Available Minutes * 100.
    */
    SET @DTDBaseMinutes = 24.0 * 60.0;

    SET @MTDBaseMinutes =
        (DATEDIFF(DAY, @MTDStart, @ToDate) + 1)
        * 24.0
        * 60.0;


    /* ============================================================
       RESULT SET 4 - DTD / MTD AGENCY DOWNTIME PERCENTAGES
       ============================================================ */

    ;WITH DTD AS
    (
        SELECT
            D.Plant,
            SUM(CASE WHEN D.IsScheduled = 0 AND D.DelayCategory = N''Mechanical'' THEN D.TotalDuration ELSE 0 END) AS MechanicalMinutes,
            SUM(CASE WHEN D.IsScheduled = 0 AND D.DelayCategory = N''Electrical'' THEN D.TotalDuration ELSE 0 END) AS ElectricalMinutes,
            SUM(CASE WHEN D.IsScheduled = 0 AND D.DelayCategory = N''Cranes'' THEN D.TotalDuration ELSE 0 END) AS CranesMinutes,
            SUM(CASE WHEN D.IsScheduled = 0 AND D.DelayCategory = N''Utility'' THEN D.TotalDuration ELSE 0 END) AS UtilitiesMinutes,
            SUM(CASE WHEN D.IsScheduled = 1 THEN D.TotalDuration ELSE 0 END) AS ScheduledMinutes
        FROM #DelaySource D
        WHERE D.DelayDate = @ToDate
        GROUP BY D.Plant
    ),
    MTD AS
    (
        SELECT
            D.Plant,
            SUM(CASE WHEN D.IsScheduled = 0 AND D.DelayCategory = N''Mechanical'' THEN D.TotalDuration ELSE 0 END) AS MechanicalMinutes,
            SUM(CASE WHEN D.IsScheduled = 0 AND D.DelayCategory = N''Electrical'' THEN D.TotalDuration ELSE 0 END) AS ElectricalMinutes,
            SUM(CASE WHEN D.IsScheduled = 0 AND D.DelayCategory = N''Cranes'' THEN D.TotalDuration ELSE 0 END) AS CranesMinutes,
            SUM(CASE WHEN D.IsScheduled = 0 AND D.DelayCategory = N''Utility'' THEN D.TotalDuration ELSE 0 END) AS UtilitiesMinutes,
            SUM(CASE WHEN D.IsScheduled = 1 THEN D.TotalDuration ELSE 0 END) AS ScheduledMinutes
        FROM #DelaySource D
        WHERE D.DelayDate BETWEEN @MTDStart AND @ToDate
        GROUP BY D.Plant
    )
    SELECT
        P.Plant,

        ROUND(
            CASE
                WHEN @DTDBaseMinutes - ISNULL(D.ScheduledMinutes, 0) > 0
                    THEN ISNULL(D.MechanicalMinutes, 0) * 100.0
                         / (@DTDBaseMinutes - ISNULL(D.ScheduledMinutes, 0))
                ELSE 0
            END,
            2
        ) AS DTDMechanical,

        ROUND(
            CASE
                WHEN @DTDBaseMinutes - ISNULL(D.ScheduledMinutes, 0) > 0
                    THEN ISNULL(D.ElectricalMinutes, 0) * 100.0
                         / (@DTDBaseMinutes - ISNULL(D.ScheduledMinutes, 0))
                ELSE 0
            END,
            2
        ) AS DTDElectrical,

        ROUND(
            CASE
                WHEN @DTDBaseMinutes - ISNULL(D.ScheduledMinutes, 0) > 0
                    THEN ISNULL(D.CranesMinutes, 0) * 100.0
                         / (@DTDBaseMinutes - ISNULL(D.ScheduledMinutes, 0))
                ELSE 0
            END,
            2
        ) AS DTDCranes,

        ROUND(
            CASE
                WHEN @DTDBaseMinutes - ISNULL(D.ScheduledMinutes, 0) > 0
                    THEN ISNULL(D.UtilitiesMinutes, 0) * 100.0
                         / (@DTDBaseMinutes - ISNULL(D.ScheduledMinutes, 0))
                ELSE 0
            END,
            2
        ) AS DTDUtilities,

        ROUND(
            CASE
                WHEN @MTDBaseMinutes - ISNULL(M.ScheduledMinutes, 0) > 0
                    THEN ISNULL(M.MechanicalMinutes, 0) * 100.0
                         / (@MTDBaseMinutes - ISNULL(M.ScheduledMinutes, 0))
                ELSE 0
            END,
            2
        ) AS MTDMechanical,

        ROUND(
            CASE
                WHEN @MTDBaseMinutes - ISNULL(M.ScheduledMinutes, 0) > 0
                    THEN ISNULL(M.ElectricalMinutes, 0) * 100.0
                         / (@MTDBaseMinutes - ISNULL(M.ScheduledMinutes, 0))
                ELSE 0
            END,
            2
        ) AS MTDElectrical,

        ROUND(
            CASE
                WHEN @MTDBaseMinutes - ISNULL(M.ScheduledMinutes, 0) > 0
                    THEN ISNULL(M.CranesMinutes, 0) * 100.0
                         / (@MTDBaseMinutes - ISNULL(M.ScheduledMinutes, 0))
                ELSE 0
            END,
            2
        ) AS MTDCranes,

        ROUND(
            CASE
                WHEN @MTDBaseMinutes - ISNULL(M.ScheduledMinutes, 0) > 0
                    THEN ISNULL(M.UtilitiesMinutes, 0) * 100.0
                         / (@MTDBaseMinutes - ISNULL(M.ScheduledMinutes, 0))
                ELSE 0
            END,
            2
        ) AS MTDUtilities
    FROM #Plants P
    LEFT JOIN DTD D
        ON D.Plant = P.Plant
    LEFT JOIN MTD M
        ON M.Plant = P.Plant
    ORDER BY
        CASE P.Plant
            WHEN N''SMP'' THEN 1
            WHEN N''RM1'' THEN 2
            WHEN N''RM2'' THEN 3
            ELSE 4
        END;


    /* ============================================================
       RESULT SET 5 - EQUIPMENT-WISE TOP FIVE FAILURES
       ============================================================ */

    ;WITH EquipmentSource AS
    (
        SELECT
            D.Plant,
            CASE
                WHEN NULLIF(LTRIM(RTRIM(D.EquipmentCode)), N'''') IS NOT NULL
                    THEN LTRIM(RTRIM(D.EquipmentCode))
                WHEN NULLIF(LTRIM(RTRIM(D.Component)), N'''') IS NOT NULL
                    THEN LTRIM(RTRIM(D.Component))
                ELSE N''Unspecified Equipment''
            END AS Name,
            D.TotalDuration,
            D.DelayCategory AS AgencyName
        FROM #Delays D
        WHERE D.DelayDate BETWEEN @FromDate AND @ToDate
    ),
    EquipmentAggregate AS
    (
        SELECT
            E.Plant,
            E.Name,
            SUM(E.TotalDuration) / 60.0 AS DelayHours,
            E.AgencyName AS FailureType
        FROM EquipmentSource E
        WHERE E.Name <> N''Unspecified Equipment''
        GROUP BY
            E.Plant,
            E.Name,
            E.AgencyName
    ),
    EquipmentRanked AS
    (
        SELECT
            E.Plant,
            E.Name,
            E.DelayHours,
            ISNULL(E.FailureType, N'''') AS FailureType,
            ROW_NUMBER() OVER
            (
                PARTITION BY E.Plant
                ORDER BY E.DelayHours DESC, E.Name
            ) AS RowNo
        FROM EquipmentAggregate E
    )
    SELECT
        E.Plant,
        E.Name,
        E.DelayHours,
        E.FailureType
    FROM EquipmentRanked E
    WHERE E.RowNo <= 5
    ORDER BY
        E.Plant,
        E.RowNo;


    /* ============================================================
       RESULT SET 6 - RCA-WISE MTD
       ------------------------------------------------------------
       - Root Cause source: FailureCategory2RootCause
       - Duplicate Root Causes are merged per plant
       - TotalDuration is stored in MINUTES
       - DelayHours = SUM(TotalDuration) / 60
       - All RCA causes with value > 0 are returned
       ============================================================ */

    ;WITH MTDDelayIDs AS
    (
        SELECT DISTINCT
            D.ID
        FROM #Delays D
        WHERE D.DelayDate BETWEEN @MTDStart AND @ToDate
    ),
    LatestAnalysis AS
    (
        SELECT
            FA.DelayID,
            MAX(FA.ID) AS AnalysisID
        FROM dbo.FailureAnalysis FA
        INNER JOIN MTDDelayIDs D
            ON D.ID = FA.DelayID
        WHERE ISNULL(FA.StatusID, 1) = 1
        GROUP BY
            FA.DelayID
    ),
    RCASource AS
    (
        SELECT
            D.Plant,

            LTRIM(
                RTRIM(
                    FA.FailureCategory2RootCause
                )
            ) AS Name,

            CAST(
                ISNULL(D.TotalDuration, 0)
                AS DECIMAL(18, 4)
            ) AS TotalMinutes,

            D.DelayCategory AS FailureType

        FROM #Delays D

        INNER JOIN LatestAnalysis LA
            ON LA.DelayID = D.ID

        INNER JOIN dbo.FailureAnalysis FA
            ON FA.ID = LA.AnalysisID

        WHERE D.DelayDate BETWEEN @MTDStart AND @ToDate

          AND NULLIF(
                LTRIM(
                    RTRIM(
                        FA.FailureCategory2RootCause
                    )
                ),
                N''''
              ) IS NOT NULL
        UNION ALL

        SELECT
            N''SMP'',
            LTRIM(RTRIM(SD.FailureCategory2RootCause)),
            CAST(ISNULL(SD.TotalMinutes, 0) AS DECIMAL(18, 4)),
            SD.Agency
        FROM dbo.SMPDelayDaywise SD
        WHERE SD.ProductionDate >= @MTDStart
          AND SD.ProductionDate < @ToDateExclusive
          AND ISNULL(SD.StatusID, 1) = 1
          AND NULLIF(LTRIM(RTRIM(SD.FailureCategory2RootCause)), N'''') IS NOT NULL
          AND NOT EXISTS
          (
              SELECT 1
              FROM #Delays Legacy
              INNER JOIN LatestAnalysis LA ON LA.DelayID = Legacy.ID
              INNER JOIN dbo.FailureAnalysis FA ON FA.ID = LA.AnalysisID
              WHERE Legacy.Plant = N''SMP''
                AND Legacy.DelayDate = CAST(SD.ProductionDate AS DATE)
                AND NULLIF(LTRIM(RTRIM(SD.DelayCode)), N'''') = LTRIM(RTRIM(Legacy.DelayCode))
                AND NULLIF(LTRIM(RTRIM(FA.FailureCategory2RootCause)), N'''') IS NOT NULL
          )
    ),
    RCAAggregate AS
    (
        SELECT
            R.Plant,
            R.Name,

            /*
             * PlantDelay.TotalDuration is in minutes.
             * Convert the summed RCA minutes into hours.
             */
            CAST(
                SUM(R.TotalMinutes) / 60.0
                AS DECIMAL(18, 4)
            ) AS DelayHours,

            /*
             * FailureType is kept only to preserve the existing
             * repository/model result-set contract.
             * RCA aggregation itself is Plant + Root Cause only.
             */
            ISNULL(
                MAX(R.FailureType),
                N''''
            ) AS FailureType

        FROM RCASource R

        GROUP BY
            R.Plant,
            R.Name
    )
    SELECT
        R.Plant,
        R.Name,
        R.DelayHours,
        R.FailureType
    FROM RCAAggregate R
    WHERE R.DelayHours > 0
    ORDER BY
        CASE R.Plant
            WHEN N''SMP'' THEN 1
            WHEN N''RM1'' THEN 2
            WHEN N''RM2'' THEN 3
            ELSE 4
        END,
        R.DelayHours DESC,
        R.Name;


    /* ============================================================
       RESULT SET 7 - COUNTERMEASURE CLOSURE RATES
       ============================================================ */

    ;WITH CounterMeasureNormalized AS
    (
        SELECT
            CM.ID AS CounterMeasureID,
            AD.ActivityDate,

            CASE
                WHEN SD.ID IS NOT NULL THEN N''SMP''
                WHEN NP.NormalizedPlant IN (N''RM1'', N''RM01'', N''ROLLINGMILL1'', N''ROLLINGMILL01'',
                                            N''RM'', N''ROLLINGMILL'', N''1'', N''01'') THEN N''RM1''
                WHEN NP.NormalizedPlant IN (N''RM2'', N''RM02'', N''ROLLINGMILL2'', N''ROLLINGMILL02'',
                                            N''2'', N''02'') THEN N''RM2''
                ELSE N''''
            END AS Plant,

            CASE
                WHEN NP.NormalizedAgency LIKE N''%MECHAN%''
                  OR NP.NormalizedAgency = N''MECH''
                    THEN N''Mechanical''

                WHEN NP.NormalizedAgency LIKE N''%ELECT%''
                  OR NP.NormalizedAgency LIKE N''%INSTRUMENT%''
                  OR NP.NormalizedAgency IN (N''EI'', N''EANDI'')
                    THEN N''Electrical''

                WHEN NP.NormalizedAgency LIKE N''%UTILIT%''
                    THEN N''Utility''

                WHEN NP.NormalizedAgency LIKE N''%CRANE%''
                    THEN N''Cranes''

                ELSE N''''
            END AS Department,

            CASE
                WHEN NP.NormalizedStatus = N''CLOSED''
                    THEN 1
                ELSE 0
            END AS IsClosed,
            CAST(CM.CreatedDate AS date) AS ClosedDate,
            CASE WHEN NP.NormalizedStatus = N''CLOSED'' THEN 1 ELSE 0 END AS IsCurrentlyClosed
        FROM dbo.DelayCounterMeasure CM
        LEFT JOIN dbo.SMPDelayDaywise SD
            ON CM.RecordSource = N''SteelMaking''
           AND SD.ID = CM.SMPDelayID
           AND ISNULL(SD.StatusID, 1) = 1
        LEFT JOIN dbo.PlantDelay PD
            ON CM.RecordSource = N''RollingMill'' AND PD.ID = CM.PlantDelayID
        CROSS APPLY
        (
            SELECT
                CAST(
                    COALESCE(
                        CM.CreatedDate,
                        CM.UpdatedDate,
                        SD.ProductionDate,
                        PD.[Date]
                    )
                    AS DATE
                ) AS ActivityDate
        ) AD
        CROSS APPLY
        (
            SELECT
                UPPER(
                    REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(
                        LTRIM(RTRIM(ISNULL(PD.Plant, N''''))),
                        N'' '', N''''), N''-'', N''''), N''_'', N''''), N''/'', N''''), N''.'', N'''')
                ) AS NormalizedPlant,

                UPPER(
                    REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(
                        LTRIM(RTRIM(ISNULL(PD.Area, N''''))),
                        N'' '', N''''), N''-'', N''''), N''_'', N''''), N''/'', N''''), N''.'', N'''')
                ) AS NormalizedArea,

                UPPER(
                    REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(
                        LTRIM(RTRIM(COALESCE(SD.Agency, PD.AgencyName, N''''))),
                        N'' '', N''''), N''-'', N''''), N''_'', N''''), N''/'', N''''), N''.'', N''''), N''&'', N''AND'')
                ) AS NormalizedAgency,

                UPPER(
                    LTRIM(
                        RTRIM(
                            ISNULL(CM.CounterMeasureStatus, N'''')
                        )
                    )
                ) AS NormalizedStatus
        ) NP
        WHERE ISNULL(CM.StatusID, 1) = 1
          AND CM.CreatedDate IS NOT NULL
            AND NULLIF(LTRIM(RTRIM(CM.CounterMeasure)), N'''') IS NOT NULL
          AND (SD.ID IS NOT NULL OR (PD.ID IS NOT NULL AND ISNULL(PD.StatusID, 1) = 1))
          AND
          (
              /* COALESCE(CreatedDate, UpdatedDate, PlantDelay.Date),
                 written as sargable branches so SQL Server can seek. */
              (
                  CM.CreatedDate IS NOT NULL
                  AND CM.CreatedDate >= @ClosureDataStart
                  AND CM.CreatedDate < @ToDateExclusive
              )
              OR
              (
                  CM.CreatedDate IS NULL
                  AND CM.UpdatedDate IS NOT NULL
                  AND CM.UpdatedDate >= @ClosureDataStart
                  AND CM.UpdatedDate < @ToDateExclusive
              )
              OR
              (
                  CM.CreatedDate IS NULL
                  AND CM.UpdatedDate IS NULL
                  AND COALESCE(SD.ProductionDate, PD.[Date]) >= @ClosureDataStart
                  AND COALESCE(SD.ProductionDate, PD.[Date]) < @ToDateExclusive
              )
          )
    ),
    CounterMeasureSource AS
    (
        SELECT
            C.CounterMeasureID,
            C.ActivityDate,
            C.Plant,
            C.Department,
            C.IsClosed, C.ClosedDate, C.IsCurrentlyClosed
        FROM CounterMeasureNormalized C
        WHERE C.Plant IN (N''SMP'', N''RM1'', N''RM2'')
          AND C.Department IN
              (
                  N''Mechanical'',
                  N''Electrical'',
                  N''Utility'',
                  N''Cranes''
              )
    ),
    YearSource AS
    (
        SELECT
            CS.CounterMeasureID,
            CS.ActivityDate,
            CS.Plant,
            CS.Department,
            CS.IsClosed, CS.ClosedDate, CS.IsCurrentlyClosed
        FROM CounterMeasureSource CS
        WHERE CS.ActivityDate BETWEEN @YTDStart AND @ToDate
    ),
    ActiveYearSeries AS
    (
        SELECT DISTINCT
            YS.Plant,
            YS.Department
        FROM YearSource YS
    ),
    ActiveYearPlants AS
    (
        SELECT DISTINCT
            AYS.Plant
        FROM ActiveYearSeries AYS
    ),
    MonthList AS
    (
        SELECT M.MonthNumber
        FROM
        (
            SELECT 1 AS MonthNumber UNION ALL
            SELECT 2 UNION ALL
            SELECT 3 UNION ALL
            SELECT 4 UNION ALL
            SELECT 5 UNION ALL
            SELECT 6 UNION ALL
            SELECT 7 UNION ALL
            SELECT 8 UNION ALL
            SELECT 9 UNION ALL
            SELECT 10 UNION ALL
            SELECT 11 UNION ALL
            SELECT 12
        ) M
        WHERE M.MonthNumber <= MONTH(@ToDate)
    ),
    MonthlyCounts AS
    (
        SELECT Plant, Department, MONTH(ActivityDate) AS MonthNumber,
            COUNT(1) AS TotalCounterMeasures, 0 AS ClosedCounterMeasures
        FROM YearSource
        GROUP BY Plant, Department, MONTH(ActivityDate)

        UNION ALL

        SELECT Plant, Department, MONTH(ClosedDate) AS MonthNumber,
            0, COUNT(1)
        FROM YearSource
        WHERE IsClosed = 1 AND ClosedDate BETWEEN @YTDStart AND @ToDate
        GROUP BY Plant, Department, MONTH(ClosedDate)
    ),
    AccumulatedYearRows AS
    (
        SELECT
            S.Plant,
            S.Department,
            DATENAME(
                MONTH,
                DATEADD(MONTH, M.MonthNumber - 1, @YTDStart)
            ) AS MonthName,
            M.MonthNumber,
            ISNULL(
                (
                    SELECT SUM(MC.TotalCounterMeasures)
                    FROM MonthlyCounts MC
                    WHERE MC.Plant = S.Plant
                      AND MC.Department = S.Department
                      AND MC.MonthNumber <= M.MonthNumber
                ),
                0
            ) AS TotalCounterMeasures,
            ISNULL(
                (
                    SELECT SUM(MC.ClosedCounterMeasures)
                    FROM MonthlyCounts MC
                    WHERE MC.Plant = S.Plant
                      AND MC.Department = S.Department
                      AND MC.MonthNumber <= M.MonthNumber
                ),
                0
            ) AS ClosedCounterMeasures
        FROM ActiveYearSeries S
        CROSS JOIN MonthList M
    ),
    AccumulatedYearTotalRows AS
    (
        SELECT
            P.Plant,
            N''Total'' AS Department,
            DATENAME(
                MONTH,
                DATEADD(MONTH, M.MonthNumber - 1, @YTDStart)
            ) AS MonthName,
            M.MonthNumber,
            ISNULL(
                (
                    SELECT SUM(MC.TotalCounterMeasures)
                    FROM MonthlyCounts MC
                    WHERE MC.Plant = P.Plant
                      AND MC.MonthNumber <= M.MonthNumber
                ),
                0
            ) AS TotalCounterMeasures,
            ISNULL(
                (
                    SELECT SUM(MC.ClosedCounterMeasures)
                    FROM MonthlyCounts MC
                    WHERE MC.Plant = P.Plant
                      AND MC.MonthNumber <= M.MonthNumber
                ),
                0
            ) AS ClosedCounterMeasures
        FROM ActiveYearPlants P
        CROSS JOIN MonthList M
    ),
    DateWiseCounts AS
    (
        SELECT
            CS.Plant,
            CS.Department,
            COUNT(1) AS TotalCounterMeasures,
            SUM(CS.IsClosed) AS ClosedCounterMeasures
        FROM CounterMeasureSource CS
        WHERE CS.ActivityDate BETWEEN @FromDate AND @ToDate
        GROUP BY
            CS.Plant,
            CS.Department
    ),
    DateWiseRows AS
    (
        SELECT
            S.Plant,
            S.Department,
            N''Selected Date Range'' AS MonthName,
            13 AS MonthNumber,
            ISNULL(DW.TotalCounterMeasures, 0) AS TotalCounterMeasures,
            ISNULL(DW.ClosedCounterMeasures, 0) AS ClosedCounterMeasures
        FROM ActiveYearSeries S
        LEFT JOIN DateWiseCounts DW
            ON DW.Plant = S.Plant
           AND DW.Department = S.Department
    ),
    DateWiseTotalRows AS
    (
        SELECT
            P.Plant,
            N''Total'' AS Department,
            N''Selected Date Range'' AS MonthName,
            13 AS MonthNumber,
            ISNULL(
                (
                    SELECT SUM(DW.TotalCounterMeasures)
                    FROM DateWiseCounts DW
                    WHERE DW.Plant = P.Plant
                ),
                0
            ) AS TotalCounterMeasures,
            ISNULL(
                (
                    SELECT SUM(DW.ClosedCounterMeasures)
                    FROM DateWiseCounts DW
                    WHERE DW.Plant = P.Plant
                ),
                0
            ) AS ClosedCounterMeasures
        FROM ActiveYearPlants P
    ),
    AllClosureRows AS
    (
        SELECT
            AY.Plant,
            AY.Department,
            AY.MonthName,
            AY.MonthNumber,
            AY.TotalCounterMeasures,
            AY.ClosedCounterMeasures,
            ROUND(
                CASE
                    WHEN AY.TotalCounterMeasures > 0
                        THEN AY.ClosedCounterMeasures * 100.0
                             / AY.TotalCounterMeasures
                    ELSE 0
                END,
                2
            ) AS ClosurePercentage
        FROM AccumulatedYearRows AY

        UNION ALL

        SELECT
            AYT.Plant,
            AYT.Department,
            AYT.MonthName,
            AYT.MonthNumber,
            AYT.TotalCounterMeasures,
            AYT.ClosedCounterMeasures,
            ROUND(
                CASE
                    WHEN AYT.TotalCounterMeasures > 0
                        THEN AYT.ClosedCounterMeasures * 100.0
                             / AYT.TotalCounterMeasures
                    ELSE 0
                END,
                2
            ) AS ClosurePercentage
        FROM AccumulatedYearTotalRows AYT

        UNION ALL

        SELECT
            DW.Plant,
            DW.Department,
            DW.MonthName,
            DW.MonthNumber,
            DW.TotalCounterMeasures,
            DW.ClosedCounterMeasures,
            ROUND(
                CASE
                    WHEN DW.TotalCounterMeasures > 0
                        THEN DW.ClosedCounterMeasures * 100.0
                             / DW.TotalCounterMeasures
                    ELSE 0
                END,
                2
            ) AS ClosurePercentage
        FROM DateWiseRows DW

        UNION ALL

        SELECT
            DWT.Plant,
            DWT.Department,
            DWT.MonthName,
            DWT.MonthNumber,
            DWT.TotalCounterMeasures,
            DWT.ClosedCounterMeasures,
            ROUND(
                CASE
                    WHEN DWT.TotalCounterMeasures > 0
                        THEN DWT.ClosedCounterMeasures * 100.0
                             / DWT.TotalCounterMeasures
                    ELSE 0
                END,
                2
            ) AS ClosurePercentage
        FROM DateWiseTotalRows DWT

        UNION ALL

        SELECT YS.Plant, YS.Department, N''Current status of YTD records'', 14,
            COUNT(1), SUM(YS.IsCurrentlyClosed),
            ROUND(SUM(YS.IsCurrentlyClosed) * 100.0 / COUNT(1), 2)
        FROM YearSource YS
        GROUP BY YS.Plant, YS.Department
    )
    SELECT
        ACR.Plant,
        ACR.Department,
        ACR.MonthName,
        ACR.MonthNumber,
        ACR.TotalCounterMeasures,
        ACR.ClosedCounterMeasures,
        ACR.ClosurePercentage
    FROM AllClosureRows ACR
    ORDER BY
        CASE ACR.Plant
            WHEN N''SMP'' THEN 1
            WHEN N''RM1'' THEN 2
            WHEN N''RM2'' THEN 3
            ELSE 4
        END,
        ACR.MonthNumber,
        CASE ACR.Department
            WHEN N''Mechanical'' THEN 1
            WHEN N''Electrical'' THEN 2
            WHEN N''Utility'' THEN 3
            WHEN N''Cranes'' THEN 4
            ELSE 5
        END;


    /* ============================================================
       RESULT SET 8 - TOP FIVE DELAY DETAILS
       ------------------------------------------------------------
       Top 5 ranking remains based on TotalDuration DESC.

       Required source fields from dbo.PlantDelay:
         Delay Date            = [Date]
         Description           = DelayDescription1
         Reason for Occurrence = ReasonForOccurence1
         Action Taken          = ActionTaken1
       ============================================================ */

    SELECT TOP (5)
        CAST(PD.[Date] AS DATE) AS DelayDate,
        D.Plant,
        D.Shift,
        D.AgencyName,
        D.TotalDuration,
        D.DelayCode,
        D.EquipmentCode,

        /*
         * Use the corrected / additional remarks fields exactly
         * as requested. No fallback to the original fields.
         */
        ISNULL(PD.DelayDescription1, N'''') AS Description,
        ISNULL(PD.ReasonForOccurence1, N'''') AS ReasonForOccurrence,
        ISNULL(PD.ActionTaken1, N'''') AS ActionTaken

    FROM #Delays D

    INNER JOIN dbo.PlantDelay PD
        ON PD.ID = D.ID

    WHERE D.DelayDate BETWEEN @FromDate AND @ToDate
      AND ISNULL(PD.StatusID, 1) = 1

    ORDER BY
        D.TotalDuration DESC,
        D.ID DESC;
END;
');
COMMIT TRANSACTION;
