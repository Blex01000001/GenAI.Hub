using GenAI.Hub.Abstractions.Enums;
using GenAI.Hub.Abstractions.Exceptions;
using GenAI.Hub.Abstractions.Interfaces;
using GenAI.Hub.Abstractions.Models;
using GenAI.Hub.Abstractions.Models.Requests;
using GenAI.Hub.Abstractions.Models.Responses;
using GenAI.Hub.AppServices.Configuration;
using Microsoft.Extensions.Options;
using OpenAI;
using OpenAI.Assistants;
using OpenAI.Files;
using System.Diagnostics;
#pragma warning disable OPENAI001

namespace GenAI.Hub.Providers.OpenAI
{
    public class OpenAIService : IGenAiService
    {
        public AiProviderType ProviderType => AiProviderType.OpenAiCloud;

        private readonly OpenAIClient _client;
        private readonly AssistantClient _assistantClient;
        private readonly OpenAIFileClient _fileClient;
        private readonly string _assistantId;
        private readonly AiOptions.OpenAIConfig _config;

        public OpenAIService(IOptions<AiOptions> options)
        {
            _config = options.Value.OpenAI;
            if (string.IsNullOrWhiteSpace(_config.ApiKey)) throw new GenAiBaseException("OpenAI API Key is required.");
            if (string.IsNullOrWhiteSpace(_config.AssistantId)) throw new GenAiBaseException("OpenAI AssistantId is required.");

            _client = new OpenAIClient(options.Value.OpenAI.ApiKey);
            _assistantClient = _client.GetAssistantClient();
            _fileClient = _client.GetOpenAIFileClient();
            _assistantId = _config.AssistantId;
        }

        public async Task<GenAiResponse> GetCompletionAsync(PromptRequest request, CancellationToken ct = default)
        {
            var sw = Stopwatch.StartNew();
            string? fileId = null;

            try
            {
                // 🔥 判斷是否需要檔案
                bool hasFile = request.FileData?.Length > 0;

                if (hasFile)
                    fileId = await UploadFileAsync(request.FileData, ct);

                // 🔥 建立 Thread + Run（一次完成）
                var threadRun = await CreateThreadRunAsync(request, fileId, hasFile, ct);

                // 🔥 等待完成
                await WaitForCompletionAsync(threadRun.ThreadId, threadRun.Id, ct);

                // 🔥 取得結果
                var content = await GetLastMessageAsync(threadRun.ThreadId, ct);

                return new GenAiResponse
                {
                    Content = content,
                    IsSuccess = true,
                    ElapsedTime = sw.Elapsed,
                    Metadata = new GenAiResponse.GenAiMetadata { ModelName = request.ModelName }
                };
            }
            catch (Exception ex)
            {
                throw new GenAiBaseException($"OpenAI Assistant 執行失敗: {ex.Message}", ex);
            }
            finally
            {
                sw.Stop();
                if (fileId != null)
                    await SafeDeleteFileAsync(fileId, ct);
            }
        }

        // =========================
        // 🔹 File
        // =========================
        private async Task<string> UploadFileAsync(byte[] data, CancellationToken ct)
        {
            using var ms = new MemoryStream(data);
            string fileName = $"upload_{DateTime.UtcNow.Ticks}.pdf";

            var file = await _fileClient.UploadFileAsync(
                ms,
                fileName,
                FileUploadPurpose.Assistants,
                ct);
            Console.WriteLine($"file.Id: {file.Value.Id}");
            return file.Value.Id;
        }

        private async Task SafeDeleteFileAsync(string fileId, CancellationToken ct)
        {
            try
            {
                await _fileClient.DeleteFileAsync(fileId, ct);
            }
            catch
            {
                // log but don't throw
            }
        }

        // =========================
        // 🔹 Thread + Run
        // =========================
        private async Task<ThreadRun> CreateThreadRunAsync(
            PromptRequest request,
            string? fileId,
            bool hasFile,
            CancellationToken ct)
        {
            var message = new ThreadInitializationMessage(
                MessageRole.User,
                new[] { MessageContent.FromText(request.Prompt) }
            );

            // 🔥 自動判斷是否需要工具
            if (hasFile && fileId != null)
            {
                message.Attachments.Add(
                    new MessageCreationAttachment(
                        fileId,
                        new List<ToolDefinition>
                        {
                        ToolDefinition.CreateFileSearch()
                        }));
            }

            var options = new ThreadCreationOptions();
            options.InitialMessages.Add(message);

            return await _assistantClient.CreateThreadAndRunAsync(
                _assistantId,
                options,
                null,
                ct);
        }

