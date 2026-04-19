using GenAI.Hub.Abstractions.Enums;
using GenAI.Hub.Abstractions.Interfaces;
using GenAI.Hub.Abstractions.Models;
using GenAI.Hub.Abstractions.Models.Requests;
using GenAI.Hub.Abstractions.Models.Responses;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;

namespace GenAI.Hub.Providers.LocalAI
{
    public class LocalAIService : IGenAiService
    {
        public AiProviderType ProviderType => AiProviderType.LocalOllama;
        private readonly HttpClient _httpClient;
        private readonly string _modelName;
        public LocalAIService(string endpoint, string modelName)
        {
            _httpClient = new HttpClient
            {
                BaseAddress = new Uri(endpoint),
                Timeout = TimeSpan.FromMinutes(10)
            };
            _modelName = modelName;
        }


        public async Task<GenAiResponse> GetCompletionAsync(PromptRequest request, CancellationToken ct = default)
        {
            var sw = Stopwatch.StartNew();
            var requestBody = new
            {
                model = _modelName,
                prompt = request.Prompt,
                stream = false, // 一次性回傳
                options = new { temperature = request.Temperature }
            };

            var response = await _httpClient.PostAsJsonAsync("/api/generate", requestBody);
            sw.Stop();
            var result = await response.Content.ReadFromJsonAsync<JsonElement>();

            //Console.WriteLine($"\n{result}\n");
            // 這裡同樣採用「寫死」的手動對應
            return new GenAiResponse
            {
                Content = result.GetProperty("response").GetString() ?? "",
                IsSuccess = true,
                CreateTime = DateTime.Now,
                ElapsedTime = sw.Elapsed,
                Metadata = new GenAiResponse.GenAiMetadata
                {
                    PromptTokens = result.TryGetProperty("prompt_eval_count", out var p) ? p.GetInt32() : 0,
                    CompletionTokens = result.TryGetProperty("eval_count", out var e) ? e.GetInt32() : 0,
                    ModelName = _modelName,
                    TotalTokens = (result.TryGetProperty("prompt_eval_count", out var p2) ? p2.GetInt32() : 0) +
                                     (result.TryGetProperty("eval_count", out var e2) ? e2.GetInt32() : 0)
                }
            };
        }

    }
}
