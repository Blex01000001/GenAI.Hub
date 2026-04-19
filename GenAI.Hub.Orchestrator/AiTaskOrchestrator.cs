using GenAI.Hub.Abstractions.Interfaces;
using GenAI.Hub.Abstractions.Models;
using GenAI.Hub.Abstractions.Models.Requests;
using GenAI.Hub.Abstractions.Models.Responses;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using GenAI.Hub.Orchestrator.Common;
using System.Security.Cryptography;

namespace GenAI.Hub.Orchestrator
{
    public class AiTaskOrchestrator : IAiTaskOrchestrator
    {
        private readonly IEnumerable<IGenAiService> _aiServices;
        private readonly ILogger<IAiTaskOrchestrator> _logger;

        public AiTaskOrchestrator(IEnumerable<IGenAiService> aiServices, ILogger<IAiTaskOrchestrator> logger)
        {
            _aiServices = aiServices;
            _logger = logger;
        }

        public async Task<List<GenAiResponse>> ExecuteParallelAsync(OrchestrationRequest bigRequest, CancellationToken ct = default)
        {
            string pageTag = $"p{bigRequest.BaseRequest.PageIndex}";
            var tasks = new List<Task<GenAiResponse>>();
            foreach (var target in bigRequest.Targets)
            {
                // 1. 尋找對應的 Service
                var service = _aiServices.FirstOrDefault(s => s.ProviderType == target.Provider);
                if (service == null)
                {
                    Console.WriteLine($"[Error] Can not fount {target.Provider}");
                    _logger.LogError("Can not find provider: {Provider}", target.Provider);
                    continue;
                }

                // 2. 建立獨立的 Request 副本 (避免平行運算時的 ModelName 衝突)
                var individualRequest = CreateIndividualRequest(bigRequest.BaseRequest, target.ModelName);

                // 3. 呼叫「安全執行」方法並加入任務清單
                tasks.Add(SafeExecuteAsync(service, individualRequest, pageTag, ct));

            }

            // 4. 等待所有任務完成 (即便有失敗，也會回傳封裝好的錯誤 Response)
            var results = await Task.WhenAll(tasks);
            return results.ToList();
        }
        /// <summary>
        /// 安全地執行單一 AI 請求，確保異常被封裝而非拋出
        /// </summary>
        private async Task<GenAiResponse> SafeExecuteAsync(IGenAiService service, PromptRequest request, string pageTag, CancellationToken ct)
        {
            string taskId = Guid.NewGuid().ToString();
            string shortGuid = taskId.Substring(0, 4);
            string providerName = service.ProviderType.ToString();
            string contentFileName = $"{pageTag}-{providerName}-{request.ModelName}-Response";
            try
            {
                _logger.LogInformation($"[{shortGuid}] [Submit] {providerName} {request.ModelName}");
                Console.WriteLine($"[{shortGuid}] [Submit] {service.ProviderType} {request.ModelName}");
                var response = await service.GetCompletionAsync(request, ct);
                if (response.IsSuccess)
                {
                    _logger.LogInformation($"[{shortGuid}] [Success] {providerName} {response.Metadata.ModelName}");
                    _logger.LogInformation($"[{shortGuid}] [Response] Elapsed Time: {response.ElapsedTime.TotalSeconds} s");
                    _logger.LogInformation($"[{shortGuid}] [Response] Total Tokens: {response.Metadata.TotalTokens:N0}");
                    Console.WriteLine($"[{shortGuid}] [Success] {service.ProviderType} {response.Metadata.ModelName}");
                    Console.WriteLine($"[{shortGuid}] [Response] Elapsed Time: {response.ElapsedTime.TotalSeconds} s");
                    Console.WriteLine($"[{shortGuid}] [Response] Total Tokens: {response.Metadata.TotalTokens:N0}");
                    using (_logger.BeginScope(new Dictionary<string, object> { ["FileName"] = contentFileName }))
                        _logger.LogInformation(response.Content);
                }
                response.TaskId = taskId;
                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);
                Console.WriteLine($"[{shortGuid}] [Error] {service.ProviderType} {request.ModelName}");
                Console.WriteLine($"[{shortGuid}] [Message] Content:\n{ex.Message}");
                return new GenAiResponse
                {
                    TaskId = taskId,
                    IsSuccess = false,
                    Content = $"[{shortGuid}] [Error] {service.ProviderType} ({request.ModelName})",
                    Message = ex.Message,
                    Metadata = new GenAiResponse.GenAiMetadata { ModelName = request.ModelName }
                };
            }
        }
        /// <summary>
        /// 建立 PromptRequest 的淺拷貝
        /// </summary>
        private PromptRequest CreateIndividualRequest(PromptRequest baseRequest, string modelName)
        {
            return new PromptRequest
            {
                Prompt = baseRequest.Prompt,
                FileData = baseRequest.FileData,
                MimeType = baseRequest.MimeType,
                Temperature = baseRequest.Temperature,
                MaxTokens = baseRequest.MaxTokens,
                ModelName = modelName
            };
        }
    }
}