        // =========================
        // 🔹 Polling（強化版）
        // =========================
        private async Task WaitForCompletionAsync(string threadId, string runId, CancellationToken ct)
        {
            var timeout = TimeSpan.FromSeconds(60);
            var start = DateTime.UtcNow;

            while (true)
            {
                var run = await _assistantClient.GetRunAsync(threadId, runId, ct);
                var status = run.Value.Status;
                if (status == RunStatus.Completed)
                {
                    return;
                }

                if (status == RunStatus.Failed ||
                    status == RunStatus.Cancelled ||
                    status == RunStatus.Expired)
                {
                    throw new GenAiBaseException($"Run failed: {status}");
                }

                if (DateTime.UtcNow - start > timeout)
                    throw new TimeoutException("OpenAI run timeout");

                await Task.Delay(1000, ct);
            }
        }

        // =========================
        // 🔹 Message
        // =========================
        private async Task<string> GetLastMessageAsync(string threadId, CancellationToken ct)
        {
            var messages = _assistantClient.GetMessagesAsync(
                threadId,
                new MessageCollectionOptions
                {
                    Order = MessageCollectionOrder.Descending
                });

            await foreach (var msg in messages.WithCancellation(ct))
            {
                return msg.Content.FirstOrDefault()?.Text
                       ?? throw new Exception("Message content empty");
            }

            throw new Exception("Thread 中找不到任何訊息");
        }
    }
    #region
    //public class OpenAIService : IGenAiService
    //{
    //    public AiProviderType ProviderType => AiProviderType.OpenAiCloud;
    //    private readonly OpenAIClient _client;
    //    private readonly AssistantClient _assistantClient;
    //    private readonly OpenAIFileClient _fileClient;
    //    public OpenAIService(string apiKey)
    //    {
    //        if (string.IsNullOrWhiteSpace(apiKey)) throw new GenAiBaseException("OpenAI API Key is required.");
    //        _client = new OpenAIClient(apiKey);
    //        _assistantClient = _client.GetAssistantClient();
    //        _fileClient = _client.GetOpenAIFileClient();
    //    }
    //    public async Task<GenAiResponse> GetCompletionAsync(PromptRequest request, CancellationToken ct = default)
    //    {
    //        var sw = Stopwatch.StartNew();
    //        string fileId = null;
    //        string threadId = null;

    //        try
    //        {
    //            // 1. 處理檔案上傳
    //            fileId = await UploadFileIfPresentAsync(request, ct);

    //            // 2. 建立 Thread 並發送初始訊息
    //            threadId = await CreateThreadWithFileAsync(request, fileId, ct);

    //            // 3. 執行並輪詢直到完成
    //            var runId = await ExecuteAndPollStatusAsync(threadId, request.ModelName, ct);

    //            // 4. 取得並解析最後的回應
    //            var content = await GetLastMessageAsync(threadId, ct);

    //            sw.Stop();
    //            return new GenAiResponse
    //            {
    //                Content = content,
    //                IsSuccess = true,
    //                ElapsedTime = sw.Elapsed,
    //                Metadata = new GenAiMetadata { ModelName = request.ModelName }
    //            };
    //        }
    //        catch (Exception ex)
    //        {
    //            sw.Stop();
    //            throw new GenAiBaseException($"OpenAI Assistant 執行失敗: {ex.Message}", ex);
    //        }
    //        finally
    //        {
    //            // 5. 確保資源清理
    //            await CleanupResourcesAsync(fileId, ct);
    //        }
    //    }
    //    private async Task<string> UploadFileIfPresentAsync(PromptRequest request, CancellationToken ct)
    //    {
    //        if (request.FileData == null || request.FileData.Length == 0) return null;

    //        using var ms = new MemoryStream(request.FileData);
    //        // 檔名可以加入時間戳記避免衝突
    //        string fileName = $"upload_{DateTime.Now.Ticks}.pdf";
    //        OpenAIFile file = await _fileClient.UploadFileAsync(ms, fileName, FileUploadPurpose.Assistants, ct);
    //        Console.WriteLine($"file.Id: {file.Id}");
    //        return file.Id;
    //    }
    //    private async Task<string> CreateThreadWithFileAsync(PromptRequest request, string fileId, CancellationToken ct)
    //    {
    //        var threadOptions = new ThreadCreationOptions();
    //        var message = new ThreadInitializationMessage(MessageRole.User, new[] { MessageContent.FromText(request.Prompt) });

