using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace GenAI.Hub.Client
{
    public static class FormParser
    {
        public static FormResponse Parse(string jsonInput)
        {
            try
            {
                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true // 增加容錯性
                };
                return JsonSerializer.Deserialize<FormResponse>(jsonInput, options);
            }
            catch (JsonException ex)
            {
                // 處理 JSON 格式錯誤的情況
                return new FormResponse
                {
                    Status = "error",
                    Message = $"解析 JSON 失敗: {ex.Message}"
                };
            }
        }
    }
}
