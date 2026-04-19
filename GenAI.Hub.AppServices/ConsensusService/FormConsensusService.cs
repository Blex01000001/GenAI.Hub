using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static GenAI.Hub.AppServices.ConsensusService.Models.ComparisonDetail;
using GenAI.Hub.AppServices.Models.Response;
using GenAI.Hub.AppServices.ConsensusService.Models;
using GenAI.Hub.AppServices.Attributes;
using System.Reflection;
using GenAI.Hub.Orchestrator;
using Microsoft.Extensions.Logging;

namespace GenAI.Hub.AppServices.ConsensusService
{
    public class FormConsensusService<T> : IConsensusService<T> where T : class, new()
    {
        private readonly ILogger<IAiTaskOrchestrator> _logger;
        private readonly PropertyInfo[] _properties;
        private readonly List<string> _compareFields;
        public FormConsensusService(ILogger<IAiTaskOrchestrator> logger)
        {
            _logger = logger;
            _properties = typeof(T).GetProperties();
            _compareFields = _properties
                .Select(p => p.GetCustomAttribute<SourceFieldAttribute>())
                .Where(attr => attr != null)
                .Select(attr => attr.FieldName)
                .ToList();
        }
        public ConsensusResult<T> Execute(List<FormResponse> responses)
        {
            string taskId = Guid.NewGuid().ToString();
            string shortGuid = taskId.Substring(0, 4);

            _logger.LogInformation($"[{shortGuid}] [FormConsensus] Execute");

            var result = new ConsensusResult<T>();
            if (responses == null || !responses.Any()) return result;

            int maxRows = responses.Max(r => r.Dimensions?.Count ?? 0);

            for (int i = 0; i < maxRows; i++)
            {
                var rowResult = AnalyzeRow(i, responses);
                result.FullReport.Add(rowResult);

                using (_logger.BeginScope(new Dictionary<string, object> { ["IsConflict"] = true }))
                    if (rowResult.HasConflict)
                    {
                        string joinedString = string.Join(",", rowResult.FieldDetails.Select(d =>
                        {
                            if (d.Status == ComparisonDetail.FieldStatus.Conflict || d.Status == ComparisonDetail.FieldStatus.Missing)
                                return $"[{string.Join(",", d.RawValues)}]";
                            return d.FinalValue;
                        }));

                        _logger.LogInformation($"Row {rowResult.RowIndex}\t{joinedString}");
                    }
                    else
                    {
                        result.Data.Add(MapToEntity(rowResult)); // 只有在沒有嚴重衝突的情況下，才轉換為 Entity
                    }
            }

            SaveToFile(result.Data);

            return result;
        }
        private RowComparisonResult AnalyzeRow(int rowIndex, List<FormResponse> responses)
        {
            var rowResult = new RowComparisonResult
            {
                RowIndex = rowIndex,
                FieldDetails = new List<ComparisonDetail>()
            };

            foreach (var field in _compareFields)
            {
                var valuesFromAllAi = responses.Select(r =>
                {
                    if (r.Dimensions != null && rowIndex < r.Dimensions.Count)
                    {
                        return r.Dimensions[rowIndex].GetValueOrDefault(field) ?? "";
                    }
                    return null;
                }).ToList();

                rowResult.FieldDetails.Add(AnalyzeConsensus(field, valuesFromAllAi));
            }
            return rowResult;
        }

        private T MapToEntity(RowComparisonResult row)
        {
            var entity = new T();
            var fieldMap = row.FieldDetails.ToDictionary(f => f.FieldName, f => f.FinalValue);

            foreach (var prop in _properties)
            {
                var attr = prop.GetCustomAttribute<SourceFieldAttribute>();
                string sourceKey = attr?.FieldName ?? prop.Name;

                if (fieldMap.TryGetValue(sourceKey, out var rawValue) && !string.IsNullOrEmpty(rawValue))
                {
                    try
                    {
                        var targetType = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;
                        var convertedValue = Convert.ChangeType(rawValue, targetType);
                        prop.SetValue(entity, convertedValue);
                    }
                    catch
                    {
                        // 這裡可以記錄轉換失敗的 Log，或在 RowComparisonResult 標記 Error
                    }
                }
            }
            return entity;
        }
        private void SaveToFile<T>(List<T> list)
        {
            if (list == null || list.Count == 0) return;

            // 取得類型的所有公開執行個體屬性
            PropertyInfo[] properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance);

            foreach (var item in list)
            {
                // 使用反射取得每個屬性的值，並過濾掉 null，最後用逗號隔開
                string values = string.Join(",", properties.Select(p => p.GetValue(item)?.ToString() ?? "null"));
                using (_logger.BeginScope(new Dictionary<string, object> { ["IsResult"] = true }))
                    _logger.LogInformation(values);
                Console.WriteLine(values);
            }
        }

        private ComparisonDetail AnalyzeConsensus(string fieldName, List<string> rawValues)
        {
            var detail = new ComparisonDetail
            {
                FieldName = fieldName,
                RawValues = rawValues.Select(v => v ?? "[MISSING]").ToList()
            };

            // 過濾掉真正的缺失值 (null)，只針對有抓到資料的進行 GroupBy
            var validValues = rawValues.Where(v => v != null).Select(v => v.Trim()).ToList();

            if (validValues.Count == 0)
            {
                detail.Status = FieldStatus.Missing;
                detail.FinalValue = "";
                return detail;
            }

            var stats = validValues
                .GroupBy(v => v)
                .Select(g => new { Value = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count)
                .ToList();

            // 判定邏輯
            if (stats[0].Count == rawValues.Count)
            {
                // 所有 AI (包含數量) 完全一致
                detail.Status = FieldStatus.Consistent;
                detail.FinalValue = stats[0].Value;
            }
            else if (stats[0].Count >= 2)
            {
                // 多數決 (3家中有2家一樣，或3家中有2家一樣但1家缺失)
                detail.Status = FieldStatus.Majority;
                detail.FinalValue = stats[0].Value;
            }
            else
            {
                // 1:1:1 或是各持己見
                detail.Status = FieldStatus.Conflict;
                detail.FinalValue = null;
            }

            return detail;
        }
    }
}
