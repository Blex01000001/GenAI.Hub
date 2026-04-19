using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GenAI.Hub.AppServices.ConsensusService.Models
{
    public class RowComparisonResult
    {
        public int RowIndex { get; set; }
        public List<ComparisonDetail> FieldDetails { get; set; }
        public bool HasConflict => FieldDetails.Any(d => d.Status == ComparisonDetail.FieldStatus.Conflict);
    }
    public class ComparisonDetail
    {
        public string FieldName { get; set; }
        public string FinalValue { get; set; }
        public FieldStatus Status { get; set; }
        public List<string> RawValues { get; set; }
        public enum FieldStatus
        {
            Consistent, // 三者一致
            Majority,   // 2:1 (多數決)
            Conflict,   // 1:1:1 (全部分歧)
            Missing     // 有模型沒抓到這欄位
        }
    }
}
