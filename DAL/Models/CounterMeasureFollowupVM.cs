using System;

namespace DAL.Models
{
    public class AgencyReportSummary
    {
        public string Agency { get; set; }
        public int OpenCount { get; set; }
        public int InProgressCount { get; set; }
        public int ClosedCount { get; set; }
        public int UnrecordedCount { get; set; }
        public int TotalCount { get; set; }
        public int OtherCount { get { return TotalCount - OpenCount - InProgressCount - ClosedCount - UnrecordedCount; } }
    }

    public class CounterMeasureFollowupVM
    {
        public string FailureReportStatus { get; set; }
        public string EvidenceForCompletion { get; set; }
        public string SourceType { get; set; }

        public string AnalysisCode { get; set; }

        public string SAPBreakdownOrder { get; set; }

        public string ActionTaken { get; set; }

        public string ReasonForOccurrence { get; set; }

        public int SrNo { get; set; }

        public int DelayID { get; set; }

        public string DelayCode { get; set; }

        public string FailureReportPath { get; set; }

        public string FailureReportName { get; set; }

        public DateTime? DelayDate { get; set; }

        public string Plant { get; set; }

        public string Agency { get; set; }

        public string EquipmentName { get; set; }

        public string DelayDescription { get; set; }

        public int CounterMeasureID { get; set; }

        public string Countermeasure { get; set; }

        public string SAPOrderNo { get; set; }

        public string SubOrderNumber { get; set; }

        public string Responsible { get; set; }

        public DateTime? TargetDate { get; set; }

        public string EvidenceAttachmentLink { get; set; }

        public string EvidenceFileName { get; set; }

        public string Status { get; set; }

        public string ReasonForNotClosing { get; set; }
    }
}
