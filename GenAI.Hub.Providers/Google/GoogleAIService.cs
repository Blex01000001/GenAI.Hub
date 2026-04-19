using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using GenerativeAI.Types;
using GenerativeAI;
using GenAI.Hub.Abstractions.Interfaces;
using GenAI.Hub.Abstractions.Models.Responses;
using GenAI.Hub.Abstractions.Models.Requests;
using GenAI.Hub.Abstractions.Models;
using GenAI.Hub.Abstractions.Exceptions;
using System.Diagnostics;
using Google.Protobuf;
using GenAI.Hub.Abstractions.Enums;
using GenAI.Hub.AppServices.Configuration;
using Microsoft.Extensions.Options;

namespace GenAI.Hub.Providers.Google
{
    public class GoogleAIService : IGenAiService
    {
        public AiProviderType ProviderType => AiProviderType.GoogleCloud;
        private readonly AiOptions.GoogleConfig _config;
        private readonly string _apiKey;

        // 建議：實際開發中 apiKey 通常透過 IOptions<GoogleSettings> 注入
        public GoogleAIService(IOptions<AiOptions> options)
        {
            _config = options.Value.Google;
            if(string.IsNullOrWhiteSpace(_config.ApiKey)) throw new GenAiBaseException("Google API Key is required.");
            _apiKey = _config.ApiKey;
        }

        public async Task<GenAiResponse> GetCompletionAsync(PromptRequest request, CancellationToken ct = default)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                // 執行非同步呼叫
                var model = new GenerativeModel(_apiKey, request.ModelName);
                var response = await model.GenerateContentAsync(MapRequest(request), ct);
                sw.Stop();
                // 封裝 Metadata
                var metadata = new GenAiResponse.GenAiMetadata
                {
                    PromptTokens = response.UsageMetadata?.PromptTokenCount ?? 0,
                    CompletionTokens = response.UsageMetadata?.CandidatesTokenCount ?? 0,
                    ModelName = request.ModelName,
                    TotalTokens = response.UsageMetadata?.TotalTokenCount ?? 0,
                    ExtraInfo = new Dictionary<string, object>
                    {
                        { "ResponseTokenCount", response.UsageMetadata?.ResponseTokenCount ?? 0 },
                        { "CachedContentTokenCount", response.UsageMetadata?.CachedContentTokenCount ?? 0 },
                        { "ThoughtsTokenCount", response.UsageMetadata?.ThoughtsTokenCount ?? 0 },
                        { "ToolUsePromptTokenCount", response.UsageMetadata?.ToolUsePromptTokenCount ?? 0 },
                        { "TrafficType", response.UsageMetadata?.TrafficType?.ToString() },
                        { "PromptTokensDetails", response.UsageMetadata.PromptTokensDetails != null 
                            ? JsonSerializer.Serialize(response.UsageMetadata.PromptTokensDetails) : null },
                        { "CandidatesTokensDetails", response.UsageMetadata.CandidatesTokensDetails != null 
                            ? JsonSerializer.Serialize(response.UsageMetadata.CandidatesTokensDetails) : null },
                        { "CacheTokensDetails", response.UsageMetadata.CacheTokensDetails != null 
                            ? JsonSerializer.Serialize(response.UsageMetadata.CacheTokensDetails) : null },
                        { "ResponseTokensDetails", response.UsageMetadata.ResponseTokensDetails != null 
                            ? JsonSerializer.Serialize(response.UsageMetadata.ResponseTokensDetails) : null },
                        { "ToolUsePromptTokensDetails", response.UsageMetadata.ToolUsePromptTokensDetails != null 
                            ? JsonSerializer.Serialize(response.UsageMetadata.ToolUsePromptTokensDetails) : null }
                    },
                    RawUsageJson = JsonSerializer.Serialize(response.UsageMetadata) // 完整保留原始資訊
                };

                return new GenAiResponse
                {
                    Content = response.Text ?? string.Empty,
                    IsSuccess = true,
                    CreateTime = DateTime.Now,
                    ElapsedTime = sw.Elapsed,
                    Metadata = metadata
                };
            }
            catch (Exception ex)
            {
                sw.Stop();
                // 將外部 SDK 異常包裝成自定義異常，確保 Processor 層不需要處理 Google 的特定 Exception
                throw new GenAiBaseException($"Google AI Provider Error: {ex.Message}", ex);
            }
        }
        private GenerateContentRequest MapRequest(PromptRequest request)
        {
            // 轉換通用選項至 Gemini 專用設定
            var parts = new List<Part>();
            // 如果有檔案，加入二進位零件 (InlineData)
            if (request.FileData != null && request.FileData.Length > 0)
            {
                parts.Add(new Part
                {
                    InlineData = new Blob
                    {
                        MimeType = request.MimeType,
                        Data = Convert.ToBase64String(request.FileData)
                    }
                });
            }

            // 加入文字 Prompt 零件
            parts.Add(new Part { Text = request.Prompt });

            // 組合成 Google 的請求物件
            return new GenerateContentRequest
            {
                Contents = { new Content { Role = "user", Parts = parts} },
                GenerationConfig = new GenerationConfig
                {
                    Temperature = (float)request.Temperature,
                    MaxOutputTokens = request.MaxTokens
                }
            };
        }
    }
}
