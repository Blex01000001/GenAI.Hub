using GenAI.Hub.Abstractions.Interfaces;
using GenAI.Hub.AppServices.Parsers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using GenAI.Hub.Abstractions.Models.Requests;
using GenAI.Hub.AppServices.Models.Response;
using GenAI.Hub.Abstractions.Models.Responses;
using System.Text.Json;

namespace GenAI.Hub.AppServices.TableRecognizer
{
    public class TableRecognizerService : ITableRecognizerService
    {
        public TableRecognizerService()
        {
        }
        public List<FormResponse> ParseAsync(List<GenAiResponse> aiResponse)
        {
            List<FormResponse> results = new List<FormResponse>();
            foreach (var item in aiResponse)
            {
                results.Add(Parse(item));
            }
            return results;
        }
        private FormResponse Parse(GenAiResponse response)
        {
            string shortGuid = response.TaskId.Substring(0, 4);
            try
            {
                // 解析表格
                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var result = JsonSerializer.Deserialize<FormResponse>(SanitizeJson(response.Content), options);

                if (result.Status != "success" || result.Dimensions.Count == 0)
                {
                    Console.WriteLine($"[{shortGuid}][Error] {result.Message} Dimension Count: {result.Dimensions.Count}");
                    return null;
                }

                return result;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[{shortGuid}][Error] {ex.GetType().Name} {ex.Message}");

                if (ex.InnerException != null)
                    Console.WriteLine($"[{shortGuid}][inner Error] {ex.InnerException.Message}");
                return new FormResponse
                {
                    Status = "error",
                    Message = $"解析 JSON 失敗: {ex.Message}"
                };
            }
        }
        private string SanitizeJson(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return input;

            string cleaned = input.Trim();

            // 移除開頭的 ```json 或 ```
            if (cleaned.StartsWith("```json"))
                cleaned = cleaned.Substring(7);
            else if (cleaned.StartsWith("```"))
                cleaned = cleaned.Substring(3);

            // 移除結尾的 ```
            if (cleaned.EndsWith("```"))
                cleaned = cleaned.Substring(0, cleaned.Length - 3);

            return cleaned.Trim();
        }
    }
}