    //        if (!string.IsNullOrEmpty(fileId))
    //        {
    //            message.Attachments.Add(new MessageCreationAttachment(fileId, new List<ToolDefinition> { ToolDefinition.CreateFileSearch() }));
    //        }

    //        threadOptions.InitialMessages.Add(message);
    //        ThreadRun threadRun = await _assistantClient.CreateThreadAndRunAsync("asst_doPd55rHTStQ9T2k8rIbD4Xg", threadOptions, null, ct);

    //        return threadRun.ThreadId;
    //    }
    //    private async Task<string> ExecuteAndPollStatusAsync(string threadId, string modelName, CancellationToken ct)
    //    {
    //        // 取得當前的 Run (因為我們是用 CreateThreadAndRun，所以要先拿到 RunId)
    //        var runs = _assistantClient.GetRunsAsync(threadId, new RunCollectionOptions { PageSizeLimit = 1 });
    //        ThreadRun run = null;
    //        await foreach (var r in runs.WithCancellation(ct))
    //        {
    //            run = r;
    //            break;
    //        }
    //        while (run.Status == RunStatus.Queued || run.Status == RunStatus.InProgress)
    //        {
    //            await Task.Delay(1000, ct); // 每一秒詢問一次
    //            run = await _assistantClient.GetRunAsync(threadId, run.Id, ct);
    //        }

    //        if (run.Status != RunStatus.Completed)
    //        {
    //            throw new GenAiBaseException($"Assistant 執行異常，狀態為: {run.Status}");
    //        }

    //        return run.Id;
    //    }
    //    private async Task<string> GetLastMessageAsync(string threadId, CancellationToken ct)
    //    {
    //        // 注意：部分版本 SDK 的選項類別名稱可能是 MessageQueryOptions
    //        var messages = _assistantClient.GetMessagesAsync(threadId, new MessageCollectionOptions
    //        {
    //            Order = MessageCollectionOrder.Descending
    //        });

    //        await foreach (var message in messages.WithCancellation(ct))
    //        {
    //            // 取得第一筆資料後就 return，達到 FirstAsync 的效果
    //            return message.Content[0].Text;
    //        }

    //        throw new Exception("Thread 中找不到任何訊息。");
    //    }

    //    private async Task CleanupResourcesAsync(string fileId, CancellationToken ct)
    //    {
    //        if (!string.IsNullOrEmpty(fileId))
    //        {
    //            await _fileClient.DeleteFileAsync(fileId, ct);
    //        }
    //    }

    //    //public async Task<GenAiResponse> GetCompletionAsync_OLD(PromptRequest request, CancellationToken ct = default)
    //    //{
    //    //    var sw = Stopwatch.StartNew();
    //    //    try
    //    //    {
    //    //        // 配置 OpenAI 專屬選項
    //    //        var options = new ChatCompletionOptions
    //    //        {
    //    //            Temperature = (float?)request.Temperature,
    //    //            MaxOutputTokenCount = request.MaxTokens
    //    //        };
    //    //        // 執行非同步呼叫
    //    //        List<ChatMessage> messages = new()
    //    //        {
    //    //            new UserChatMessage(request.Prompt)
    //    //        };
    //    //        ChatCompletion completion = await _client.CompleteChatAsync(messages, options, ct);

    //    //        sw.Stop();
    //    //        // 轉譯 Metadata (將 OpenAI 格式揉進統一規格)
    //    //        var metadata = new GenAiMetadata
    //    //        {
    //    //            PromptTokens = completion.Usage.InputTokenCount,
    //    //            CompletionTokens = completion.Usage.OutputTokenCount,
    //    //            ModelName = _modelName,
    //    //            // 存放 OpenAI 特有的 Fingerprint 或 FinishReason
    //    //            ExtraInfo = new Dictionary<string, object>
    //    //            {
    //    //                { "SystemFingerprint", completion.SystemFingerprint ?? string.Empty },
    //    //                { "FinishReason", completion.FinishReason.ToString() }
    //    //            },
    //    //            RawUsageJson = JsonSerializer.Serialize(completion.Usage)
    //    //        };
    //    //        return new GenAiResponse
    //    //        {
    //    //            Content = completion.Content[0].Text ?? string.Empty,
    //    //            IsSuccess = true,
    //    //            ElapsedTime = sw.Elapsed,
    //    //            Metadata = metadata
    //    //        };
    //    //    }
    //    //    catch (Exception ex)
    //    //    {
    //    //        sw.Stop();
    //    //        throw new GenAiBaseException($"OpenAI Provider Error ({_modelName}): {ex.Message}", ex);
    //    //    }
    //    //}
    //}
    #endregion
}
