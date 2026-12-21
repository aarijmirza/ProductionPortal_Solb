using DAL.Models;
using Newtonsoft.Json;
using System.Xml.Linq;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WebAPICode.Helpers;

namespace BAL.Repositories
{
    public class DelayRespository
    {
        public static DataTable _dt;
        public static DataSet _ds;
        public DelayRespository() : base()
        {
            _dt = new DataTable();
            _ds = new DataSet();
        }

        public List<string> GetMaintenanceEquipmentListByPlant(
    string plant,
    string selectedEquipment = null)
        {
            var list =
                new List<string>();

            try
            {
                SqlParameter[] parameters =
                {
            new SqlParameter(
                "@Plant",
                SqlDbType.NVarChar,
                100
            )
            {
                Value =
                    string.IsNullOrWhiteSpace(
                        plant
                    )
                        ? (object)DBNull.Value
                        : plant.Trim()
            }
        };

                DataTable dt =
                    new DBHelper().GetTableFromSP(
                        "sp_GetMaintenanceEquipmentByPlant",
                        parameters
                    );

                if (dt != null)
                {
                    foreach (DataRow row in dt.Rows)
                    {
                        if (!dt.Columns.Contains("EquipmentName"))
                        {
                            continue;
                        }

                        string equipmentName =
                            Convert.ToString(
                                row["EquipmentName"]
                            );

                        equipmentName =
                            string.IsNullOrWhiteSpace(
                                equipmentName
                            )
                                ? null
                                : equipmentName.Trim();

                        if (string.IsNullOrWhiteSpace(
                            equipmentName
                        ))
                        {
                            continue;
                        }

                        if (!list.Any(
                            x =>
                                string.Equals(
                                    x,
                                    equipmentName,
                                    StringComparison.OrdinalIgnoreCase
                                )
                        ))
                        {
                            list.Add(
                                equipmentName
                            );
                        }
                    }
                }

                /*
                 * Keep the current saved equipment visible/selected even if
                 * historic data for the plant has changed.
                 */
                if (
                    !string.IsNullOrWhiteSpace(
                        selectedEquipment
                    )
                    &&
                    !list.Any(
                        x =>
                            string.Equals(
                                x,
                                selectedEquipment.Trim(),
                                StringComparison.OrdinalIgnoreCase
                            )
                    )
                )
                {
                    list.Insert(
                        0,
                        selectedEquipment.Trim()
                    );
                }

                return list
                    .OrderBy(x => x)
                    .ToList();
            }
            catch
            {
                return list;
            }
        }


        public List<string> GetMaintenanceSteelMakingEquipmentList(
            string area,
            string selectedEquipment)
        {
            string areaName = (area ?? "").Trim().ToUpperInvariant();
            int areaId;
            switch (areaName)
            {
                case "EAF":
                    areaId = 2;
                    break;
                case "LF":
                    areaId = 3;
                    break;
                case "CCM":
                    areaId = 4;
                    break;
                default:
                    if (!int.TryParse(areaName, out areaId) || areaId <= 0)
                    {
                        areaId = 0;
                    }
                    break;
            }

            var equipment = new List<string>();
            if (areaName.Length > 0)
            {
                DataTable rows = new DBHelper().GetTableFromQuery(@"
                    SELECT [Description]
                    FROM [Production_Solb].[dbo].[SMPDelayEquipments]
                    WHERE [StatusID] = 1
                      AND UPPER(LTRIM(RTRIM(CONVERT(nvarchar(100), [PlantArea])))) IN (
                          @AreaName,
                          CASE WHEN @AreaID > 0 THEN CONVERT(nvarchar(11), @AreaID) END,
                          CASE @AreaID WHEN 2 THEN N'EAF' WHEN 3 THEN N'LF' WHEN 4 THEN N'CCM' END
                      )",
                    new SqlParameter("@AreaName", SqlDbType.NVarChar, 100) { Value = areaName },
                    new SqlParameter("@AreaID", SqlDbType.Int) { Value = areaId });

                equipment.AddRange(rows.Rows.Cast<DataRow>()
                    .Select(row => Convert.ToString(row["Description"]).Trim())
                    .Where(description => description.Length > 0));
            }

            if (!string.IsNullOrWhiteSpace(selectedEquipment))
            {
                equipment.Insert(0, selectedEquipment.Trim());
            }

            return equipment.Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(description => description)
                .ToList();
        }

