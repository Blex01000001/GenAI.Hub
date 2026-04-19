using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static GenAI.Hub.AppServices.ConsensusService.Models.ComparisonDetail;
using GenAI.Hub.AppServices.Models.Response;
using GenAI.Hub.AppServices.ConsensusService.Models;

namespace GenAI.Hub.AppServices
{
    public class DimensionsValidator
    {
        // 你指定的必比對欄位
        private readonly List<string> _targetFields = new() { "size_mm", "tag_no", "item", "L" };

        public List<ComparisonDetail> CompareDimensions(List<FormResponse> responses, int rowIndex = 0)
        {
            var result = new List<ComparisonDetail>();

            foreach (var field in _targetFields)
            {
                Console.WriteLine();

                foreach (var item in responses)
                {
                    
                }

                // 1. 收集所有 AI 對於該 row, 該 field 的值 (並做標準化處理)
                var values = responses.Select(r =>
                    r.Dimensions.ElementAtOrDefault(rowIndex)?.GetValueOrDefault(field)?.Trim() ?? ""
                ).ToList();

                // 2. 統計頻率
                var frequency = values.GroupBy(v => v)
                                     .OrderByDescending(g => g.Count())
                                     .ToList();

                var detail = new ComparisonDetail { FieldName = field, RawValues = values };

                if (frequency.Count == 1)
                {
                    // 三個都一樣
                    detail.Status = FieldStatus.Consistent;
                    detail.FinalValue = frequency[0].Key;
                }
                else if (frequency.Count == 2 && frequency[0].Count() == 2)
                {
                    // 2:1 的情況
                    detail.Status = FieldStatus.Majority;
                    detail.FinalValue = frequency[0].Key; // 採信多數
                }
                else
                {
                    // 1:1:1 或其他衝突情況
                    detail.Status = FieldStatus.Conflict;
                    detail.FinalValue = null; // 需要第 4 個 AI 仲裁
                }

                result.Add(detail);
            }

            return result;
        }
    }
}
