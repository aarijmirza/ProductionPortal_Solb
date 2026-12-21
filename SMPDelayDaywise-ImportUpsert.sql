/*
    HOTFIX: SMP Delay Daywise import
    - Plant = Steel Making (fixed text)
    - No SMPPlantArea join/Plant-ID validation
    - Area = EAF / LF / CCM
    - Equipment accepted as Excel text (dropdown controls new entries; legacy values allowed)
*/

ALTER PROCEDURE dbo.sp_ImportSMPDelayDaywises
(
    @Rows dbo.SMPDelayDaywiseUploadType READONLY,
    @CreatedBy NVARCHAR(100) = NULL
)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM @Rows)
    BEGIN
        RAISERROR('No SMP production-delay rows were supplied.', 16, 1);
        RETURN;
    END;

    IF EXISTS
    (
        SELECT 1
        FROM @Rows
        WHERE NULLIF(LTRIM(RTRIM(ISNULL(Plant, ''))), '') IS NULL
           OR NULLIF(LTRIM(RTRIM(ISNULL(ShiftGroup, ''))), '') IS NULL
           OR ProductionDate IS NULL
           OR TotalMinutes < 0
           OR NULLIF(LTRIM(RTRIM(ISNULL(Agency, ''))), '') IS NULL
    )
    BEGIN
        RAISERROR('One or more Excel rows contain invalid required values.', 16, 1);
        RETURN;
    END;

    /*
       Plant is fixed for this Excel/import flow.
       It is NOT a Plant ID and must not be checked against SMPPlantArea.
    */
    IF EXISTS
    (
        SELECT 1
        FROM @Rows R
        WHERE UPPER(LTRIM(RTRIM(ISNULL(R.Plant, '')))) <> 'STEEL MAKING'
    )
    BEGIN
        RAISERROR('Plant must be Steel Making for all uploaded rows.', 16, 1);
        RETURN;
    END;

    /* Only the three production Areas are accepted by this template. */
    IF EXISTS
    (
        SELECT 1
        FROM @Rows R
        WHERE UPPER(LTRIM(RTRIM(ISNULL(R.Area, '')))) NOT IN ('EAF', 'LF', 'CCM')
    )
    BEGIN
        RAISERROR('Area must be EAF, LF or CCM.', 16, 1);
        RETURN;
    END;

    /*
       IMPORTANT:
       Equipment is NOT blocked against dbo.SMPDelayEquipments during import.

       Reason:
       - The Excel dropdown is Area-based for new data entry.
       - Existing / historical SMP Delay data can contain legacy free-text
         Equipment values which are not present in SMPDelayEquipments.
       - Plant remains fixed as 'Steel Making'.
       - Area remains restricted to EAF / LF / CCM.

       Therefore Equipment is imported exactly as provided by Excel.
    */

    /* Exact duplicates inside one uploaded workbook are not allowed. */
    IF EXISTS
    (
        SELECT 1
        FROM @Rows A
        INNER JOIN @Rows B
            ON A.RowNo < B.RowNo
           AND UPPER(LTRIM(RTRIM(A.Plant))) = UPPER(LTRIM(RTRIM(B.Plant)))
           AND UPPER(LTRIM(RTRIM(A.ShiftGroup))) = UPPER(LTRIM(RTRIM(B.ShiftGroup)))
           AND A.ProductionDate = B.ProductionDate
           AND (A.DelayStart = B.DelayStart OR (A.DelayStart IS NULL AND B.DelayStart IS NULL))
           AND (A.DelayFinish = B.DelayFinish OR (A.DelayFinish IS NULL AND B.DelayFinish IS NULL))
           AND A.TotalMinutes = B.TotalMinutes
           AND UPPER(LTRIM(RTRIM(A.Agency))) = UPPER(LTRIM(RTRIM(B.Agency)))
           AND UPPER(LTRIM(RTRIM(ISNULL(A.Area, '')))) =
               UPPER(LTRIM(RTRIM(ISNULL(B.Area, ''))))
           AND UPPER(LTRIM(RTRIM(ISNULL(A.Equipment, '')))) =
               UPPER(LTRIM(RTRIM(ISNULL(B.Equipment, ''))))
           AND LTRIM(RTRIM(ISNULL(A.DelayDescription, ''))) =
               LTRIM(RTRIM(ISNULL(B.DelayDescription, '')))
           AND LTRIM(RTRIM(ISNULL(A.ReasonForOccurrence, ''))) =
               LTRIM(RTRIM(ISNULL(B.ReasonForOccurrence, '')))
           AND LTRIM(RTRIM(ISNULL(A.ActionTaken, ''))) =
               LTRIM(RTRIM(ISNULL(B.ActionTaken, '')))
    )
    BEGIN
        RAISERROR('The Excel upload contains exact duplicate delay rows.', 16, 1);
        RETURN;
    END;

    DECLARE @ProcessedRows INT;
    DECLARE @Inserted INT;
    DECLARE @Updated INT;
    DECLARE @Deactivated INT;
    DECLARE @GeneratedCodes INT;
    DECLARE @FirstGeneratedDelayCode NVARCHAR(50);
    DECLARE @LastGeneratedDelayCode NVARCHAR(50);
    DECLARE @CurrentLastNumber INT;

    SELECT @ProcessedRows = COUNT(*) FROM @Rows;
    SET @Inserted = 0;
    SET @Updated = 0;
    SET @Deactivated = 0;
    SET @GeneratedCodes = 0;
    SET @FirstGeneratedDelayCode = NULL;
    SET @LastGeneratedDelayCode = NULL;
    SET @CurrentLastNumber = 0;

    DECLARE @Prepared TABLE
    (
        RowNo INT NOT NULL PRIMARY KEY,
        ExistingID INT NULL,
        DelayCode NVARCHAR(50) NULL,
        IsNew BIT NOT NULL
    );

    BEGIN TRY
        SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
        BEGIN TRANSACTION;

        ;WITH Candidates AS
        (
            SELECT R.RowNo, S.ID, S.DelayCode,
                   CASE WHEN S.TotalMinutes = R.TotalMinutes
                          AND ISNULL(LTRIM(RTRIM(S.DelayDescription)), N'') =
                              ISNULL(LTRIM(RTRIM(R.DelayDescription)), N'')
                        THEN 1 ELSE 0 END AS ExactEvent
            FROM @Rows R
            INNER JOIN dbo.SMPDelayDaywise S WITH (UPDLOCK, HOLDLOCK)
              ON S.ProductionDate = R.ProductionDate
             AND UPPER(LTRIM(RTRIM(ISNULL(S.Plant, N'')))) = UPPER(LTRIM(RTRIM(R.Plant)))
             AND UPPER(LTRIM(RTRIM(ISNULL(S.ShiftGroup, N'')))) = UPPER(LTRIM(RTRIM(R.ShiftGroup)))
             AND (S.DelayStart = R.DelayStart OR (S.DelayStart IS NULL AND R.DelayStart IS NULL))
             AND (S.DelayFinish = R.DelayFinish OR (S.DelayFinish IS NULL AND R.DelayFinish IS NULL))
             AND UPPER(LTRIM(RTRIM(ISNULL(S.Agency, N'')))) = UPPER(LTRIM(RTRIM(R.Agency)))
             AND UPPER(LTRIM(RTRIM(ISNULL(S.Area, N'')))) = UPPER(LTRIM(RTRIM(R.Area)))
             AND (NULLIF(LTRIM(RTRIM(R.Equipment)), N'') IS NULL OR
                  UPPER(LTRIM(RTRIM(ISNULL(S.Equipment, N'')))) = UPPER(LTRIM(RTRIM(R.Equipment))))
             AND ISNULL(S.StatusID, 1) = 1
        ),
        Ranked AS
        (
            SELECT *,
                   ROW_NUMBER() OVER (PARTITION BY RowNo ORDER BY ExactEvent DESC, ID DESC) AS UploadRank,
                   ROW_NUMBER() OVER (PARTITION BY ID ORDER BY ExactEvent DESC, RowNo) AS SavedRank,
                   COUNT(*) OVER (PARTITION BY RowNo) AS SavedCandidates,
                   COUNT(*) OVER (PARTITION BY ID) AS UploadCandidates
            FROM Candidates
        )
        INSERT INTO @Prepared (RowNo, ExistingID, DelayCode, IsNew)
        SELECT R.RowNo, C.ID, C.DelayCode, CASE WHEN C.ID IS NULL THEN 1 ELSE 0 END
        FROM @Rows R
        LEFT JOIN Ranked C ON C.RowNo = R.RowNo AND C.UploadRank = 1 AND C.SavedRank = 1
            AND (C.ExactEvent = 1 OR (C.SavedCandidates = 1 AND C.UploadCandidates = 1));


        SELECT
            @CurrentLastNumber =
                ISNULL(
                    MAX(
                        CASE
                            WHEN DelayCode LIKE 'SS-SMP-%'
                             AND SUBSTRING(DelayCode, 8, 50) <> ''
                             AND SUBSTRING(DelayCode, 8, 50) NOT LIKE '%[^0-9]%'
                                THEN CONVERT(INT, SUBSTRING(DelayCode, 8, 50))
                            ELSE 0
                        END
                    ),
                    0
                )
        FROM dbo.SMPDelayDaywise WITH (UPDLOCK, HOLDLOCK);

        UPDATE P
        SET P.DelayCode =
            'SS-SMP-' +
            CASE
                WHEN @CurrentLastNumber + N.Seq < 1000
                    THEN RIGHT(
                        '000' + CONVERT(VARCHAR(20), @CurrentLastNumber + N.Seq),
                        3
                    )
                ELSE CONVERT(VARCHAR(20), @CurrentLastNumber + N.Seq)
            END
        FROM @Prepared P
        INNER JOIN
        (
            SELECT
                RowNo,
                ROW_NUMBER() OVER (ORDER BY RowNo) AS Seq
            FROM @Prepared
            WHERE IsNew = 1
        ) N
            ON N.RowNo = P.RowNo;

        SELECT @GeneratedCodes = COUNT(*)
        FROM @Prepared
        WHERE IsNew = 1;

        IF @GeneratedCodes > 0
        BEGIN
            SELECT TOP (1)
                @FirstGeneratedDelayCode = DelayCode
            FROM @Prepared
            WHERE IsNew = 1
            ORDER BY RowNo;

            SELECT TOP (1)
                @LastGeneratedDelayCode = DelayCode
            FROM @Prepared
            WHERE IsNew = 1
            ORDER BY RowNo DESC;
        END;

        IF EXISTS (
            SELECT ExistingID FROM @Prepared WHERE ExistingID IS NOT NULL
            GROUP BY ExistingID HAVING COUNT(*) > 1
        )
            RAISERROR('Multiple uploaded rows match the same saved delay. Check the delay identity fields.', 16, 1);

        -- Patch supplied fields only, leaving the audit stamp unchanged for a repeat upload.
        UPDATE S
        SET
            S.TotalMinutes = V.TotalMinutes,
            S.DelayStart = V.DelayStart,
            S.DelayFinish = V.DelayFinish,
            S.AgencyCode = V.AgencyCode,
            S.Equipment = V.Equipment,
            S.DelayDescription = V.DelayDescription,
            S.ReasonForOccurrence = V.ReasonForOccurrence,
            S.ActionTaken = V.ActionTaken,
            S.FailureReportStatus = V.FailureReportStatus,
            S.IncreaseMTBF = V.IncreaseMTBF,
            S.DecreaseMTTR = V.DecreaseMTTR,
            S.SAPBreakdownOrder = V.SAPBreakdownOrder,
            S.FailureCategory1Component = V.FailureCategory1Component,
            S.FailureCategory2RootCause = V.FailureCategory2RootCause,
            S.LastPMDate = V.LastPMDate,
            S.UpdatedBy = @CreatedBy,
            S.UpdatedDate = GETDATE()
        FROM dbo.SMPDelayDaywise S
        INNER JOIN @Prepared P ON P.ExistingID = S.ID AND P.IsNew = 0
        INNER JOIN @Rows R ON R.RowNo = P.RowNo
        CROSS APPLY (VALUES (
            R.TotalMinutes,
            COALESCE(R.DelayStart, S.DelayStart),
            COALESCE(R.DelayFinish, S.DelayFinish),
            COALESCE(NULLIF(LTRIM(RTRIM(R.AgencyCode)), N''), S.AgencyCode),
            COALESCE(NULLIF(LTRIM(RTRIM(R.Equipment)), N''), S.Equipment),
            COALESCE(NULLIF(LTRIM(RTRIM(R.DelayDescription)), N''), S.DelayDescription),
            COALESCE(NULLIF(LTRIM(RTRIM(R.ReasonForOccurrence)), N''), S.ReasonForOccurrence),
            COALESCE(NULLIF(LTRIM(RTRIM(R.ActionTaken)), N''), S.ActionTaken),
            COALESCE(NULLIF(LTRIM(RTRIM(R.FailureReportStatus)), N''), S.FailureReportStatus),
            COALESCE(NULLIF(LTRIM(RTRIM(R.IncreaseMTBF)), N''), S.IncreaseMTBF),
            COALESCE(NULLIF(LTRIM(RTRIM(R.DecreaseMTTR)), N''), S.DecreaseMTTR),
            COALESCE(NULLIF(LTRIM(RTRIM(R.SAPBreakdownOrder)), N''), S.SAPBreakdownOrder),
            COALESCE(NULLIF(LTRIM(RTRIM(R.FailureCategory1Component)), N''), S.FailureCategory1Component),
            COALESCE(NULLIF(LTRIM(RTRIM(R.FailureCategory2RootCause)), N''), S.FailureCategory2RootCause),
            COALESCE(R.LastPMDate, S.LastPMDate)
        )) V (TotalMinutes, DelayStart, DelayFinish, AgencyCode, Equipment, DelayDescription, ReasonForOccurrence, ActionTaken, FailureReportStatus, IncreaseMTBF, DecreaseMTTR, SAPBreakdownOrder, FailureCategory1Component, FailureCategory2RootCause, LastPMDate)
        WHERE ISNULL(S.StatusID, 1) = 1
          AND EXISTS (
              SELECT V.TotalMinutes, V.DelayStart, V.DelayFinish, V.AgencyCode, V.Equipment, V.DelayDescription, V.ReasonForOccurrence, V.ActionTaken, V.FailureReportStatus, V.IncreaseMTBF, V.DecreaseMTTR, V.SAPBreakdownOrder, V.FailureCategory1Component, V.FailureCategory2RootCause, V.LastPMDate
              EXCEPT
              SELECT S.TotalMinutes, S.DelayStart, S.DelayFinish, S.AgencyCode, S.Equipment, S.DelayDescription, S.ReasonForOccurrence, S.ActionTaken, S.FailureReportStatus, S.IncreaseMTBF, S.DecreaseMTTR, S.SAPBreakdownOrder, S.FailureCategory1Component, S.FailureCategory2RootCause, S.LastPMDate
          );

        SET @Updated = @@ROWCOUNT;

        INSERT INTO dbo.SMPDelayDaywise
        (
            RowNo,
            DelayCode,
            Plant,
            ShiftGroup,
            ProductionDate,
            DelayStart,
            DelayFinish,
            TotalMinutes,
            Agency,
            AgencyCode,
            Area,
            Equipment,
            DelayDescription,
            ReasonForOccurrence,
            ActionTaken,
            LastPMDate,
            FailureReportStatus,
            IncreaseMTBF,
            DecreaseMTTR,
            SAPBreakdownOrder,
            FailureCategory1Component,
            FailureCategory2RootCause,
            StatusID,
            CreatedBy,
            CreatedDate,
            UpdatedBy,
            UpdatedDate
        )
        SELECT
            R.RowNo,
            P.DelayCode,
            R.Plant,
            R.ShiftGroup,
            R.ProductionDate,
            R.DelayStart,
            R.DelayFinish,
            R.TotalMinutes,
            R.Agency,
            R.AgencyCode,
            R.Area,
            R.Equipment,
            R.DelayDescription,
            R.ReasonForOccurrence,
            R.ActionTaken,
            R.LastPMDate,
            R.FailureReportStatus,
            R.IncreaseMTBF,
            R.DecreaseMTTR,
            R.SAPBreakdownOrder,
            R.FailureCategory1Component,
            R.FailureCategory2RootCause,
            1,
            @CreatedBy,
            GETDATE(),
            NULL,
            NULL
        FROM @Rows R
        INNER JOIN @Prepared P
            ON P.RowNo = R.RowNo
        WHERE P.IsNew = 1;

        SET @Inserted = @@ROWCOUNT;

        COMMIT TRANSACTION;

        SELECT
            @ProcessedRows AS ProcessedRows,
            0 AS InsertedPlantDelays,
            0 AS UpdatedPlantDelays,
            0 AS DeactivatedPlantDelays,
            @Inserted AS InsertedSMPProductionDelays,
            @Updated AS UpdatedSMPProductionDelays,
            @Deactivated AS DeactivatedSMPProductionDelays,
            0 AS InsertedFailureAnalyses,
            0 AS UpdatedFailureAnalyses,
            @GeneratedCodes AS GeneratedDelayCodes,
            @FirstGeneratedDelayCode AS FirstGeneratedDelayCode,
            @LastGeneratedDelayCode AS LastGeneratedDelayCode;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;

        DECLARE @ErrorMessage NVARCHAR(4000);
        DECLARE @ErrorSeverity INT;
        DECLARE @ErrorState INT;

        SELECT
            @ErrorMessage = ERROR_MESSAGE(),
            @ErrorSeverity = ERROR_SEVERITY(),
            @ErrorState = ERROR_STATE();

        RAISERROR(@ErrorMessage, @ErrorSeverity, @ErrorState);
        RETURN;
    END CATCH;
END;