        public List<KeyValuePair<int, string>> GetActiveSmpEquipmentAreas()
        {
            return new DBHelper().GetTableFromQuery(@"
                SELECT AreaID, [Description] FROM dbo.SMPPlantArea
                WHERE StatusID = 1 ORDER BY AreaID;").Rows.Cast<DataRow>()
                .Select(row => new KeyValuePair<int, string>(Convert.ToInt32(row["AreaID"]),
                    Convert.ToString(row["Description"]))).ToList();
        }

        public int AddSmpEquipment(int areaId, string description, string createdBy)
        {
            return Convert.ToInt32(DBHelper.ExecuteScalar(@"
                IF NOT EXISTS (SELECT 1 FROM dbo.SMPPlantArea WHERE AreaID = @AreaID AND StatusID = 1)
                BEGIN
                    SELECT -1;
                    RETURN;
                END;

                INSERT dbo.SMPDelayEquipments (PlantArea, [Description], StatusID, CreatedBy, CreatedDate)
                SELECT CONVERT(nvarchar(11), @AreaID), @Description, 1, @CreatedBy, GETDATE()
                WHERE NOT EXISTS
                (
                    SELECT 1 FROM dbo.SMPDelayEquipments WITH (UPDLOCK, HOLDLOCK)
                    WHERE StatusID = 1
                      AND UPPER(LTRIM(RTRIM(PlantArea))) IN
                          (CONVERT(nvarchar(11), @AreaID),
                           CASE @AreaID WHEN 2 THEN N'EAF' WHEN 3 THEN N'LF' WHEN 4 THEN N'CCM' END)
                      AND UPPER(LTRIM(RTRIM([Description]))) = UPPER(@Description)
                );

                SELECT CONVERT(int, ISNULL(SCOPE_IDENTITY(), 0));",
                CommandType.Text,
                new SqlParameter("@AreaID", SqlDbType.Int) { Value = areaId },
                new SqlParameter("@Description", SqlDbType.NVarChar, 250) { Value = description },
                new SqlParameter("@CreatedBy", SqlDbType.NVarChar, 50) { Value = createdBy }));
        }

        public string GetUpdatedSmpDelayEquipment(int delayId)
        {
            return DBHelper.ExecuteScalar(@"
                SELECT NULLIF(LTRIM(RTRIM(UpdatedEquipment)), N'')
                FROM dbo.SMPDelayDaywise
                WHERE ID = @DelayID;",
                CommandType.Text,
                new SqlParameter("@DelayID", SqlDbType.Int) { Value = delayId }) as string;
        }


        public Dictionary<int, string> GetUpdatedSmpDelayEquipmentByDate(DateTime fromDate, DateTime toDate)
        {
            return new DBHelper().GetTableFromQuery(@"
                SELECT ID, LTRIM(RTRIM(UpdatedEquipment)) AS UpdatedEquipment
                FROM dbo.SMPDelayDaywise
                WHERE ProductionDate >= @FromDate
                  AND ProductionDate < DATEADD(day, 1, @ToDate)
                  AND NULLIF(LTRIM(RTRIM(UpdatedEquipment)), N'') IS NOT NULL;",
                new SqlParameter("@FromDate", SqlDbType.Date) { Value = fromDate.Date },
                new SqlParameter("@ToDate", SqlDbType.Date) { Value = toDate.Date })
                .Rows.Cast<DataRow>()
                .ToDictionary(row => (int)row["ID"], row => (string)row["UpdatedEquipment"]);
        }


        public bool UpdateSmpDelayEquipment(int delayId, string description, string updatedBy)
        {
            return DBHelper.ExecuteNonQuery(@"
                UPDATE dbo.SMPDelayDaywise
                SET UpdatedEquipment = @Description, UpdatedBy = @UpdatedBy, UpdatedDate = GETDATE()
                WHERE ID = @DelayID AND ISNULL(StatusID, 1) = 1;",
                CommandType.Text,
                new SqlParameter("@DelayID", SqlDbType.Int) { Value = delayId },
                new SqlParameter("@Description", SqlDbType.NVarChar, 250) { Value = description },
                new SqlParameter("@UpdatedBy", SqlDbType.NVarChar, 50) { Value = updatedBy }) > 0;
        }

        public int UpdateDelayEquipment(
            int delayID,
            string equipments,
            string updatedBy)
        {
            try
            {
                SqlParameter[] parameters =
                {
            new SqlParameter(
                "@DelayID",
                SqlDbType.Int
            )
            {
                Value = delayID
            },

            new SqlParameter(
                "@Equipments",
                SqlDbType.NVarChar,
                250
            )
            {
                Value =
                    string.IsNullOrWhiteSpace(
                        equipments
                    )
                        ? (object)DBNull.Value
                        : equipments.Trim()
            },

            new SqlParameter(
                "@UpdatedBy",
                SqlDbType.NVarChar,
                100
            )
            {
                Value =
                    string.IsNullOrWhiteSpace(
                        updatedBy
                    )
                        ? (object)DBNull.Value
                        : updatedBy.Trim()
            }
        };

                DataTable dt =
                    new DBHelper().GetTableFromSP(
                        "sp_UpdateMaintenanceDelayEquipment",
                        parameters
                    );

                if (
                    dt != null
                    && dt.Rows.Count > 0
                    && dt.Columns.Contains(
                        "AffectedRows"
                    )
                    && dt.Rows[0]["AffectedRows"] != DBNull.Value
                )
                {
                    return Convert.ToInt32(
                        dt.Rows[0]["AffectedRows"]
                    );
                }

                return 0;
            }
            catch
            {
                return 0;
            }
        }

        // Add this method INSIDE DelayCounterMeasureRepository

        public List<AgencyReportSummary> GetSmpAgencyReportSummary(DateTime? from, DateTime? to, string status)
        {
            var rows = DBHelper.ExecuteDataTable("sp_GetSMPAgencyReportSummary", CommandType.StoredProcedure, new[] {
                new SqlParameter("@FromDate", SqlDbType.Date) { Value = (object)from ?? DBNull.Value },
                new SqlParameter("@ToDate", SqlDbType.Date) { Value = (object)to ?? DBNull.Value },
                new SqlParameter("@Status", SqlDbType.NVarChar, 50) { Value = (object)status ?? DBNull.Value }
            });
            return rows.Rows.Cast<DataRow>().Select(row => new AgencyReportSummary {
                Agency = (string)row["Agency"], OpenCount = (int)row["OpenCount"],
                InProgressCount = (int)row["InProgressCount"], ClosedCount = (int)row["ClosedCount"],
                UnrecordedCount = (int)row["UnrecordedCount"], TotalCount = (int)row["TotalCount"]
            }).ToList();
        }

        public List<CounterMeasureFollowupVM> GetFollowupTracker(
            DateTime? fromDate,
            DateTime? toDate,
            string plant,
            string status)
        {
            try
            {
                List<CounterMeasureFollowupVM> list =
                    new List<CounterMeasureFollowupVM>();

                SqlParameter[] parameters =
                {
            new SqlParameter(
                "@FromDate",
                SqlDbType.Date
            )
            {
                Value =
                    fromDate.HasValue
                        ? (object)fromDate.Value.Date
                        : DBNull.Value
            },

            new SqlParameter(
                "@ToDate",
                SqlDbType.Date
            )
            {
                Value =
                    toDate.HasValue
                        ? (object)toDate.Value.Date
                        : DBNull.Value
            },

            new SqlParameter(
                "@Plant",
                SqlDbType.NVarChar,
                50
            )
            {
                Value =
                    string.IsNullOrWhiteSpace(plant)
                        ? (object)DBNull.Value
                        : plant.Trim()
            },

            new SqlParameter(
                "@Status",
                SqlDbType.NVarChar,
                50
            )
            {
                Value =
                    string.IsNullOrWhiteSpace(status)
                        ? (object)DBNull.Value
                        : status.Trim()
            }
        };

                DataSet result = DBHelper.ExecuteDataSet(@"
                    EXEC dbo.sp_GetCounterMeasureFollowupTracker @FromDate, @ToDate, @Plant, @Status;
                    SELECT [ID], [SAPOrderNo] FROM dbo.DelayCounterMeasure
                    WHERE ISNULL([StatusID], 1) = 1 AND NULLIF(LTRIM(RTRIM([SAPOrderNo])), N'') IS NOT NULL;",
                    CommandType.Text, parameters);

                DataTable dt = result.Tables.Count > 0 ? result.Tables[0] : null;
                var sapOrders = result.Tables.Count > 1
                    ? result.Tables[1].Rows.Cast<DataRow>().ToDictionary(
                        row => GetInt(row, "ID"), row => GetString(row, "SAPOrderNo"))
                    : new Dictionary<int, string>();

                if (
                    dt == null ||
                    dt.Rows.Count == 0
                )
                {
                    return list;
                }

                foreach (DataRow row in dt.Rows)
                {
                    CounterMeasureFollowupVM item =
                        new CounterMeasureFollowupVM
                        {
                            SrNo =
                                row.Table.Columns.Contains("SrNo") &&
                                row["SrNo"] != DBNull.Value
                                    ? Convert.ToInt32(row["SrNo"])
                                    : 0,

                            DelayID =
                                row.Table.Columns.Contains("DelayID") &&
                                row["DelayID"] != DBNull.Value
                                    ? Convert.ToInt32(row["DelayID"])
                                    : 0,

                            FailureReportStatus = GetString(row, "FailureReportStatus"),
                            EvidenceForCompletion = GetString(row, "EvidenceForCompletion"),
                            SourceType = dt.Columns.Contains("SourceType") ? Convert.ToString(row["SourceType"]) : "",
                            AnalysisCode = dt.Columns.Contains("AnalysisCode") ? Convert.ToString(row["AnalysisCode"]) : "",
                            SAPBreakdownOrder = dt.Columns.Contains("SAPBreakdownOrder") ? Convert.ToString(row["SAPBreakdownOrder"]) : "",
                            ActionTaken = dt.Columns.Contains("ActionTaken") ? Convert.ToString(row["ActionTaken"]) : "",
                            ReasonForOccurrence = dt.Columns.Contains("ReasonForOccurrence") ? Convert.ToString(row["ReasonForOccurrence"]) : "",
                            DelayCode = dt.Columns.Contains("DelayCode") ? Convert.ToString(row["DelayCode"]) : "",
                            FailureReportPath = dt.Columns.Contains("FailureReportPath") ? Convert.ToString(row["FailureReportPath"]) : "",
                            FailureReportName = dt.Columns.Contains("FailureReportName") ? Convert.ToString(row["FailureReportName"]) : "",

                            DelayDate =
                                row.Table.Columns.Contains("DelayDate") &&
                                row["DelayDate"] != DBNull.Value
                                    ? (DateTime?)Convert.ToDateTime(row["DelayDate"])
                                    : null,

                            Plant =
                                row.Table.Columns.Contains("Plant") &&
                                row["Plant"] != DBNull.Value
                                    ? Convert.ToString(row["Plant"])
                                    : "",

                            Agency =
                                row.Table.Columns.Contains("Agency") &&
                                row["Agency"] != DBNull.Value
                                    ? Convert.ToString(row["Agency"])
                                    : "",

                            EquipmentName =
                                row.Table.Columns.Contains("EquipmentName") &&
                                row["EquipmentName"] != DBNull.Value
                                    ? Convert.ToString(row["EquipmentName"])
                                    : "",

                            DelayDescription =
                                row.Table.Columns.Contains("DelayDescription") &&
                                row["DelayDescription"] != DBNull.Value
                                    ? Convert.ToString(row["DelayDescription"])
                                    : "",

                            CounterMeasureID =
                                row.Table.Columns.Contains("CounterMeasureID") &&
                                row["CounterMeasureID"] != DBNull.Value
                                    ? Convert.ToInt32(row["CounterMeasureID"])
                                    : 0,

                            Countermeasure =
                                row.Table.Columns.Contains("Countermeasure") &&
                                row["Countermeasure"] != DBNull.Value
                                    ? Convert.ToString(row["Countermeasure"])
                                    : "",

                            SAPOrderNo = sapOrders.TryGetValue(GetInt(row, "CounterMeasureID"), out var sapOrder)
                                ? sapOrder : null,

                            SubOrderNumber =
                                row.Table.Columns.Contains("SubOrderNumber") &&
                                row["SubOrderNumber"] != DBNull.Value
                                    ? Convert.ToString(row["SubOrderNumber"])
                                    : "",

                            Responsible =
                                row.Table.Columns.Contains("Responsible") &&
                                row["Responsible"] != DBNull.Value
                                    ? Convert.ToString(row["Responsible"])
                                    : "",

                            TargetDate =
                                row.Table.Columns.Contains("TargetDate") &&
                                row["TargetDate"] != DBNull.Value
                                    ? (DateTime?)Convert.ToDateTime(row["TargetDate"])
                                    : null,

                            EvidenceAttachmentLink =
                                row.Table.Columns.Contains("EvidenceAttachmentLink") &&
                                row["EvidenceAttachmentLink"] != DBNull.Value
                                    ? Convert.ToString(row["EvidenceAttachmentLink"])
                                    : "",

                            EvidenceFileName =
                                row.Table.Columns.Contains("EvidenceFileName") &&
                                row["EvidenceFileName"] != DBNull.Value
                                    ? Convert.ToString(row["EvidenceFileName"])
                                    : "",

                            Status =
                                row.Table.Columns.Contains("Status") &&
                                row["Status"] != DBNull.Value
                                    ? Convert.ToString(row["Status"])
                                    : "",

                            ReasonForNotClosing =
                                row.Table.Columns.Contains("ReasonForNotClosing") &&
                                row["ReasonForNotClosing"] != DBNull.Value
                                    ? Convert.ToString(row["ReasonForNotClosing"])
                                    : ""
                        };

                    list.Add(item);
                }

                return list;
            }
            catch (Exception ex)
            {
                throw new Exception(
                    "Unable to load Counter Measure Follow-up Tracker.",
                    ex
                );
            }
        }

        public List<PlantDelayBLL> GetAllRMDelay(DateTime startDate, DateTime endDate, string shift)
        {
            try
            {
                var lst = new List<PlantDelayBLL>();

                SqlParameter[] p = new SqlParameter[]
                {
                    new SqlParameter("@StartDate", startDate),
                    new SqlParameter("@EndDate", endDate),
                    new SqlParameter("@Shift", shift)
                };

                _dt = (new DBHelper().GetTableFromSP)("sp_GetAllRMDelays", p);

                if (_dt != null && _dt.Rows.Count > 0)
                {
                    lst = JArray.Parse(JsonConvert.SerializeObject(_dt))
                                .ToObject<List<PlantDelayBLL>>();
                }

                return lst;
            }
            catch
            {
                return new List<PlantDelayBLL>();
            }
        }

        public List<PlantDelayBLL> GetMaintenanceRecords(
            DateTime? fromDate,
            DateTime? toDate,
            string plant,
            string delayType,
            string agency,
            bool isExport)
        {
            SqlParameter[] parameters =
            {
        new SqlParameter(
            "@FromDate",
            SqlDbType.Date
        )
        {
            Value =
                fromDate.HasValue
                    ? (object)fromDate.Value.Date
                    : DBNull.Value
        },

        new SqlParameter(
            "@ToDate",
            SqlDbType.Date
        )
        {
            Value =
                toDate.HasValue
                    ? (object)toDate.Value.Date
                    : DBNull.Value
        },

new SqlParameter(
    "@Area",
    SqlDbType.NVarChar,
    -1
)
{
    Value =
        string.IsNullOrWhiteSpace(plant)
            ? (object)DBNull.Value
            : plant
},

        new SqlParameter(
            "@Agency",
            SqlDbType.NVarChar,
            -1
        )
        {
            Value =
                string.IsNullOrWhiteSpace(agency)
                    ? (object)DBNull.Value
                    : agency
        },

        new SqlParameter(
            "@DelayType",
            SqlDbType.NVarChar,
            -1
        )
        {
            Value =
                string.IsNullOrWhiteSpace(delayType)
                    ? (object)DBNull.Value
                    : delayType
        },

        new SqlParameter(
            "@IsExport",
            SqlDbType.Bit
        )
        {
            Value = isExport
        }
    };

            DataTable dt =
                DBHelper.ExecuteDataTable(
                    "sp_GetMaintenanceRecords",
                    CommandType.StoredProcedure,
                    parameters
                );

            var list =
                new List<PlantDelayBLL>();

            if (dt == null ||
                dt.Rows.Count == 0)
            {
                return list;
            }

            foreach (DataRow row in dt.Rows)
            {
                list.Add(
                    new PlantDelayBLL
                    {
                        ID =
                            GetInt(
                                row,
                                "ID"
                            ),

                        Date =
                            GetNullableDate(
                                row,
                                "Date"
                            ),

                        Plant =
                            GetString(
                                row,
                                "Plant"
                            ),

                        ProductSize =
                            GetString(
                                row,
                                "ProductSize"
                            ),

                        Area =
                            GetString(
                                row,
                                "Area"
                            ),

                        Shift =
                            GetString(
                                row,
                                "Shift"
                            ),

                        StartTime =
                            GetNullableTimeSpan(
                                row,
                                "StartTime"
                            ),

                        EndTime =
                            GetNullableTimeSpan(
                                row,
                                "EndTime"
                            ),

                        TotalDuration =
                            GetNullableInt(
                                row,
                                "TotalDuration"
                            ),

                        DelayType =
                            GetString(
                                row,
                                "DelayType"
                            ),

                        AgencyName =
                            GetString(
                                row,
                                "AgencyName"
                            ),

                        Delaycode =
                            GetString(
                                row,
                                "DelayCode"
                            ),

                        Equipments =
                            GetString(
                                row,
                                "Equipments"
                            ),

                        DelayDescription =
                            GetString(
                                row,
                                "DelayDescription"
                            ),

                        ReasonForOccurence =
                            GetString(
                                row,
                                "ReasonForOccurence"
                            ),

                        ActionTaken =
                            GetString(
                                row,
                                "ActionTaken"
                            ),

                        LastPMDate =
                            GetNullableDate(
                                row,
                                "LastPMDate"
                            ),

                        FailureReportStatus =
                            GetString(
                                row,
                                "FailureReportStatus"
                            ),

                        IncreaseMTBF =
                            GetString(
                                row,
                                "IncreaseMTBF"
                            ),

                        IncreaseMTBF1 =
                            GetString(
                                row,
                                "IncreaseMTBF1"
                            ),

                        DecreaseMTTR =
                            GetString(
                                row,
                                "DecreaseMTTR"
                            ),

                        DecreaseMTTR1 =
                            GetString(
                                row,
                                "DecreaseMTTR1"
                            ),

                        SAPBreakdownOrder =
                            GetString(
                                row,
                                "SAPBreakdownOrder"
                            ),

                        FailureCategory1Component =
                            GetString(
                                row,
                                "FailureCategory1Component"
                            ),

                        FailureCategory2RootCause =
                            GetString(
                                row,
                                "FailureCategory2RootCause"
                            )
                    }
                );
            }

            return list;
        }


        // =========================================================
        // TAB SOURCE ROUTING
        // SteelMaking -> SMPDelayDaywise
        // RollingMill -> PlantDelay
        // =========================================================

        public List<PlantDelayBLL> GetMaintenanceRecordsBySource(
            DateTime? fromDate,
            DateTime? toDate,
            string source,
            string plantOrArea,
            string delayType,
            string agency,
            bool isExport)
        {
            SqlParameter[] parameters =
            {
                new SqlParameter(
                    "@FromDate",
                    SqlDbType.Date
                )
                {
                    Value =
                        fromDate.HasValue
                            ? (object)fromDate.Value.Date
                            : DBNull.Value
                },

                new SqlParameter(
                    "@ToDate",
                    SqlDbType.Date
                )
                {
                    Value =
                        toDate.HasValue
                            ? (object)toDate.Value.Date
                            : DBNull.Value
                },

                new SqlParameter(
                    "@Source",
                    SqlDbType.NVarChar,
                    50
                )
                {
                    Value =
                        string.IsNullOrWhiteSpace(source)
                            ? (object)DBNull.Value
                            : source.Trim()
                },

                new SqlParameter(
                    "@PlantOrArea",
                    SqlDbType.NVarChar,
                    -1
                )
                {
                    Value =
                        string.IsNullOrWhiteSpace(plantOrArea)
                            ? (object)DBNull.Value
                            : plantOrArea.Trim()
                },

                new SqlParameter(
                    "@Agency",
                    SqlDbType.NVarChar,
                    -1
                )
                {
                    Value =
                        string.IsNullOrWhiteSpace(agency)
                            ? (object)DBNull.Value
                            : agency.Trim()
                },

                new SqlParameter(
                    "@DelayType",
                    SqlDbType.NVarChar,
                    -1
                )
                {
                    Value =
                        string.IsNullOrWhiteSpace(delayType)
                            ? (object)DBNull.Value
                            : delayType.Trim()
                },

                new SqlParameter(
                    "@IsExport",
                    SqlDbType.Bit
                )
                {
                    Value =
                        isExport
                }
            };


            DataTable dt =
                DBHelper.ExecuteDataTable(
                    "sp_GetMaintenanceRecordsBySource",
                    CommandType.StoredProcedure,
                    parameters
                );


            var list =
                new List<PlantDelayBLL>();


            if (
                dt == null ||
                dt.Rows.Count == 0
            )
            {
                return list;
            }


            foreach (DataRow row in dt.Rows)
            {
                list.Add(
                    new PlantDelayBLL
                    {
                        ID =
                            GetInt(
                                row,
                                "ID"
                            ),

                        Date =
                            GetNullableDate(
                                row,
                                "Date"
                            ),

                        Plant =
                            GetString(
                                row,
                                "Plant"
                            ),

                        ProductSize =
                            GetString(
                                row,
                                "ProductSize"
                            ),

                        Area =
                            GetString(
                                row,
                                "Area"
                            ),

                        Shift =
                            GetString(
                                row,
                                "Shift"
                            ),

                        StartTime =
                            GetNullableTimeSpan(
                                row,
                                "StartTime"
                            ),

                        EndTime =
                            GetNullableTimeSpan(
                                row,
                                "EndTime"
                            ),

                        TotalDuration =
                            GetNullableInt(
                                row,
                                "TotalDuration"
                            ),

                        DelayType =
                            GetString(
                                row,
                                "DelayType"
                            ),

                        AgencyName =
                            GetString(
                                row,
                                "AgencyName"
                            ),

                        Delaycode =
                            GetString(
                                row,
                                "DelayCode"
                            ),

                        Equipments =
                            GetString(
                                row,
                                "Equipments"
                            ),

                        DelayDescription =
                            GetString(
                                row,
                                "DelayDescription"
                            ),

                        ReasonForOccurence =
                            GetString(
                                row,
                                "ReasonForOccurence"
                            ),

                        ActionTaken =
                            GetString(
                                row,
                                "ActionTaken"
                            ),

                        LastPMDate =
                            GetNullableDate(
                                row,
                                "LastPMDate"
                            ),

                        FailureReportStatus =
                            GetString(
                                row,
                                "FailureReportStatus"
                            ),

                        IncreaseMTBF =
                            GetString(
                                row,
                                "IncreaseMTBF"
                            ),

                        IncreaseMTBF1 =
                            GetString(
                                row,
                                "IncreaseMTBF1"
                            ),

                        DecreaseMTTR =
                            GetString(
                                row,
                                "DecreaseMTTR"
                            ),

                        DecreaseMTTR1 =
                            GetString(
                                row,
                                "DecreaseMTTR1"
                            ),

                        SAPBreakdownOrder =
                            GetString(
                                row,
                                "SAPBreakdownOrder"
                            ),

                        FailureCategory1Component =
                            GetString(
                                row,
                                "FailureCategory1Component"
                            ),

                        FailureCategory2RootCause =
                            GetString(
                                row,
                                "FailureCategory2RootCause"
                            )
                    }
                );
            }


            return list;
        }


        public List<PlantDelayBLL> GetSmpDaywiseDelays(DateTime? fromDate, DateTime? toDate, int? id = null)
        {
            const string query = @"
SELECT ID, ProductionDate AS [Date], DelayCode AS Delaycode, Plant, Area, ShiftGroup AS Shift,
    DelayStart AS StartTime, DelayFinish AS EndTime, TotalMinutes AS TotalDuration,
    Agency AS AgencyName, AgencyCode, Equipment AS Equipments, Team, ShiftIncharge, HotOut,
    COALESCE(DelayType, (SELECT TOP 1 A.DelayType FROM dbo.DelayAgency A
        WHERE A.StatusID = 1 AND A.AgencyCode = D.AgencyCode ORDER BY A.AgencyID)) AS DelayType,
    Component, Reason, DelayDescription, ReasonForOccurrence AS ReasonForOccurence,
    ActionTaken, ISNULL(StatusID, 1) AS StatusID, CreatedBy, CreatedDate
FROM dbo.SMPDelayDaywise D
WHERE ISNULL(StatusID, 1) = 1
  AND ((@ID IS NOT NULL AND ID = @ID)
       OR (@ID IS NULL AND ProductionDate >= @FromDate AND ProductionDate < DATEADD(day, 1, @ToDate)))
ORDER BY ProductionDate DESC, ID DESC;";

            var rows = new DBHelper().GetTableFromQuery(query,
                new SqlParameter("@FromDate", SqlDbType.Date) { Value = (object)fromDate?.Date ?? DBNull.Value },
                new SqlParameter("@ToDate", SqlDbType.Date) { Value = (object)toDate?.Date ?? DBNull.Value },
                new SqlParameter("@ID", SqlDbType.Int) { Value = (object)id ?? DBNull.Value });

            return JsonConvert.DeserializeObject<List<PlantDelayBLL>>(JsonConvert.SerializeObject(rows));
        }

        public string InsertSmpDaywiseDelay(PlantDelayBLL data, int? existingId = null)
        {
            if (data == null || !data.Date.HasValue || !IsSmpClockTime(data.StartTime) || !IsSmpClockTime(data.EndTime))
                throw new ArgumentException("Production date, start time and end time are required.");

            var duration = data.EndTime.Value - data.StartTime.Value;
            if (duration < TimeSpan.Zero)
                duration += TimeSpan.FromDays(1);

            // Lock the same counter as the SMP daywise Excel import.
            const string query = @"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @NextNumber int;
SELECT @NextNumber = ISNULL(MAX(CASE
    WHEN DelayCode LIKE N'SS-SMP-%' AND SUBSTRING(DelayCode, 8, 50) <> N''
      AND SUBSTRING(DelayCode, 8, 50) NOT LIKE N'%[^0-9]%'
    THEN CONVERT(int, SUBSTRING(DelayCode, 8, 50)) END), 0) + 1
FROM dbo.SMPDelayDaywise WITH (UPDLOCK, HOLDLOCK);
IF EXISTS (
    SELECT 1
    FROM dbo.SMPDelayDaywise WITH (UPDLOCK, HOLDLOCK)
    WHERE ProductionDate >= @Date AND ProductionDate < DATEADD(day, 1, @Date)
      AND (@EditID IS NULL OR ID <> @EditID)
      AND ISNULL(StatusID, 1) = 1
      AND UPPER(LTRIM(RTRIM(ISNULL(Area, N'')))) = UPPER(ISNULL(@Area, N''))
      AND UPPER(LTRIM(RTRIM(ISNULL(Equipment, N'')))) = UPPER(ISNULL(@Equipment, N''))
      AND UPPER(LTRIM(RTRIM(ISNULL(DelayDescription, N'')))) = UPPER(ISNULL(@Description, N''))
)
BEGIN
    COMMIT TRANSACTION;
    SELECT CAST(NULL AS nvarchar(50)) AS DelayCode;
    RETURN;
END;

IF @EditID IS NOT NULL
BEGIN
    UPDATE dbo.SMPDelayDaywise
    SET ProductionDate = @Date, Area = @Area, ShiftGroup = @Shift,
        DelayStart = @Start, DelayFinish = @Finish, TotalMinutes = @Minutes,
        Agency = @Agency, AgencyCode = @AgencyCode, Equipment = @Equipment,
        Team = @Team, ShiftIncharge = @ShiftIncharge, HotOut = @HotOut,
        DelayType = @DelayType, Component = @Component, Reason = @Reason,
        DelayDescription = @Description, ReasonForOccurrence = @Occurrence,
        ActionTaken = @ActionTaken, UpdatedBy = @CreatedBy, UpdatedDate = GETDATE()
    WHERE ID = @EditID AND ISNULL(StatusID, 1) = 1;

    DECLARE @Affected int = @@ROWCOUNT;
    COMMIT TRANSACTION;
    SELECT CASE WHEN @Affected = 1 THEN COALESCE(NULLIF(DelayCode, N''), CONVERT(nvarchar(50), @EditID)) ELSE N'' END AS DelayCode
    FROM (SELECT 1 AS ResultRow) R
    LEFT JOIN dbo.SMPDelayDaywise D ON D.ID = @EditID;
    RETURN;
END;


DECLARE @DelayCode nvarchar(50);
SET @DelayCode = N'SS-SMP-' + CASE WHEN @NextNumber < 1000
    THEN RIGHT(N'000' + CONVERT(nvarchar(20), @NextNumber), 3)
    ELSE CONVERT(nvarchar(20), @NextNumber) END;

INSERT dbo.SMPDelayDaywise
    (DelayCode, ProductionDate, Plant, Area, ShiftGroup, DelayStart, DelayFinish, TotalMinutes,
     Agency, AgencyCode, Equipment, Team, ShiftIncharge, HotOut, DelayType, Component, Reason,
     DelayDescription, ReasonForOccurrence, ActionTaken, StatusID, CreatedBy, CreatedDate)
VALUES
    (@DelayCode, @Date, N'Steel Making', @Area, @Shift, @Start, @Finish, @Minutes,
     @Agency, @AgencyCode, @Equipment, @Team, @ShiftIncharge, @HotOut, @DelayType, @Component, @Reason,
     @Description, @Occurrence, @ActionTaken, 1, @CreatedBy, GETDATE());

COMMIT TRANSACTION;
SELECT @DelayCode AS DelayCode;";

            var rows = new DBHelper().GetTableFromQuery(query,
                new SqlParameter("@EditID", SqlDbType.Int) { Value = (object)existingId ?? DBNull.Value },
                new SqlParameter("@Date", SqlDbType.Date) { Value = data.Date.Value.Date },
                SmpDelayText("@Area", data.Area), SmpDelayText("@Shift", data.Shift),
                new SqlParameter("@Start", SqlDbType.Time) { Value = data.StartTime.Value },
                new SqlParameter("@Finish", SqlDbType.Time) { Value = data.EndTime.Value },
                new SqlParameter("@Minutes", SqlDbType.Int) { Value = (int)duration.TotalMinutes },
                SmpDelayText("@Agency", data.AgencyName), SmpDelayText("@AgencyCode", data.AgencyCode),
                SmpDelayText("@Equipment", data.Equipments), SmpDelayText("@Team", data.Team),
                SmpDelayText("@ShiftIncharge", data.ShiftIncharge),
                new SqlParameter("@HotOut", SqlDbType.Int) { Value = (object)data.HotOut ?? DBNull.Value },
                SmpDelayText("@DelayType", data.DelayType), SmpDelayText("@Component", data.Component),
                SmpDelayText("@Reason", data.Reason), SmpDelayText("@Description", data.DelayDescription),
                SmpDelayText("@Occurrence", data.ReasonForOccurence),
                SmpDelayText("@ActionTaken", data.ActionTaken), SmpDelayText("@CreatedBy", data.CreatedBy));

            return rows.Rows[0].Field<string>("DelayCode");
        }

        public bool DeleteSmpDaywiseDelay(int id, string updatedBy)
        {
            var rows = new DBHelper().GetTableFromQuery(@"
UPDATE dbo.SMPDelayDaywise
SET StatusID = 3, UpdatedBy = @UpdatedBy, UpdatedDate = GETDATE()
WHERE ID = @ID AND ISNULL(StatusID, 1) = 1;
SELECT @@ROWCOUNT AS Affected;",
                new SqlParameter("@ID", SqlDbType.Int) { Value = id }, SmpDelayText("@UpdatedBy", updatedBy));
            return Convert.ToInt32(rows.Rows[0]["Affected"]) == 1;
        }

        private static SqlParameter SmpDelayText(string name, string value)
        {
            return new SqlParameter(name, SqlDbType.NVarChar, -1)
            {
                Value = string.IsNullOrWhiteSpace(value) ? (object)DBNull.Value : value.Trim()
            };
        }

        private static bool IsSmpClockTime(TimeSpan? value)
        {
            return value.HasValue && value.Value >= TimeSpan.Zero && value.Value < TimeSpan.FromDays(1);
        }

        public List<PlantDelayBLL> GetAllDelay(
    DateTime fromDate,
    DateTime toDate)
        {
            try
            {
                List<PlantDelayBLL> list =
                    new List<PlantDelayBLL>();

                SqlParameter[] parameters =
                {
            new SqlParameter(
                "@FromDate",
                SqlDbType.Date
            )
            {
                Value = fromDate.Date
            },

            new SqlParameter(
                "@ToDate",
                SqlDbType.Date
            )
            {
                Value = toDate.Date
            }
        };

                _dt =
                    new DBHelper()
                        .GetTableFromSP(
                            "sp_GetAllSMPPlantDelays",
                            parameters
                        );

                if (
                    _dt != null &&
                    _dt.Rows.Count > 0
                )
                {
                    list =
                        JArray
                            .Parse(
                                Newtonsoft.Json
                                    .JsonConvert
                                    .SerializeObject(
                                        _dt
                                    )
                            )
                            .ToObject<
                                List<PlantDelayBLL>
                            >();
                }

                return list;
            }
            catch (Exception ex)
            {
                throw;
            }
        }

        public List<PlantDelayBLL> GetAllAgency()
        {
            try
            {
                var lst = new List<PlantDelayBLL>();

                DataTable agencyRows = new DBHelper().GetTableFromSP("sp_GetAllDelayAgency");
                if (agencyRows != null)
                {
                    if (agencyRows.Rows.Count > 0)
                    {
                        lst = JArray.Parse(Newtonsoft.Json.JsonConvert.SerializeObject(agencyRows)).ToObject<List<PlantDelayBLL>>();
                    }
                }

                return lst;
            }
            catch (Exception ex)
            {
                return null;
            }
        }

        public List<DelayEquipmentBLL> GetEquipmentsByArea(
            string areaId)
        {
            var list =
                new List<DelayEquipmentBLL>();

            try
            {
                SqlParameter[] parameters =
                {
            new SqlParameter(
                "@AreaID",
                SqlDbType.NVarChar
            )
            {
                Value = areaId
            }
        };

                DataTable dt =
                    (new DBHelper())
                        .GetTableFromSP(
                            "sp_GetSMPDelayEquipmentsByArea",
                            parameters
                        );

                if (
                    dt == null ||
                    dt.Rows.Count == 0
                )
                {
                    return list;
                }

                foreach (DataRow row in dt.Rows)
                {
                    list.Add(
                        new DelayEquipmentBLL
                        {
                            ID =
                                row.Table.Columns.Contains("ID") &&
                                row["ID"] != DBNull.Value
                                    ? Convert.ToInt32(
                                        row["ID"]
                                    )
                                    : 0,

                            PlantArea =
                                row.Table.Columns.Contains("PlantArea") &&
                                row["PlantArea"] != DBNull.Value
                                    ? Convert.ToString(
                                        row["PlantArea"]
                                    )
                                    : "",

                            Code =
                                row.Table.Columns.Contains("Code")
                                    ? Convert.ToString(
                                        row["Code"]
                                    )
                                    : "",

                            Description =
                                row.Table.Columns.Contains("Description")
                                    ? Convert.ToString(
                                        row["Description"]
                                    )
                                    : "",

                            LocationName =
                                row.Table.Columns.Contains("LocationName")
                                    ? Convert.ToString(
                                        row["LocationName"]
                                    )
                                    : ""
                        }
                    );
                }

                return list;
            }
            catch (Exception ex)
            {
                // Replace with your application logger.
                // Logger.Error(ex);

                throw new Exception(
                    "Unable to load equipment by area.",
                    ex
                );
            }
        }


        /*
            Optional: keep this method when all equipment is needed.
        */
        public List<DelayEquipmentBLL> GetAllEquipments()
        {
            var list =
                new List<DelayEquipmentBLL>();

            try
            {
                DataTable dt =
                    (new DBHelper())
                        .GetTableFromSP(
                            "sp_GetSMPDelayEquipments"
                        );

                if (
                    dt == null ||
                    dt.Rows.Count == 0
                )
                {
                    return list;
                }

                foreach (DataRow row in dt.Rows)
                {
                    list.Add(
                        new DelayEquipmentBLL
                        {
                            ID =
                                row.Table.Columns.Contains("ID") &&
                                row["ID"] != DBNull.Value
                                    ? Convert.ToInt32(
                                        row["ID"]
                                    )
                                    : 0,

                            PlantArea =
                                row.Table.Columns.Contains("PlantArea") &&
                                row["PlantArea"] != DBNull.Value
                                    ? Convert.ToString(
                                        row["PlantArea"]
                                    )
                                    : "",

                            Code =
                                row.Table.Columns.Contains("Code")
                                    ? Convert.ToString(
                                        row["Code"]
                                    )
                                    : "",

                            Description =
                                row.Table.Columns.Contains("Description")
                                    ? Convert.ToString(
                                        row["Description"]
                                    )
                                    : "",

                            LocationName =
                                row.Table.Columns.Contains("LocationName")
                                    ? Convert.ToString(
                                        row["LocationName"]
                                    )
                                    : ""
                        }
                    );
                }

                return list;
            }
            catch (Exception ex)
            {
                throw new Exception(
                    "Unable to load equipment.",
                    ex
                );
            }
        }

        public List<DelayEquipmentBLL> GetAllRMEquipments()
        {
            try
            {
                var lst = new List<DelayEquipmentBLL>();

                SqlParameter[] p = new SqlParameter[0];

                _dt = (new DBHelper().GetTableFromSP)("sp_GetRMDelayEquipments");
                if (_dt != null)
                {
                    if (_dt.Rows.Count > 0)
                    {
                        lst = JArray.Parse(Newtonsoft.Json.JsonConvert.SerializeObject(_dt)).ToObject<List<DelayEquipmentBLL>>();
                    }
                }

                return lst;
            }
            catch (Exception ex)
            {
                return null;
            }
        }

        public List<DelayComponentBLL> GetAllComponent()
        {
            try
            {
                var lst = new List<DelayComponentBLL>();

                SqlParameter[] p = new SqlParameter[0];

                _dt = (new DBHelper().GetTableFromSP)("sp_GetDelayComponents");
                if (_dt != null)
                {
                    if (_dt.Rows.Count > 0)
                    {
                        lst = JArray.Parse(Newtonsoft.Json.JsonConvert.SerializeObject(_dt)).ToObject<List<DelayComponentBLL>>();
                    }
                }

                return lst;
            }
            catch (Exception ex)
            {
                return null;
            }
        }

        public int Insert(PlantDelayBLL data)
        {
            try
            {
                int rtn = 0;
                SqlParameter[] p = new SqlParameter[24];

                TimeSpan duration = (TimeSpan)(data.EndTime - data.StartTime);

                // ✅ Midnight crossing fix
                // Example: 11:30 PM to 12:30 AM = 60 minutes
                if (duration.TotalMinutes < 0)
                {
                    duration = duration.Add(TimeSpan.FromDays(1));
                }

                if (data.Area == "2")
                {
                    data.Area = "EAF";
                    data.Plant = "Steel Making";
                }
                else if (data.Area == "3")
                {
                    data.Area = "LF";
                    data.Plant = "Steel Making";
                }
                else if (data.Area == "4")
                {
                    data.Area = "CCM";
                    data.Plant = "Steel Making";
                }


                p[0] = new SqlParameter("@Date", data.Date);
                p[1] = new SqlParameter("@Plant", data.Plant);
                p[2] = new SqlParameter("@Area", data.Area);
                p[3] = new SqlParameter("@Shift", data.Shift);
                p[4] = new SqlParameter("@Team", data.Team);
                p[5] = new SqlParameter("@ShiftIncharge", data.ShiftIncharge);
                p[6] = new SqlParameter("@StartTime", data.StartTime);
                p[7] = new SqlParameter("@EndTime", data.EndTime);
                p[8] = new SqlParameter("@TotalDuration", duration.TotalMinutes);
                p[9] = new SqlParameter("@Cobbles", data.Cobble);
                p[10] = new SqlParameter("@HotOut", data.HotOut);
                p[11] = new SqlParameter("@DelayType", data.DelayType);
                p[12] = new SqlParameter("@AgencyName", data.AgencyName);
                p[13] = new SqlParameter("@AgencyCode", data.AgencyCode);
                p[14] = new SqlParameter("@Component", data.Component);
                p[15] = new SqlParameter("@Equipments", data.Equipments);
                p[16] = new SqlParameter("@Reason", data.Reason);
                p[17] = new SqlParameter("@DelayDescription", data.DelayDescription);
                p[18] = new SqlParameter("@ReasonOccurence", data.ReasonForOccurence);
                p[19] = new SqlParameter("@ActionTaken", data.ActionTaken);
                p[20] = new SqlParameter("@StatusID", data.StatusID);
                p[21] = new SqlParameter("@CreatedBy", data.CreatedBy);
                p[22] = new SqlParameter("@CreatedDate", data.CreatedDate);
                p[23] = new SqlParameter("@Delaycode", data.Delaycode);

                rtn = (new DBHelper().ExecuteNonQueryReturn)("sp_InsertDelays", p);
                return rtn;
            }
            catch (Exception ex)
            {
                return 0;
            }
        }

        public int Update(
    PlantDelayBLL model)
        {
            if (model == null || model.ID <= 0)
            {
                return 0;
            }

            SqlParameter[] parameters =
            {
        new SqlParameter(
            "@ID",
            SqlDbType.Int
        )
        {
            Value = model.ID
        },

        new SqlParameter(
            "@Date",
            SqlDbType.DateTime
        )
        {
            Value =
                model.Date.HasValue
                    ? (object)model.Date.Value
                    : DBNull.Value
        },

        new SqlParameter(
            "@Plant",
            SqlDbType.NVarChar,
            100
        )
        {
            Value =
                string.IsNullOrWhiteSpace(model.Plant)
                    ? (object)DBNull.Value
                    : model.Plant.Trim()
        },

        new SqlParameter(
            "@Area",
            SqlDbType.NVarChar,
            100
        )
        {
            Value =
                string.IsNullOrWhiteSpace(model.Area)
                    ? (object)DBNull.Value
                    : model.Area.Trim()
        },

        new SqlParameter(
            "@Shift",
            SqlDbType.NVarChar,
            50
        )
        {
            Value =
                string.IsNullOrWhiteSpace(model.Shift)
                    ? (object)DBNull.Value
                    : model.Shift.Trim()
        },

        new SqlParameter(
            "@Team",
            SqlDbType.NVarChar,
            50
        )
        {
            Value =
                string.IsNullOrWhiteSpace(model.Team)
                    ? (object)DBNull.Value
                    : model.Team.Trim()
        },

        new SqlParameter(
            "@ShiftIncharge",
            SqlDbType.NVarChar,
            150
        )
        {
            Value =
                string.IsNullOrWhiteSpace(model.ShiftIncharge)
                    ? (object)DBNull.Value
                    : model.ShiftIncharge.Trim()
        },

        new SqlParameter(
            "@StartTime",
            SqlDbType.Time
        )
        {
            Value =
                model.StartTime.HasValue
                    ? (object)model.StartTime.Value
                    : DBNull.Value
        },

        new SqlParameter(
            "@EndTime",
            SqlDbType.Time
        )
        {
            Value =
                model.EndTime.HasValue
                    ? (object)model.EndTime.Value
                    : DBNull.Value
        },

        new SqlParameter(
            "@TotalDuration",
            SqlDbType.Int
        )
        {
            Value =
                model.TotalDuration.HasValue
                    ? (object)model.TotalDuration.Value
                    : DBNull.Value
        },

        new SqlParameter(
            "@Cobble",
            SqlDbType.Int
        )
        {
            Value =
                model.Cobble.HasValue
                    ? (object)model.Cobble.Value
                    : 0
        },

        new SqlParameter(
            "@HotOut",
            SqlDbType.Int
        )
        {
            Value =
                model.HotOut.HasValue
                    ? (object)model.HotOut.Value
                    : 0
        },

        new SqlParameter(
            "@AgencyName",
            SqlDbType.NVarChar,
            150
        )
        {
            Value =
                string.IsNullOrWhiteSpace(model.AgencyName)
                    ? (object)DBNull.Value
                    : model.AgencyName.Trim()
        },

        new SqlParameter(
            "@AgencyCode",
            SqlDbType.NVarChar,
            50
        )
        {
            Value =
                string.IsNullOrWhiteSpace(model.AgencyCode)
                    ? (object)DBNull.Value
                    : model.AgencyCode.Trim()
        },

        new SqlParameter(
            "@DelayType",
            SqlDbType.NVarChar,
            100
        )
        {
            Value =
                string.IsNullOrWhiteSpace(model.DelayType)
                    ? (object)DBNull.Value
                    : model.DelayType.Trim()
        },

        new SqlParameter(
            "@Equipments",
            SqlDbType.NVarChar,
            250
        )
        {
            Value =
                string.IsNullOrWhiteSpace(model.Equipments)
                    ? (object)DBNull.Value
                    : model.Equipments.Trim()
        },

        new SqlParameter(
            "@Component",
            SqlDbType.NVarChar,
            150
        )
        {
            Value =
                string.IsNullOrWhiteSpace(model.Component)
                    ? (object)DBNull.Value
                    : model.Component.Trim()
        },

        new SqlParameter(
            "@Reason",
            SqlDbType.NVarChar,
            -1
        )
        {
            Value =
                string.IsNullOrWhiteSpace(model.Reason)
                    ? (object)DBNull.Value
                    : model.Reason.Trim()
        },

        new SqlParameter(
            "@DelayDescription",
            SqlDbType.NVarChar,
            -1
        )
        {
            Value =
                string.IsNullOrWhiteSpace(model.DelayDescription)
                    ? (object)DBNull.Value
                    : model.DelayDescription.Trim()
        },

        new SqlParameter(
            "@ReasonForOccurence",
            SqlDbType.NVarChar,
            -1
        )
        {
            Value =
                string.IsNullOrWhiteSpace(model.ReasonForOccurence)
                    ? (object)DBNull.Value
                    : model.ReasonForOccurence.Trim()
        },

        new SqlParameter(
            "@ActionTaken",
            SqlDbType.NVarChar,
            -1
        )
        {
            Value =
                string.IsNullOrWhiteSpace(model.ActionTaken)
                    ? (object)DBNull.Value
                    : model.ActionTaken.Trim()
        },

        new SqlParameter(
            "@StatusID",
            SqlDbType.Int
        )
        {
            Value = model.StatusID
        },

        new SqlParameter(
            "@ModifiedBy",
            SqlDbType.NVarChar,
            150
        )
        {
            Value =
                string.IsNullOrWhiteSpace(model.UpdatedBy)
                    ? (object)DBNull.Value
                    : model.UpdatedBy.Trim()
        },

        new SqlParameter(
            "@ModifiedDate",
            SqlDbType.DateTime
        )
        {
            Value =
                model.UpdatedDate.HasValue
                    ? (object)model.UpdatedDate.Value
                    : DateTime.Now
        }
    };

            return DBHelper.ExecuteNonQuery(
                "sp_UpdatePlantDelay",
                CommandType.StoredProcedure,
                parameters
            );
        }

        public int Delete(int id, string UpdatedBy)
        {
            try
            {
                SqlParameter[] p = new SqlParameter[4];
                int i = 0;

                p[i++] = new SqlParameter("@id", id);
                p[i++] = new SqlParameter("@StatusID", 3);
                p[i++] = new SqlParameter("@UpdatedDate", DateTime.Now);
                p[i++] = new SqlParameter("@UpdatedBy", UpdatedBy);

                return (new DBHelper().ExecuteNonQueryReturn)("sp_DeleteDelay", p);
            }
            catch (Exception ex)
            {
                return 0;
            }
        }
        public List<PlantDelayBLL> GetDelayReport(DateTime? startdate, DateTime? enddate)
        {
            try
            {
                var lst = new List<PlantDelayBLL>();

                SqlParameter[] p = new SqlParameter[2];
                p[0] = new SqlParameter("@startdate", startdate);
                p[1] = new SqlParameter("@enddate", enddate);

                _dt = (new DBHelper().GetTableFromSP)("sp_GetDelayReportDatewise", p);
                if (_dt != null)
                {
                    if (_dt.Rows.Count > 0)
                    {
                        lst = JArray.Parse(Newtonsoft.Json.JsonConvert.SerializeObject(_dt)).ToObject<List<PlantDelayBLL>>();
                    }
                }
                return lst;
            }
            catch (Exception ex)
            {
                return null;
            }
        }

        public ShiftEntryBLL GetTodayFirstEntry(DateTime date)
        {
            SqlParameter[] p =
            {
        new SqlParameter("@Date", date.Date)
        };

            DataTable dt = new DBHelper()
                .GetTableFromSP("sp_GetTodayFirstShiftEntry", p);

            if (dt.Rows.Count == 0)
                return null;

            return new ShiftEntryBLL
            {
                Plant = dt.Rows[0]["Plant"].ToString(),
                Shift = dt.Rows[0]["Shift"].ToString(),
                Team = dt.Rows[0]["Team"].ToString(),
                ShiftIncharge = dt.Rows[0]["ShiftIncharge"].ToString()
            };
        }

        public int InsertFailureAnalysis(FailureAnalysisBLL data)
        {
            try
            {
                int rtn = 0;

                SqlParameter[] p = new SqlParameter[11];

                p[0] = new SqlParameter("@DelayID", data.DelayID ?? (object)DBNull.Value);
                p[1] = new SqlParameter("@LastPMDate", data.LastPMDate ?? (object)DBNull.Value);
                p[2] = new SqlParameter("@FailureReportStatus", data.FailureReportStatus ?? (object)DBNull.Value);
                p[3] = new SqlParameter("@IncreaseMTBF", data.IncreaseMTBF ?? (object)DBNull.Value);
                p[4] = new SqlParameter("@DecreaseMTTR", data.DecreaseMTTR ?? (object)DBNull.Value);
                p[5] = new SqlParameter("@SAPBreakdownOrder", data.SAPBreakdownOrder ?? (object)DBNull.Value);
                p[6] = new SqlParameter("@FailureCategory1Component", data.FailureCategory1Component ?? (object)DBNull.Value);
                p[7] = new SqlParameter("@FailureCategory2RootCause", data.FailureCategory2RootCause ?? (object)DBNull.Value);
                p[8] = new SqlParameter("@StatusID", data.StatusID ?? (object)DBNull.Value);
                p[9] = new SqlParameter("@CreatedBy", data.CreatedBy ?? (object)DBNull.Value);
                p[10] = new SqlParameter("@CreatedDate", data.CreatedDate ?? (object)DBNull.Value);

                rtn = (new DBHelper().ExecuteNonQueryReturn)("sp_InsertFailureAnalysis", p);

                return rtn;
            }
            catch (Exception ex)
            {
                return 0;
            }
        }

        public List<DelayEquipmentBLL> GetEquipmentByArea(int areaId)
        {
            try
            {
                SqlParameter[] p = new SqlParameter[1];
                p[0] = new SqlParameter("@PlantArea", areaId);

                DataTable dt = new DBHelper().GetTableFromSP("sp_GetSMPEquipmentByArea", p);

                List<DelayEquipmentBLL> list = new List<DelayEquipmentBLL>();

                foreach (DataRow row in dt.Rows)
                {
                    list.Add(new DelayEquipmentBLL
                    {
                        ID = Convert.ToInt32(row["ID"]),
                        Description = Convert.ToString(row["Description"])
                    });
                }

                return list;
            }
            catch
            {
                return new List<DelayEquipmentBLL>();
            }
        }


        public PlantDelayBLL GetMaintenanceRecordBySourceID(
            int id,
            string source)
        {
            if (id <= 0)
            {
                return null;
            }

            SqlParameter[] parameters =
            {
                new SqlParameter(
                    "@ID",
                    SqlDbType.Int
                )
                {
                    Value = id
                },

                new SqlParameter(
                    "@Source",
                    SqlDbType.NVarChar,
                    50
                )
                {
                    Value =
                        string.IsNullOrWhiteSpace(source)
                            ? (object)DBNull.Value
                            : source.Trim()
                }
            };


            DataTable dt =
                new DBHelper()
                    .GetTableFromSP(
                        "sp_GetMaintenanceRecordBySourceID",
                        parameters
                    );


            if (
                dt == null ||
                dt.Rows.Count == 0
            )
            {
                return null;
            }


            DataRow row =
                dt.Rows[0];


            return new PlantDelayBLL
            {
                ID =
                    GetInt(
                        row,
                        "ID"
                    ),

                Date =
                    GetNullableDate(
                        row,
                        "Date"
                    ),

                Plant =
                    GetString(
                        row,
                        "Plant"
                    ),

                ProductSize =
                    GetString(
                        row,
                        "ProductSize"
                    ),

                Area =
                    GetString(
                        row,
                        "Area"
                    ),

                Shift =
                    GetString(
                        row,
                        "Shift"
                    ),

                Team =
                    GetString(
                        row,
                        "Team"
                    ),

                ShiftIncharge =
                    GetString(
                        row,
                        "ShiftIncharge"
                    ),

                StartTime =
                    GetNullableTimeSpan(
                        row,
                        "StartTime"
                    ),

                EndTime =
                    GetNullableTimeSpan(
                        row,
                        "EndTime"
                    ),

                TotalDuration =
                    GetNullableInt(
                        row,
                        "TotalDuration"
                    ),

                Cobble =
                    GetNullableInt(
                        row,
                        "Cobble"
                    ),

                HotOut =
                    GetNullableInt(
                        row,
                        "HotOut"
                    ),

                DelayType =
                    GetString(
                        row,
                        "DelayType"
                    ),

                AgencyName =
                    GetString(
                        row,
                        "AgencyName"
                    ),

                AgencyCode =
                    GetString(
                        row,
                        "AgencyCode"
                    ),

                Component =
                    GetString(
                        row,
                        "Component"
                    ),

                Equipments =
                    GetString(
                        row,
                        "Equipments"
                    ),

                Reason =
                    GetString(
                        row,
                        "Reason"
                    ),

                Delaycode =
                    GetString(
                        row,
                        "DelayCode"
                    ),

                DelayDescription =
                    GetString(
                        row,
                        "DelayDescription"
                    ),

                ReasonForOccurence =
                    GetString(
                        row,
                        "ReasonForOccurence"
                    ),

                ActionTaken =
                    GetString(
                        row,
                        "ActionTaken"
                    ),

                DelayDescription1 =
                    GetString(
                        row,
                        "DelayDescription1"
                    ),

                ReasonForOccurence1 =
                    GetString(
                        row,
                        "ReasonForOccurence1"
                    ),

                ActionTaken1 =
                    GetString(
                        row,
                        "ActionTaken1"
                    ),

                StatusID =
                    GetInt(
                        row,
                        "StatusID"
                    ),

                CreatedBy =
                    GetString(
                        row,
                        "CreatedBy"
                    ),

                CreatedDate =
                    GetNullableDate(
                        row,
                        "CreatedDate"
                    ),

                MaintenanceActions = GetString(row, "MaintenanceActions"),
                LastPMDate =
                    GetNullableDate(
                        row,
                        "LastPMDate"
                    ),

                FailureReportStatus =
                    GetString(
                        row,
                        "FailureReportStatus"
                    ),

                IncreaseMTBF =
                    GetString(
                        row,
                        "IncreaseMTBF"
                    ),

                IncreaseMTBF1 =
                    GetString(
                        row,
                        "IncreaseMTBF1"
                    ),

                DecreaseMTTR =
                    GetString(
                        row,
                        "DecreaseMTTR"
                    ),

                DecreaseMTTR1 =
                    GetString(
                        row,
                        "DecreaseMTTR1"
                    ),

                SAPBreakdownOrder =
                    GetString(
                        row,
                        "SAPBreakdownOrder"
                    ),

                FailureCategory1Component =
                    GetString(
                        row,
                        "FailureCategory1Component"
                    ),

                FailureCategory2RootCause =
                    GetString(
                        row,
                        "FailureCategory2RootCause"
                    )
            };
        }


        public PlantDelayBLL GetDelayByID(int id)
        {
            try
            {
                SqlParameter[] p = new SqlParameter[1];
                p[0] = new SqlParameter("@ID", id);

                DataTable dt = new DBHelper().GetTableFromSP("sp_GetSMPDelayByID", p);

                if (dt == null || dt.Rows.Count == 0)
                    return null;

                DataRow row = dt.Rows[0];

                PlantDelayBLL model = new PlantDelayBLL
                {
                    ID = Convert.ToInt32(row["ID"]),

                    Date = row["Date"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(row["Date"]),

                    Area = row["Area"] == DBNull.Value ? "" : Convert.ToString(row["Area"]),
                    Plant = row["Plant"] == DBNull.Value ? "" : Convert.ToString(row["Plant"]),
                    Delaycode = row["Delaycode"] == DBNull.Value ? "" : Convert.ToString(row["Delaycode"]),
                    Shift = row["Shift"] == DBNull.Value ? "" : Convert.ToString(row["Shift"]),
                    Team = row["Team"] == DBNull.Value ? "" : Convert.ToString(row["Team"]),
                    ShiftIncharge = row["ShiftIncharge"] == DBNull.Value ? "" : Convert.ToString(row["ShiftIncharge"]),

                    StartTime = row["StartTime"] == DBNull.Value ? (TimeSpan?)null : (TimeSpan)row["StartTime"],
                    EndTime = row["EndTime"] == DBNull.Value ? (TimeSpan?)null : (TimeSpan)row["EndTime"],

                    TotalDuration = row["TotalDuration"] == DBNull.Value ? 0 : Convert.ToInt32(row["TotalDuration"]),
                    Cobble = row["Cobble"] == DBNull.Value ? 0 : Convert.ToInt32(row["Cobble"]),
                    HotOut = row["HotOut"] == DBNull.Value ? 0 : Convert.ToInt32(row["HotOut"]),

                    DelayType = row["DelayType"] == DBNull.Value ? "" : Convert.ToString(row["DelayType"]),
                    AgencyName = row["AgencyName"] == DBNull.Value ? "" : Convert.ToString(row["AgencyName"]),
                    AgencyCode = row["AgencyCode"] == DBNull.Value ? "" : Convert.ToString(row["AgencyCode"]),
                    Component = row["Component"] == DBNull.Value ? "" : Convert.ToString(row["Component"]),
                    Equipments = row["Equipments"] == DBNull.Value ? "" : Convert.ToString(row["Equipments"]),

                    Reason = row["Reason"] == DBNull.Value ? "" : Convert.ToString(row["Reason"]),
                    DelayDescription = row["DelayDescription"] == DBNull.Value ? "" : Convert.ToString(row["DelayDescription"]),
                    ReasonForOccurence = row["ReasonForOccurence"] == DBNull.Value ? "" : Convert.ToString(row["ReasonForOccurence"]),
                    ActionTaken = row["ActionTaken"] == DBNull.Value ? "" : Convert.ToString(row["ActionTaken"]),

                    DelayDescription1 = row["DelayDescription1"] == DBNull.Value ? "" : Convert.ToString(row["DelayDescription1"]),
                    ReasonForOccurence1 = row["ReasonForOccurence1"] == DBNull.Value ? "" : Convert.ToString(row["ReasonForOccurence1"]),
                    ActionTaken1 = row["ActionTaken1"] == DBNull.Value ? "" : Convert.ToString(row["ActionTaken1"]),

                    StatusID = row["StatusID"] == DBNull.Value ? 0 : Convert.ToInt32(row["StatusID"]),
                    CreatedBy = row["CreatedBy"] == DBNull.Value ? "" : Convert.ToString(row["CreatedBy"]),
                    CreatedDate = row["CreatedDate"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(row["CreatedDate"])
                };

                return model;
            }
            catch (Exception ex)
            {
                return null;
            }
        }
        public string GenerateAnalysisCode()
        {
            try
            {
                DataTable dt = new DBHelper().GetTableFromQuery("sp_GenerateMaintenanceAnalysisCode", null);

                if (dt == null || dt.Rows.Count == 0)
                {
                    return "SS-" + DateTime.Now.ToString("yyyy") + "-0001";
                }

                return Convert.ToString(dt.Rows[0]["AnalysisCode"]);
            }
            catch
            {
                return "SS-" + DateTime.Now.ToString("yyyy") + "-0001";
            }
        }

        public string GetSmpMaintenanceAnalysisCode(int delayId)
        {
            DataTable rows = new DBHelper().GetTableFromQuery(@"
                SELECT [AnalysisCode]
                FROM dbo.SMPDelayDaywise
                WHERE [ID] = @DelayID;",
                new SqlParameter("@DelayID", SqlDbType.Int) { Value = delayId });

            return rows.Rows.Count == 0 ? null : GetString(rows.Rows[0], "AnalysisCode");
        }

        public HashSet<int> GetFilledSmpAnalysisIds(DateTime fromDate, DateTime toDate)
        {
            var rows = new DBHelper().GetTableFromQuery(@"
                SELECT ID FROM dbo.SMPDelayDaywise
                WHERE ISNULL(StatusID, 1) = 1 AND ProductionDate >= @FromDate
                  AND ProductionDate < DATEADD(day, 1, @ToDate)
                  AND NULLIF(LTRIM(RTRIM(CONVERT(nvarchar(max), SAPBreakdownOrder))), N'') IS NOT NULL
                  AND NULLIF(LTRIM(RTRIM(CONVERT(nvarchar(max), IncreaseMTBF))), N'') IS NOT NULL
                  AND NULLIF(LTRIM(RTRIM(CONVERT(nvarchar(max), DecreaseMTTR))), N'') IS NOT NULL
                  AND NULLIF(LTRIM(RTRIM(CONVERT(nvarchar(max), FailureCategory1Component))), N'') IS NOT NULL
                  AND NULLIF(LTRIM(RTRIM(CONVERT(nvarchar(max), FailureCategory2RootCause))), N'') IS NOT NULL
                  AND (ISNULL(TotalMinutes, 0) < 60
                       OR NULLIF(LTRIM(RTRIM(FailureReportStatus)), N'') IS NOT NULL)
                  AND (ISNULL(TotalMinutes, 0) <= 60
                       OR NULLIF(LTRIM(RTRIM(FailureAnalysisFilePath)), N'') IS NOT NULL);",
                new SqlParameter("@FromDate", SqlDbType.Date) { Value = fromDate.Date },
                new SqlParameter("@ToDate", SqlDbType.Date) { Value = toDate.Date });
            return new HashSet<int>(rows.Rows.Cast<DataRow>().Select(row => Convert.ToInt32(row["ID"])));
        }

        public void SaveSmpMaintenanceAnalysis(FailureAnalysisBLL model, string user, string filePath,
            string fileName, string remarks, string[] mtbf, string[] mttr,
            bool clearMtbf = false, bool clearMttr = false, bool clearAdditionalMtbf = false, bool clearAdditionalMttr = false)
        {
            var actions = new XElement("actions");
            foreach (var group in new[] { new { Type = "IncreaseMTBF", Values = mtbf }, new { Type = "DecreaseMTTR", Values = mttr } })
            {
                foreach (var value in (group.Values ?? new string[0])
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .Select(value => value.Trim()).Distinct(StringComparer.Ordinal))
                    actions.Add(new XElement("action", new XAttribute("type", group.Type), value));
            }

            var parameters = new[]
            {
                new SqlParameter("@DelayID", model.DelayID.Value),
                new SqlParameter("@LastPMDate", (object)model.LastPMDate ?? DBNull.Value),
                new SqlParameter("@FailureReportStatus", (object)model.FailureReportStatus ?? DBNull.Value),
                new SqlParameter("@SAPBreakdownOrder", (object)model.SAPBreakdownOrder ?? DBNull.Value),
                new SqlParameter("@IncreaseMTBF", (object)model.IncreaseMTBF ?? DBNull.Value),
                new SqlParameter("@DecreaseMTTR", (object)model.DecreaseMTTR ?? DBNull.Value),
                new SqlParameter("@IncreaseMTBF1", (object)model.IncreaseMTBF1 ?? DBNull.Value),
                new SqlParameter("@DecreaseMTTR1", (object)model.DecreaseMTTR1 ?? DBNull.Value),
                new SqlParameter("@FailureCategory1Component", (object)model.FailureCategory1Component ?? DBNull.Value),
                new SqlParameter("@FailureCategory2RootCause", (object)model.FailureCategory2RootCause ?? DBNull.Value),
                new SqlParameter("@ClearMTBF", SqlDbType.Bit) { Value = clearMtbf },
                new SqlParameter("@ClearMTTR", SqlDbType.Bit) { Value = clearMttr },
                new SqlParameter("@ClearMTBF1", SqlDbType.Bit) { Value = clearAdditionalMtbf },
                new SqlParameter("@ClearMTTR1", SqlDbType.Bit) { Value = clearAdditionalMttr },
                new SqlParameter("@Additional", SqlDbType.Xml) { Value = actions.ToString() },
                new SqlParameter("@FilePath", string.IsNullOrWhiteSpace(filePath) ? (object)DBNull.Value : filePath),
                new SqlParameter("@FileName", string.IsNullOrWhiteSpace(fileName) ? (object)DBNull.Value : fileName),
                new SqlParameter("@FileRemarks", string.IsNullOrWhiteSpace(remarks) ? (object)DBNull.Value : remarks),
                new SqlParameter("@User", user)
            };
            DBHelper.ExecuteNonQuery(@"
                SET NOCOUNT ON;
                SET XACT_ABORT ON;

                BEGIN TRY
                    BEGIN TRANSACTION;

                    DECLARE @LockResult int;
                    EXEC @LockResult = sys.sp_getapplock
                        @Resource = N'SMPMaintenanceAnalysisCode',
                        @LockMode = N'Exclusive',
                        @LockOwner = N'Transaction',
                        @LockTimeout = 10000;

                    IF @LockResult < 0
                        RAISERROR('Unable to lock Steel Making analysis code generation.', 16, 1);

                    DECLARE @SaveMTBF1 nvarchar(max) = @IncreaseMTBF1;
                    DECLARE @SaveMTTR1 nvarchar(max) = @DecreaseMTTR1;
                    IF @Additional.exist('/actions/action[@type=""IncreaseMTBF""]') = 1 SET @SaveMTBF1 = NULL;
                    IF @Additional.exist('/actions/action[@type=""DecreaseMTTR""]') = 1 SET @SaveMTTR1 = NULL;

                    DECLARE @NoDynamicActions xml = N'<actions/>';
                    EXEC dbo.sp_SaveSMPMaintenanceAnalysis
                        @DelayID, @LastPMDate, @FailureReportStatus, @SAPBreakdownOrder,
                        @IncreaseMTBF, @DecreaseMTTR, @SaveMTBF1, @SaveMTTR1,
                        @FailureCategory1Component, @FailureCategory2RootCause,
                        @NoDynamicActions, @FilePath, @FileName, @FileRemarks, @User;

                    -- The procedure fills blank fields. Apply edits to these fields on the same row.
                    UPDATE dbo.SMPDelayDaywise
                    SET [IncreaseMTBF] = CASE WHEN @ClearMTBF = 1 THEN NULL ELSE [IncreaseMTBF] END,
                        [DecreaseMTTR] = CASE WHEN @ClearMTTR = 1 THEN NULL ELSE [DecreaseMTTR] END,
                        [IncreaseMTBF1] = CASE WHEN @ClearMTBF1 = 1 THEN NULL ELSE [IncreaseMTBF1] END,
                        [DecreaseMTTR1] = CASE WHEN @ClearMTTR1 = 1 THEN NULL ELSE [DecreaseMTTR1] END,
                        [FailureReportStatus] = COALESCE(NULLIF(LTRIM(RTRIM(@FailureReportStatus)), N''), [FailureReportStatus]),
                        [SAPBreakdownOrder] = COALESCE(NULLIF(LTRIM(RTRIM(@SAPBreakdownOrder)), N''), [SAPBreakdownOrder]),
                        [FailureCategory1Component] = COALESCE(NULLIF(LTRIM(RTRIM(@FailureCategory1Component)), N''), [FailureCategory1Component]),
                        [FailureCategory2RootCause] = COALESCE(NULLIF(LTRIM(RTRIM(@FailureCategory2RootCause)), N''), [FailureCategory2RootCause])
                    WHERE [ID] = @DelayID AND ISNULL([StatusID], 1) = 1;

                    IF @Additional.exist('/actions/action') = 1
                    BEGIN
                        DECLARE @NewLine nchar(2) = NCHAR(13) + NCHAR(10);
                        DECLARE @ExistingMTBF nvarchar(max), @ExistingMTTR nvarchar(max);
                        SELECT @ExistingMTBF = NULLIF([IncreaseMTBF1], N''),
                               @ExistingMTTR = NULLIF([DecreaseMTTR1], N'')
                        FROM dbo.SMPDelayDaywise WHERE [ID] = @DelayID;

                        DECLARE @AppendMTBF nvarchar(max), @AppendMTTR nvarchar(max);
                        SELECT @AppendMTBF = (
                            SELECT @NewLine + a.value('.', 'nvarchar(max)') AS [text()]
                            FROM @Additional.nodes('/actions/action[@type=""IncreaseMTBF""]') AS n(a)
                            WHERE CHARINDEX(@NewLine + a.value('.', 'nvarchar(max)') + @NewLine,
                                @NewLine + COALESCE(@ExistingMTBF, N'') + @NewLine) = 0
                            FOR XML PATH(''), TYPE
                        ).value('.', 'nvarchar(max)');

                        SELECT @AppendMTTR = (
                            SELECT @NewLine + a.value('.', 'nvarchar(max)') AS [text()]
                            FROM @Additional.nodes('/actions/action[@type=""DecreaseMTTR""]') AS n(a)
                            WHERE CHARINDEX(@NewLine + a.value('.', 'nvarchar(max)') + @NewLine,
                                @NewLine + COALESCE(@ExistingMTTR, N'') + @NewLine) = 0
                            FOR XML PATH(''), TYPE
                        ).value('.', 'nvarchar(max)');

                        UPDATE dbo.SMPDelayDaywise
                        SET [IncreaseMTBF1] = CASE WHEN @AppendMTBF <> N''
                                THEN COALESCE(@ExistingMTBF + @AppendMTBF, STUFF(@AppendMTBF, 1, 2, N''))
                                ELSE [IncreaseMTBF1] END,
                            [DecreaseMTTR1] = CASE WHEN @AppendMTTR <> N''
                                THEN COALESCE(@ExistingMTTR + @AppendMTTR, STUFF(@AppendMTTR, 1, 2, N''))
                                ELSE [DecreaseMTTR1] END
                        WHERE [ID] = @DelayID;
                    END

                    IF EXISTS (
                        SELECT 1 FROM dbo.SMPDelayDaywise
                        WHERE [ID] = @DelayID
                          AND NULLIF(LTRIM(RTRIM([AnalysisCode])), N'') IS NULL
                    )
                    BEGIN
                        DECLARE @Generated TABLE ([AnalysisCode] nvarchar(100));
                        INSERT INTO @Generated EXEC dbo.sp_GenerateMaintenanceAnalysisCode;

                        DECLARE @Code nvarchar(100);
                        SELECT @Code = [AnalysisCode] FROM @Generated;
                        IF NULLIF(LTRIM(RTRIM(@Code)), N'') IS NULL
                            RAISERROR('No maintenance analysis code was generated.', 16, 1);

                        UPDATE dbo.SMPDelayDaywise
                        SET [AnalysisCode] = @Code
                        WHERE [ID] = @DelayID;
                    END

                    COMMIT TRANSACTION;
                END TRY
                BEGIN CATCH
                    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
                    DECLARE @ErrorMessage nvarchar(2048);
                    SET @ErrorMessage = ERROR_MESSAGE();
                    RAISERROR(N'%s', 16, 1, @ErrorMessage);
                END CATCH;",
                CommandType.Text, parameters);
        }

        public int InsertMaintenanceAnalysis(FailureAnalysisBLL model)
        {
            try
            {
                model.AnalysisCode = GenerateAnalysisCode();

                SqlParameter[] p = new SqlParameter[14];

                p[0] = new SqlParameter("@DelayID", model.DelayID);

                p[1] = new SqlParameter("@AnalysisCode",
                    string.IsNullOrWhiteSpace(model.AnalysisCode) ? (object)DBNull.Value : model.AnalysisCode);

                p[2] = new SqlParameter("@LastPMDate",
                    model.LastPMDate.HasValue ? (object)model.LastPMDate.Value : DBNull.Value);

                p[3] = new SqlParameter("@FailureReportStatus",
                    string.IsNullOrWhiteSpace(model.FailureReportStatus) ? (object)DBNull.Value : model.FailureReportStatus);

                p[4] = new SqlParameter("@IncreaseMTBF",
                    string.IsNullOrWhiteSpace(model.IncreaseMTBF) ? (object)DBNull.Value : model.IncreaseMTBF);

                p[5] = new SqlParameter("@IncreaseMTBF1",
                    string.IsNullOrWhiteSpace(model.IncreaseMTBF1) ? (object)DBNull.Value : model.IncreaseMTBF1);

                p[6] = new SqlParameter("@DecreaseMTTR",
                    string.IsNullOrWhiteSpace(model.DecreaseMTTR) ? (object)DBNull.Value : model.DecreaseMTTR);

                p[7] = new SqlParameter("@DecreaseMTTR1",
                    string.IsNullOrWhiteSpace(model.DecreaseMTTR1) ? (object)DBNull.Value : model.DecreaseMTTR1);

                p[8] = new SqlParameter("@SAPBreakdownOrder",
                    string.IsNullOrWhiteSpace(model.SAPBreakdownOrder) ? (object)DBNull.Value : model.SAPBreakdownOrder);

                p[9] = new SqlParameter("@FailureCategory1Component",
                    string.IsNullOrWhiteSpace(model.FailureCategory1Component) ? (object)DBNull.Value : model.FailureCategory1Component);

                p[10] = new SqlParameter("@FailureCategory2RootCause",
                    string.IsNullOrWhiteSpace(model.FailureCategory2RootCause) ? (object)DBNull.Value : model.FailureCategory2RootCause);

                p[11] = new SqlParameter("@StatusID", model.StatusID);

                p[12] = new SqlParameter("@CreatedBy",
                    string.IsNullOrWhiteSpace(model.CreatedBy) ? (object)DBNull.Value : model.CreatedBy);

                p[13] = new SqlParameter("@CreatedDate",
                    model.CreatedDate.HasValue ? (object)model.CreatedDate.Value : DateTime.Now);

                return new DBHelper().ExecuteNonQueryReturn("sp_InsertMaintenanceAnalysis", p);
            }
            catch
            {
                return 0;
            }
        }

        public Dictionary<int, bool> GetRollingFailureAnalysisStatus(IEnumerable<int> delayIds)
        {
            var ids = delayIds.Where(id => id > 0).Distinct().ToArray();
            if (ids.Length == 0)
                return new Dictionary<int, bool>();

            var selection = new XElement("delays", ids.Select(id => new XElement("id", id)));
            var rows = new DBHelper().GetTableFromQuery(@"
                SELECT selected.DelayID, latest.ID AS AnalysisID, latest.SAPBreakdownOrder
                FROM (SELECT node.value('.', 'int') AS DelayID FROM @IDs.nodes('/delays/id') AS ids(node)) selected
                OUTER APPLY (
                    SELECT TOP (1) fa.ID, fa.SAPBreakdownOrder
                    FROM dbo.FailureAnalysis fa
                    WHERE fa.DelayID = selected.DelayID AND ISNULL(fa.StatusID, 1) = 1
                    ORDER BY fa.ID DESC
                ) latest;",
                new SqlParameter("@IDs", SqlDbType.Xml) { Value = selection.ToString(SaveOptions.DisableFormatting) });

            return rows.Rows.Cast<DataRow>().ToDictionary(
                row => Convert.ToInt32(row["DelayID"]),
                row => row["AnalysisID"] != DBNull.Value && Convert.ToInt32(row["AnalysisID"]) > 0 &&
                    !string.IsNullOrWhiteSpace(Convert.ToString(row["SAPBreakdownOrder"])));
        }


        public FailureAnalysisBLL GetMaintenanceAnalysisByDelayID(int delayID)
        {
            try
            {
                SqlParameter[] p = new SqlParameter[1];
                p[0] = new SqlParameter("@DelayID", delayID);

                DataTable dt = new DBHelper().GetTableFromSP("sp_GetMaintenanceAnalysisByDelayID", p);

                if (dt == null || dt.Rows.Count == 0)
                    return null;

                DataRow row = dt.Rows[0];

                FailureAnalysisBLL model = new FailureAnalysisBLL
                {
                    ID = row["ID"] == DBNull.Value ? 0 : Convert.ToInt32(row["ID"]),
                    DelayID = row["DelayID"] == DBNull.Value ? 0 : Convert.ToInt32(row["DelayID"]),

                    AnalysisCode = row["AnalysisCode"] == DBNull.Value ? "" : Convert.ToString(row["AnalysisCode"]),

                    LastPMDate = row["LastPMDate"] == DBNull.Value
                        ? (DateTime?)null
                        : Convert.ToDateTime(row["LastPMDate"]),

                    FailureReportStatus = row["FailureReportStatus"] == DBNull.Value ? "" : Convert.ToString(row["FailureReportStatus"]),

                    IncreaseMTBF = row["IncreaseMTBF"] == DBNull.Value ? "" : Convert.ToString(row["IncreaseMTBF"]).Trim(),
                    IncreaseMTBF1 = row["IncreaseMTBF1"] == DBNull.Value ? "" : Convert.ToString(row["IncreaseMTBF1"]),

                    DecreaseMTTR = row["DecreaseMTTR"] == DBNull.Value ? "" : Convert.ToString(row["DecreaseMTTR"]),
                    DecreaseMTTR1 = row["DecreaseMTTR1"] == DBNull.Value ? "" : Convert.ToString(row["DecreaseMTTR1"]).Trim(),

                    SAPBreakdownOrder = row["SAPBreakdownOrder"] == DBNull.Value ? "" : Convert.ToString(row["SAPBreakdownOrder"]),

                    FailureCategory1Component = row["FailureCategory1Component"] == DBNull.Value ? "" : Convert.ToString(row["FailureCategory1Component"]),
                    FailureCategory2RootCause = row["FailureCategory2RootCause"] == DBNull.Value ? "" : Convert.ToString(row["FailureCategory2RootCause"]),

                    StatusID = row["StatusID"] == DBNull.Value ? 0 : Convert.ToInt32(row["StatusID"]),
                    CreatedBy = row["CreatedBy"] == DBNull.Value ? "" : Convert.ToString(row["CreatedBy"]),

                    CreatedDate = row["CreatedDate"] == DBNull.Value
                        ? (DateTime?)null
                        : Convert.ToDateTime(row["CreatedDate"])
                };

                return model;
            }
            catch
            {
                return null;
            }
        }

        public FailureAnalysisFileInfo GetFailureAnalysisFileByDelayID(
            int delayID,
            string source = "RollingMill")
        {
            if (delayID <= 0)
            {
                return null;
            }

            SqlParameter[] parameters =
            {
                new SqlParameter(
                    "@DelayID",
                    SqlDbType.Int
                )
                {
                    Value = delayID
                },
                new SqlParameter("@Source", SqlDbType.NVarChar, 20) { Value = source }
            };

            DataTable dt =
                DBHelper.ExecuteDataTable(
                    "sp_GetFailureAnalysisFileByDelayID",
                    CommandType.StoredProcedure,
                    parameters
                );

            if (
                dt == null ||
                dt.Rows.Count == 0
            )
            {
                return null;
            }

            DataRow row = dt.Rows[0];

            return new FailureAnalysisFileInfo
            {
                DelayID =
                    GetInt(
                        row,
                        "DelayID"
                    ),

                StoredFilePath =
                    GetString(
                        row,
                        "FailureAnalysisFile"
                    ),

                OriginalFileName =
                    GetString(
                        row,
                        "FailureAnalysisFileName"
                    ),

                Remarks =
                    GetString(
                        row,
                        "FailureAnalysisFileRemarks"
                    )
            };
        }

        public int SaveFailureAnalysisFile(
            int delayID,
            string storedFilePath,
            string originalFileName,
            string remarks,
            string updatedBy)
        {
            if (delayID <= 0)
            {
                throw new ArgumentException(
                    "Invalid Delay ID."
                );
            }

            if (string.IsNullOrWhiteSpace(
                storedFilePath
            ))
            {
                throw new ArgumentException(
                    "Stored file path is required."
                );
            }

            SqlParameter[] parameters =
            {
                new SqlParameter(
                    "@DelayID",
                    SqlDbType.Int
                )
                {
                    Value = delayID
                },

                new SqlParameter(
                    "@FailureAnalysisFile",
                    SqlDbType.NVarChar,
                    500
                )
                {
                    Value = storedFilePath.Trim()
                },

                new SqlParameter(
                    "@FailureAnalysisFileName",
                    SqlDbType.NVarChar,
                    255
                )
                {
                    Value =
                        string.IsNullOrWhiteSpace(
                            originalFileName
                        )
                            ? (object)DBNull.Value
                            : originalFileName.Trim()
                },

                new SqlParameter(
                    "@FailureAnalysisFileRemarks",
                    SqlDbType.NVarChar,
                    250
                )
                {
                    Value =
                        string.IsNullOrWhiteSpace(
                            remarks
                        )
                            ? (object)DBNull.Value
                            : remarks.Trim()
                },

                new SqlParameter(
                    "@UpdatedBy",
                    SqlDbType.NVarChar,
                    100
                )
                {
                    Value =
                        string.IsNullOrWhiteSpace(
                            updatedBy
                        )
                            ? (object)DBNull.Value
                            : updatedBy.Trim()
                }
            };

            DataTable dt =
                DBHelper.ExecuteDataTable(
                    "sp_SaveFailureAnalysisFile",
                    CommandType.StoredProcedure,
                    parameters
                );

            if (
                dt == null ||
                dt.Rows.Count == 0 ||
                !dt.Columns.Contains(
                    "AffectedRows"
                ) ||
                dt.Rows[0]["AffectedRows"] ==
                    DBNull.Value
            )
            {
                return 0;
            }

            return Convert.ToInt32(
                dt.Rows[0]["AffectedRows"]
            );
        }

        public int UpdateSmpDelayCorrection(PlantDelayBLL model)
        {
            DataTable result = new DBHelper().GetTableFromQuery(@"
                SET NOCOUNT ON;

                UPDATE [Production_Solb].[dbo].[SMPDelayDaywise]
                SET [DelayDescription1] = @DelayDescription1,
                    [ReasonForOccurence1] = @ReasonForOccurence1,
                    [ActionTaken1] = @ActionTaken1,
                    [UpdatedBy] = @UpdatedBy,
                    [UpdatedDate] = GETDATE()
                WHERE [ID] = @DelayID AND [StatusID] = 1;

                SELECT @@ROWCOUNT AS AffectedRows;",
                new SqlParameter("@DelayID", SqlDbType.Int) { Value = model.ID },
                new SqlParameter("@DelayDescription1", SqlDbType.NVarChar, -1)
                    { Value = (object)model.DelayDescription1 ?? DBNull.Value },
                new SqlParameter("@ReasonForOccurence1", SqlDbType.NVarChar, -1)
                    { Value = (object)model.ReasonForOccurence1 ?? DBNull.Value },
                new SqlParameter("@ActionTaken1", SqlDbType.NVarChar, -1)
                    { Value = (object)model.ActionTaken1 ?? DBNull.Value },
                new SqlParameter("@UpdatedBy", SqlDbType.NVarChar, 100)
                    { Value = (object)model.UpdatedBy ?? DBNull.Value });

            return Convert.ToInt32(result.Rows[0]["AffectedRows"]);
        }

        public int UpdateDelayCorrection(PlantDelayBLL model)
        {
            try
            {
                SqlParameter[] p = new SqlParameter[6];

                p[0] = new SqlParameter("@DelayID", model.ID);
                p[1] = new SqlParameter("@DelayDescription1",
                    string.IsNullOrWhiteSpace(model.DelayDescription1) ? (object)DBNull.Value : model.DelayDescription1);

                p[2] = new SqlParameter("@ReasonforOccurence1",
                    string.IsNullOrWhiteSpace(model.ReasonForOccurence1) ? (object)DBNull.Value : model.ReasonForOccurence1);

                p[3] = new SqlParameter("@ActionTaken1",
                    string.IsNullOrWhiteSpace(model.ActionTaken1) ? (object)DBNull.Value : model.ActionTaken1);

                p[4] = new SqlParameter("@UpdatedBy",
                    string.IsNullOrWhiteSpace(model.UpdatedBy) ? (object)DBNull.Value : model.UpdatedBy);

                p[5] = new SqlParameter("@UpdatedDate",
                    model.UpdatedDate.HasValue ? (object)model.UpdatedDate.Value : DateTime.Now);

                return new DBHelper().ExecuteNonQueryReturn("sp_UpdateDelayCorrection", p);
            }
            catch
            {
                return 0;
            }
        }

        public string GenerateDelayCode()
        {
            try
            {
                DataTable dt = new DBHelper().GetTableFromQuery("sp_GenerateDelayCode", null);

                if (dt != null && dt.Rows.Count > 0)
                {
                    return Convert.ToString(dt.Rows[0]["DelayCode"]);
                }

                return "RM-" + DateTime.Now.Year + "-0001";
            }
            catch
            {
                return "RM-" + DateTime.Now.Year + "-0001";
            }
        }

        public string GenerateSMPDelayCode()
        {
            try
            {
                DataTable dt = new DBHelper().GetTableFromQuery("sp_GenerateDelayCode", null);

                if (dt != null && dt.Rows.Count > 0)
                {
                    return Convert.ToString(dt.Rows[0]["DelayCode"]);
                }

                return "SMP-" + DateTime.Now.Year + "-0001";
            }
            catch
            {
                return "SMP-" + DateTime.Now.Year + "-0001";
            }
        }

        public int InsertFailureAnalysisAction(
            FailureAnalysisActionBLL model)
        {
            try
            {
                if (
                    model == null ||
                    model.DelayID <= 0 ||
                    !model.AnalysisID.HasValue ||
                    model.AnalysisID.Value <= 0 ||
                    string.IsNullOrWhiteSpace(
                        model.ActionType
                    ) ||
                    string.IsNullOrWhiteSpace(
                        model.ActionRemarks
                    )
                )
                {
                    return 0;
                }

                /*
                 * ActionCode is NOT supplied by C#.
                 * sp_InsertFailureAnalysisAction inserts the row first,
                 * obtains the identity ActionID, then generates a unique
                 * code from that ID.
                 */
                SqlParameter[] p =
                    new SqlParameter[7];

                p[0] =
                    new SqlParameter(
                        "@DelayID",
                        model.DelayID
                    );

                p[1] =
                    new SqlParameter(
                        "@AnalysisID",
                        model.AnalysisID.Value
                    );

                p[2] =
                    new SqlParameter(
                        "@ActionType",
                        model.ActionType.Trim()
                    );

                p[3] =
                    new SqlParameter(
                        "@ActionRemarks",
                        model.ActionRemarks.Trim()
                    );

                p[4] =
                    new SqlParameter(
                        "@StatusID",
                        model.StatusID.HasValue
                            ? (object)model.StatusID.Value
                            : 1
                    );

                p[5] =
                    new SqlParameter(
                        "@CreatedBy",
                        string.IsNullOrWhiteSpace(
                            model.CreatedBy
                        )
                            ? (object)DBNull.Value
                            : model.CreatedBy.Trim()
                    );

                p[6] =
                    new SqlParameter(
                        "@CreatedDate",
                        model.CreatedDate.HasValue
                            ? (object)model.CreatedDate.Value
                            : DateTime.Now
                    );

                DataTable dt =
                    new DBHelper().GetTableFromSP(
                        "sp_InsertFailureAnalysisAction",
                        p
                    );

                if (
                    dt == null ||
                    dt.Rows.Count == 0 ||
                    !dt.Columns.Contains(
                        "ActionID"
                    ) ||
                    dt.Rows[0]["ActionID"] == DBNull.Value
                )
                {
                    return 0;
                }

                int actionID =
                    Convert.ToInt32(
                        dt.Rows[0]["ActionID"]
                    );

                model.ID =
                    actionID;

                if (
                    dt.Columns.Contains(
                        "ActionCode"
                    ) &&
                    dt.Rows[0]["ActionCode"] != DBNull.Value
                )
                {
                    model.ActionCode =
                        Convert.ToString(
                            dt.Rows[0]["ActionCode"]
                        );
                }

                return actionID;
            }
            catch
            {
                return 0;
            }
        }


        public List<FailureAnalysisActionBLL> GetFailureAnalysisActionsByDelayID(int delayID)
        {
            var list = new List<FailureAnalysisActionBLL>();

            try
            {
                SqlParameter[] p = new SqlParameter[1];
                p[0] = new SqlParameter("@DelayID", delayID);

                DataTable dt = new DBHelper().GetTableFromSP("sp_GetFailureAnalysisActionsByDelayID", p);

                if (dt != null && dt.Rows.Count > 0)
                {
                    foreach (DataRow row in dt.Rows)
                    {
                        var item = new FailureAnalysisActionBLL
                        {
                            ID = row["ID"] == DBNull.Value ? 0 : Convert.ToInt32(row["ID"]),

                            ActionCode = row["ActionCode"] == DBNull.Value
                                ? ""
                                : Convert.ToString(row["ActionCode"]),

                            DelayID = row["DelayID"] == DBNull.Value
                                ? 0
                                : Convert.ToInt32(row["DelayID"]),

                            AnalysisID = row["AnalysisID"] == DBNull.Value
                                ? (int?)null
                                : Convert.ToInt32(row["AnalysisID"]),

                            ActionType = row["ActionType"] == DBNull.Value
                                ? ""
                                : Convert.ToString(row["ActionType"]),

                            ActionRemarks = row["ActionRemarks"] == DBNull.Value
                                ? ""
                                : Convert.ToString(row["ActionRemarks"]),

                            StatusID = row["StatusID"] == DBNull.Value
                                ? 0
                                : Convert.ToInt32(row["StatusID"]),

                            CreatedBy = row["CreatedBy"] == DBNull.Value
                                ? ""
                                : Convert.ToString(row["CreatedBy"]),

                            CreatedDate = row["CreatedDate"] == DBNull.Value
                                ? (DateTime?)null
                                : Convert.ToDateTime(row["CreatedDate"]),

                            UpdatedBy = row["UpdatedBy"] == DBNull.Value
                                ? ""
                                : Convert.ToString(row["UpdatedBy"]),

                            UpdatedDate = row["UpdatedDate"] == DBNull.Value
                                ? (DateTime?)null
                                : Convert.ToDateTime(row["UpdatedDate"])
                        };

                        list.Add(item);
                    }
                }
            }
            catch
            {
                return list;
            }

            return list;
        }

        public int UpdateMissingMaintenanceAnalysis(FailureAnalysisBLL model)
        {
            try
            {
                SqlParameter[] p = new SqlParameter[13];

                p[0] = new SqlParameter("@ID", model.ID);
                p[1] = new SqlParameter("@DelayID", model.DelayID);

                p[2] = new SqlParameter(
                    "@LastPMDate",
                    model.LastPMDate.HasValue
                        ? (object)model.LastPMDate.Value
                        : DBNull.Value
                );

                p[3] = new SqlParameter(
                    "@FailureReportStatus",
                    string.IsNullOrWhiteSpace(model.FailureReportStatus)
                        ? (object)DBNull.Value
                        : model.FailureReportStatus.Trim()
                );

                p[4] = new SqlParameter(
                    "@SAPBreakdownOrder",
                    string.IsNullOrWhiteSpace(model.SAPBreakdownOrder)
                        ? (object)DBNull.Value
                        : model.SAPBreakdownOrder.Trim()
                );

                p[5] = new SqlParameter(
                    "@IncreaseMTBF",
                    string.IsNullOrWhiteSpace(model.IncreaseMTBF)
                        ? (object)DBNull.Value
                        : model.IncreaseMTBF.Trim()
                );

                p[6] = new SqlParameter(
                    "@DecreaseMTTR",
                    string.IsNullOrWhiteSpace(model.DecreaseMTTR)
                        ? (object)DBNull.Value
                        : model.DecreaseMTTR.Trim()
                );

                p[7] = new SqlParameter(
                    "@IncreaseMTBF1",
                    string.IsNullOrWhiteSpace(model.IncreaseMTBF1)
                        ? (object)DBNull.Value
                        : model.IncreaseMTBF1.Trim()
                );

                p[8] = new SqlParameter(
                    "@DecreaseMTTR1",
                    string.IsNullOrWhiteSpace(model.DecreaseMTTR1)
                        ? (object)DBNull.Value
                        : model.DecreaseMTTR1.Trim()
                );

                p[9] = new SqlParameter(
                    "@FailureCategory1Component",
                    string.IsNullOrWhiteSpace(model.FailureCategory1Component)
                        ? (object)DBNull.Value
                        : model.FailureCategory1Component.Trim()
                );

                p[10] = new SqlParameter(
                    "@FailureCategory2RootCause",
                    string.IsNullOrWhiteSpace(model.FailureCategory2RootCause)
                        ? (object)DBNull.Value
                        : model.FailureCategory2RootCause.Trim()
                );

                p[11] = new SqlParameter(
                    "@UpdatedBy",
                    string.IsNullOrWhiteSpace(model.UpdatedBy)
                        ? "System"
                        : model.UpdatedBy
                );

                p[12] = new SqlParameter(
                    "@UpdatedDate",
                    model.UpdatedDate ?? DateTime.Now
                );

                return new DBHelper().ExecuteNonQueryReturn(
                    "sp_UpdateMissingMaintenanceAnalysis",
                    p
                );
            }
            catch (Exception ex)
            {
                throw new Exception(
                    "Failed to update missing maintenance analysis information: "
                    + ex.Message,
                    ex
                );
            }
        }
        private string GetString(
    DataRow row,
    string columnName)
        {
            if (!row.Table.Columns.Contains(columnName))
            {
                return string.Empty;
            }

            if (row[columnName] == DBNull.Value)
            {
                return string.Empty;
            }

            return Convert.ToString(
                row[columnName]
            ).Trim();
        }

        private int GetInt(
            DataRow row,
            string columnName)
        {
            if (!row.Table.Columns.Contains(columnName) ||
                row[columnName] == DBNull.Value)
            {
                return 0;
            }

            return Convert.ToInt32(
                row[columnName]
            );
        }

        private int? GetNullableInt(
            DataRow row,
            string columnName)
        {
            if (!row.Table.Columns.Contains(columnName) ||
                row[columnName] == DBNull.Value)
            {
                return null;
            }

            return Convert.ToInt32(
                row[columnName]
            );
        }

        private DateTime? GetNullableDateTime(
            DataRow row,
            string columnName)
        {
            if (!row.Table.Columns.Contains(columnName) ||
                row[columnName] == DBNull.Value)
            {
                return null;
            }

            return Convert.ToDateTime(
                row[columnName]
            );
        }

        private TimeSpan? GetNullableTimeSpan(
    DataRow row,
    string columnName)
        {
            if (!row.Table.Columns.Contains(columnName) ||
                row[columnName] == DBNull.Value)
            {
                return null;
            }

            if (row[columnName] is TimeSpan)
            {
                return (TimeSpan)row[columnName];
            }

            TimeSpan parsedValue;

            return TimeSpan.TryParse(
                Convert.ToString(row[columnName]),
                out parsedValue
            )
                ? parsedValue
                : (TimeSpan?)null;
        }

        private DateTime? GetNullableDate(
    DataRow row,
    string columnName)
        {
            if (
                row == null ||
                row.Table == null ||
                !row.Table.Columns.Contains(columnName) ||
                row[columnName] == DBNull.Value
            )
            {
                return null;
            }

            return Convert.ToDateTime(
                row[columnName]
            );
        }
    }

    public class FailureAnalysisFileInfo
    {
        public int DelayID { get; set; }

        public string StoredFilePath { get; set; }

        public string OriginalFileName { get; set; }

        public string Remarks { get; set; }
    }



}