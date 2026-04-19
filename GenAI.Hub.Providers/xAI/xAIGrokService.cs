using GenAI.Hub.Abstractions.Enums;
using GenAI.Hub.Abstractions.Exceptions;
using GenAI.Hub.Abstractions.Interfaces;
using GenAI.Hub.Abstractions.Models.Requests;
using GenAI.Hub.Abstractions.Models.Responses;
using GenAI.Hub.Abstractions.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Text.Json.Serialization;
using GenerativeAI.Types;
using System.Net.Http.Json;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Microsoft.Extensions.Options;
using GenAI.Hub.AppServices.Configuration;


namespace GenAI.Hub.Providers.xAI
{
    public class xAIGrokService : IGenAiService
    {
        public AiProviderType ProviderType => AiProviderType.xAIGrok;
        private readonly AiOptions.xAIConfig _config;

        private readonly string _apiKey;
        private readonly HttpClient _httpClient;

        private const string ResponsesUrl = "https://api.x.ai/v1/responses";
        private const string FilesUrl = "https://api.x.ai/v1/files";
        private string _fileId;

        public xAIGrokService(IOptions<AiOptions> options)
        {
            _config = options.Value.xAI;
            if (string.IsNullOrWhiteSpace(_config.ApiKey)) throw new GenAiBaseException("xAI API Key is required.");
            _apiKey = _config.ApiKey;
            _httpClient = new HttpClient();
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        }

        public async Task<GenAiResponse> GetCompletionAsync(PromptRequest request, CancellationToken ct = default)
        {
            var sw = Stopwatch.StartNew();

            try
            {
                // 上傳檔案
                _fileId = await UploadFileAsync(request.FileData, request.FileName);

                // 針對檔案進行詢問
                string response = await ChatWithFileAsync(_fileId, request);
                sw.Stop();

                return MapResponse(response, sw.Elapsed);
            }
            catch (Exception ex)
            {
                sw.Stop();
                throw new GenAiBaseException($"xAi Provider Error: {ex.Message}", ex);
            }
            finally
            {
                if (!string.IsNullOrEmpty(_fileId)) await DeleteFileAsync(_fileId, ct);
            }


            //------------------------------------------------------------------------------------------------------

            //try
            //{
            //    if (HasFile(request))
            //    {
            //        fileId = await UploadFileAsync(request.FileData!, request.MimeType!, ct);
            //    }

            //    var payload = BuildResponsesPayload(request, fileId);
            //    var jsonContent = BuildJsonContent(payload);

            //    var httpResponse = await _httpClient.PostAsync(ResponsesUrl, jsonContent, ct);

            //    if (!httpResponse.IsSuccessStatusCode)
            //    {
            //        var errorBody = await httpResponse.Content.ReadAsStringAsync(ct);
            //        throw new GenAiBaseException($"Grok API Error ({httpResponse.StatusCode}): {errorBody}");
            //    }

            //    var responseBody = await httpResponse.Content.ReadAsStringAsync(ct);
            //    using var doc = JsonDocument.Parse(responseBody);
            //    var root = doc.RootElement;

            //    sw.Stop();

            //    // 解析新 API 的回應結構
            //    var output = root.GetProperty("output");
            //    var firstOutput = output[0];

            //    string content = firstOutput.TryGetProperty("content", out var contentProp)
            //        ? contentProp.GetString() ?? string.Empty
            //        : string.Empty;

            //    var usage = root.TryGetProperty("usage", out var u) ? u : default;

            //    var metadata = new GenAiMetadata
            //    {
            //        PromptTokens = usage.TryGetProperty("input_tokens", out var pt) ? pt.GetInt32() : 0,
            //        CompletionTokens = usage.TryGetProperty("output_tokens", out var ot) ? ot.GetInt32() : 0,
            //        TotalTokens = usage.TryGetProperty("total_tokens", out var tt) ? tt.GetInt32() : 0,
            //        ModelName = request.ModelName ?? "grok-3",
            //        ExtraInfo = new Dictionary<string, object>
            //        {
            //            ["ResponseId"] = root.GetProperty("id").GetString(),
            //            ["IsAgentic"] = root.TryGetProperty("is_agentic", out var ia) && ia.GetBoolean()
            //        },
            //        RawUsageJson = responseBody
            //    };

            //    return new GenAiResponse
            //    {
            //        Content = content,
            //        IsSuccess = true,
            //        CreateTime = DateTime.Now,
            //        ElapsedTime = sw.Elapsed,
            //        Metadata = metadata
            //    };
            //}
            //catch (Exception ex)
            //{
            //    sw.Stop();
            //    throw new GenAiBaseException($"xAI Grok Provider Error: {ex.Message}", ex);
            //}
            //finally
            //{
            //    if (!string.IsNullOrEmpty(fileId))
            //    {
            //        await DeleteFileAsync(fileId, ct);
            //    }
            //}
        }

        //private static bool HasFile(PromptRequest request)
        //{
        //    return request.FileData?.Length > 0 == true &&
        //           !string.IsNullOrWhiteSpace(request.MimeType);
        //}

        //private static object BuildResponsesPayload(PromptRequest request, string? fileId = null)
        //{
        //    var contentItems = new List<object>();

        //    // 重要：file 必須與 text 放在同一個 message 的 content 陣列中
        //    if (!string.IsNullOrEmpty(fileId))
        //    {
        //        contentItems.Add(new { type = "file", file_id = fileId });
        //    }

        //    contentItems.Add(new { type = "text", text = request.Prompt ?? string.Empty });

        //    var input = new[]
        //    {
        //    new
        //        {
        //            type = "message",
        //            role = "user",
        //            content = contentItems
        //        }
        //    };

        //    return new
        //    {
        //        model = request.ModelName ?? "grok-3",   // grok-3 或 grok-3-mini
        //        input = input,
        //        temperature = Math.Clamp(request.Temperature, 0.0, 2.0),
        //        max_output_tokens = request.MaxTokens > 0 ? request.MaxTokens : 8192,
        //        stream = false
        //    };
        //}

        //private static StringContent BuildJsonContent(object payload)
        //{
        //    var options = new JsonSerializerOptions
        //    {
        //        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        //    };

        //    var json = JsonSerializer.Serialize(payload, options);
        //    return new StringContent(json, Encoding.UTF8, "application/json");
        //}

        private async Task<string> UploadFileAsync(byte[] fileData, string fileName = "upload.pdf")
        {
            using var content = new MultipartFormDataContent();
            var fileContent = new ByteArrayContent(fileData);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");

            content.Add(fileContent, "file", fileName);
            content.Add(new StringContent("assistants"), "purpose");
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

            var response = await _httpClient.PostAsync(FilesUrl, content);
            response.EnsureSuccessStatusCode();

            var jsonResponse = await response.Content.ReadAsStringAsync();
            dynamic result = JsonConvert.DeserializeObject(jsonResponse);
            return result.id;
        }
        public async Task<string> ChatWithFileAsync(string fileId, PromptRequest request)
        {
            var requestBody = new
            {
                model = request.ModelName, // 使用支援檔案功能的模型
                input = new[]
                {
                    new
                    {
                        role = "user",
                        content = new object[] {
                            new { type = "input_text", text = request.Prompt },
                            new { type = "input_file", file_id = fileId }
                        }
                    }
                }
            };

            var requestJson = new StringContent(
                JsonConvert.SerializeObject(requestBody),
                Encoding.UTF8,
                "application/json"
            );

            var response = await _httpClient.PostAsync(ResponsesUrl, requestJson);
            response.EnsureSuccessStatusCode();

            var jsonResponse = await response.Content.ReadAsStringAsync();
            dynamic result = JsonConvert.DeserializeObject(jsonResponse);

            //// 根據官方 JS 範例解析 output 陣列
            //string textResult = "";
            //foreach (var message in result.output)
            //{
            //    if (message.role == "assistant")
            //    {
            //        foreach (var content in message.content)
            //        {
            //            if (content.type == "output_text")
            //            {
            //                textResult = content.text;
            //            }
            //        }
            //    }
            //}
            return jsonResponse;
        }

        //    private static string GetFileExtension(string mimeType) => mimeType.ToLower() switch
        //    {
        //        "application/pdf" => "pdf",
        //        "image/jpeg" or "image/jpg" => "jpg",
        //        "image/png" => "png",
        //        "text/plain" => "txt",
        //        _ => "bin"
        //    };

        private async Task DeleteFileAsync(string fileId, CancellationToken ct)
        {
            try
            {
                var response = await _httpClient.DeleteAsync($"{FilesUrl}/{fileId}", ct);
                response.EnsureSuccessStatusCode();
            }
            catch
            {

            }
        }

        private GenAiResponse MapResponse(string rawJson, TimeSpan elapsedTime)
        {
            var grok = JObject.Parse(rawJson);

            var outputElement = grok["output"]?.FirstOrDefault(o => o["type"]?.ToString() == "message");
            var contentText = outputElement?["content"]?.FirstOrDefault(c => c["type"]?.ToString() == "output_text")?["text"]?.ToString();

            var usage = grok["usage"];
            int promptTokens = usage?["input_tokens"]?.Value<int>() ?? 0;
            int completionTokens = usage?["output_tokens"]?.Value<int>() ?? 0;
            int totalTokens = usage?["total_tokens"]?.Value<int>() ?? 0;

            return new GenAiResponse
            {
                TaskId = grok["id"]?.ToString(),
                Content = contentText,
                Message = "Success", // 或根據 grok["status"] 判定
                IsSuccess = grok["status"]?.ToString() == "completed",
                CreateTime = DateTime.Now,
                ElapsedTime = elapsedTime,
                Metadata = new GenAiResponse.GenAiMetadata
                {
                    PromptTokens = promptTokens,
                    CompletionTokens = completionTokens,
                    TotalTokens = totalTokens,
                    ModelName = grok["model"]?.ToString(),
                    RawUsageJson = usage?.ToString(Formatting.None),

                    // 將 grok 特有的資訊放入 ExtraInfo
                    ExtraInfo = new Dictionary<string, object>
                    {
                        { "CreatedAt", grok["created_at"] },
                        { "CompletedAt", grok["completed_at"] },
                        { "ReasoningTokens", usage?["output_tokens_details"]?["reasoning_tokens"] },
                        { "CachedTokens", usage?["input_tokens_details"]?["cached_tokens"] },
                        { "CostInUsdTicks", usage?["cost_in_usd_ticks"]}
                    }
                }
            };
        }

    #region 純文字可用 檔案不行
        //public class xAIGrokService : IGenAiService
        //{
        //    public AiProviderType ProviderType => AiProviderType.xAIGrok;

        //    private readonly string _apiKey;
        //    private readonly HttpClient _httpClient;

        //    private const string ChatCompletionsUrl = "https://api.x.ai/v1/chat/completions";
        //    private const string FilesUrl = "https://api.x.ai/v1/files";

        //    public xAIGrokService(string apiKey)
        //    {
        //        if (string.IsNullOrWhiteSpace(apiKey))
        //            throw new GenAiBaseException("xAI API Key is required.");

        //        _apiKey = apiKey;
        //        _httpClient = new HttpClient();
        //        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        //    }

        //    public async Task<GenAiResponse> GetCompletionAsync(PromptRequest request, CancellationToken ct = default)
        //    {
        //        var sw = Stopwatch.StartNew();
        //        string? fileId = null;

        //        try
        //        {
        //            // === 明確判斷是否有檔案 ===
        //            if (HasFile(request))
        //            {
        //                fileId = await UploadFileAsync(request.FileData!, request.MimeType!, ct);
        //            }

        //            // 建構請求 payload
        //            var payload = BuildChatCompletionPayload(request, fileId);
        //            var jsonContent = new StringContent(
        //                JsonSerializer.Serialize(payload, new JsonSerializerOptions { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull }),
        //                Encoding.UTF8,
        //                "application/json");

        //            var httpResponse = await _httpClient.PostAsync(ChatCompletionsUrl, jsonContent, ct);

        //            if (!httpResponse.IsSuccessStatusCode)
        //            {
        //                var errorBody = await httpResponse.Content.ReadAsStringAsync(ct);
        //                throw new GenAiBaseException($"Grok API Error ({httpResponse.StatusCode}): {errorBody}");
        //            }

        //            var responseBody = await httpResponse.Content.ReadAsStringAsync(ct);
        //            using var doc = JsonDocument.Parse(responseBody);
        //            var root = doc.RootElement;

        //            sw.Stop();

        //            var usage = root.GetProperty("usage");
        //            var firstChoice = root.GetProperty("choices")[0].GetProperty("message");

        //            var metadata = new GenAiMetadata
        //            {
        //                PromptTokens = usage.GetProperty("prompt_tokens").GetInt32(),
        //                CompletionTokens = usage.GetProperty("completion_tokens").GetInt32(),
        //                TotalTokens = usage.GetProperty("total_tokens").GetInt32(),
        //                ModelName = request.ModelName ?? "grok-3-mini",
        //                ExtraInfo = new Dictionary<string, object>
        //            {
        //                { "Id", root.GetProperty("id").GetString() },
        //                { "IsAgentic", root.TryGetProperty("is_agentic", out var ia) && ia.GetBoolean() }
        //            },
        //                RawUsageJson = responseBody
        //            };

        //            return new GenAiResponse
        //            {
        //                Content = firstChoice.GetProperty("content").GetString() ?? string.Empty,
        //                IsSuccess = true,
        //                CreateTime = DateTime.Now,
        //                ElapsedTime = sw.Elapsed,
        //                Metadata = metadata
        //            };
        //        }
        //        catch (Exception ex)
        //        {
        //            sw.Stop();
        //            throw new GenAiBaseException($"xAI Grok Provider Error: {ex.Message}", ex);
        //        }
        //        finally
        //        {
        //            // 無論成功或失敗都嘗試清理檔案（保護隱私）
        //            if (!string.IsNullOrEmpty(fileId))
        //            {
        //                await DeleteFileAsync(fileId, ct);
        //            }
        //        }
        //    }

        //    /// <summary>
        //    /// 明確且集中的檔案判斷邏輯
        //    /// </summary>
        //    private static bool HasFile(PromptRequest request)
        //    {
        //        return request.FileData != null
        //            && request.FileData.Length > 0
        //            && !string.IsNullOrWhiteSpace(request.MimeType);
        //    }

        //    /// <summary>
        //    /// 建構 Grok Chat Completion API 的 Payload
        //    /// </summary>
        //    private static object BuildChatCompletionPayload(PromptRequest request, string? fileId = null)
        //    {
        //        var messages = new List<object>();

        //        if (!string.IsNullOrEmpty(fileId))
        //        {
        //            // 支援多模態 (text + file)
        //            messages.Add(new
        //            {
        //                role = "user",
        //                content = new object[]
        //                {
        //                new { type = "text", text = request.Prompt },
        //                new { type = "file", file = new { file_id = fileId } }
        //                }
        //            });
        //        }
        //        else
        //        {
        //            messages.Add(new
        //            {
        //                role = "user",
        //                content = request.Prompt
        //            });
        //        }

        //        return new
        //        {
        //            model = request.ModelName ?? "grok-3-mini",
        //            messages = messages,
        //            temperature = request.Temperature > 0 ? request.Temperature : 0.7,
        //            max_tokens = request.MaxTokens > 0 ? request.MaxTokens : 8192,
        //            stream = false
        //        };
        //    }

        //    private async Task<string> UploadFileAsync(byte[] fileData, string mimeType, CancellationToken ct)
        //    {
        //        using var content = new MultipartFormDataContent();
        //        var fileContent = new ByteArrayContent(fileData);
        //        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse(mimeType);

        //        string fileName = $"upload_{DateTime.UtcNow.Ticks}.pdf"; // 可依 mimeType 動態調整副檔名
        //        content.Add(fileContent, "file", fileName);
        //        content.Add(new StringContent("assistants"), "purpose");

        //        var response = await _httpClient.PostAsync(FilesUrl, content, ct);
        //        response.EnsureSuccessStatusCode();

        //        var json = await response.Content.ReadAsStringAsync(ct);
        //        using var doc = JsonDocument.Parse(json);
        //        return doc.RootElement.GetProperty("id").GetString()!;
        //    }

        //    private async Task DeleteFileAsync(string fileId, CancellationToken ct)
        //    {
        //        try
        //        {
        //            await _httpClient.DeleteAsync($"{FilesUrl}/{fileId}", ct);
        //        }
        //        catch
        //        {
        //            // 刪除失敗不應該影響主要流程，僅記錄 Log 即可
        //        }
        //    }
        //}
        #endregion
        //public class xAIGrokService : IGenAiService
        //{
        //    public AiProviderType ProviderType => AiProviderType.xAIGrok;
        //    private readonly string _apiKey;
        //    //private const string BaseUrl = "https://api.x.ai/v1/chat/completions";
        //    private const string BaseUrl = "https://api.x.ai/v1/responses";
        //    private const string FilesUrl = "https://api.x.ai/v1/files";

        //    public xAIGrokService(string apiKey)
        //    {
        //        if (string.IsNullOrWhiteSpace(apiKey))
        //            throw new GenAiBaseException("xAI API Key is required.");
        //        _apiKey = apiKey;
        //    }

        //    public async Task<GenAiResponse> GetCompletionAsync(PromptRequest request, CancellationToken ct = default)
        //    {
        //        var sw = Stopwatch.StartNew();
        //        string fileId = null;
        //        using var client = new HttpClient();
        //        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

        //        try
        //        {
        //            // 1. 如果有檔案，先走 Files API 上傳
        //            if (request.FileData != null && request.FileData.Length > 0)
        //            {
        //                fileId = await UploadFileToxAIAsync(request.FileData, request.MimeType, ct);
        //            }

        //            // 2. 準備 Grok 請求物件 (傳入 fileId)
        //            var payload = MapResponseRequest(request, fileId);
        //            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        //            // 3. 發送 POST 請求
        //            var httpResponse = await client.PostAsync(BaseUrl, jsonContent, ct);

        //            // 如果失敗，抓取錯誤詳情再拋出
        //            if (!httpResponse.IsSuccessStatusCode)
        //            {
        //                var errorBody = await httpResponse.Content.ReadAsStringAsync(ct);
        //                throw new GenAiBaseException($"Grok API Error ({httpResponse.StatusCode}): {errorBody}");
        //            }

        //            var responseBody = await httpResponse.Content.ReadAsStringAsync(ct);
        //            using var doc = JsonDocument.Parse(responseBody);
        //            var root = doc.RootElement;

        //            sw.Stop();

        //            // 4. 解析結果
        //            var usage = root.GetProperty("usage");
        //            var choices = root.GetProperty("choices");
        //            var firstChoice = choices[0].GetProperty("message");

        //            var metadata = new GenAiMetadata
        //            {
        //                PromptTokens = usage.GetProperty("prompt_tokens").GetInt32(),
        //                CompletionTokens = usage.GetProperty("completion_tokens").GetInt32(),
        //                TotalTokens = usage.GetProperty("total_tokens").GetInt32(),
        //                ModelName = request.ModelName,
        //                ExtraInfo = new Dictionary<string, object>
        //            {
        //                { "Id", root.GetProperty("id").GetString() },
        //                { "IsAgentic", root.TryGetProperty("is_agentic", out var ia) && ia.GetBoolean() }
        //            },
        //                RawUsageJson = responseBody
        //            };

        //            return new GenAiResponse
        //            {
        //                Content = firstChoice.GetProperty("content").GetString() ?? string.Empty,
        //                IsSuccess = true,
        //                CreateTime = DateTime.Now,
        //                ElapsedTime = sw.Elapsed,
        //                Metadata = metadata
        //            };
        //        }
        //        catch (Exception ex)
        //        {
        //            sw.Stop();
        //            throw new GenAiBaseException($"xAI Grok Provider Error: {ex.Message}", ex);
        //        }
        //        finally
        //        {
        //            // 5. 結束前刪除檔案，保護隱私並節省空間
        //            if (!string.IsNullOrEmpty(fileId))
        //            {
        //                await DeleteFileFromxAIAsync(fileId, ct);
        //            }
        //        }
        //    }
        //    private static object MapResponseRequest(ChatRequest request, string? fileId = null)
        //    {
        //        var messages = new List<object>();

        //        // 如果有上傳檔案，加入 file 類型的訊息
        //        if (!string.IsNullOrEmpty(fileId))
        //        {
        //            messages.Add(new
        //            {
        //                role = "user",
        //                content = new object[]
        //                {
        //            new { type = "text", text = request.Message},
        //            new { type = "file", file = new { file_id = fileId } }
        //                }
        //            });
        //        }
        //        else
        //        {
        //            messages.Add(new
        //            {
        //                role = "user",
        //                content = request.Message
        //            });
        //        }

        //        return new
        //        {
        //            model = "grok-3-mini",                    // 或是 "grok-3-mini" / "grok-2-1212"
        //            messages = messages,
        //            temperature = request.Temperature > 0 ? request.Temperature : 0.7,
        //            max_tokens = request.MaxTokens > 0 ? request.MaxTokens : 8192,
        //            stream = false
        //        };
        //    }
        //    private object MapRequest(PromptRequest request, string fileId)
        //    {
        //        // 建立內容陣列，文字 Prompt 是必備的
        //        var contentArray = new List<object>
        //    {
        //        new { type = "text", text = request.Prompt }
        //    };

        //        // 如果有 fileId，則以附件形式加入
        //        if (!string.IsNullOrEmpty(fileId))
        //        {
        //            contentArray.Add(new
        //            {
        //                type = "file",
        //                file_id = fileId
        //            });
        //        }

        //        return new
        //        {
        //            model = request.ModelName,
        //            messages = new[] { new { role = "user", content = contentArray } },
        //            temperature = request.Temperature,
        //            max_tokens = request.MaxTokens,
        //            stream = false
        //        };
        //    }

        //    private async Task<string> UploadFileToxAIAsync(byte[] fileData, string mimeType, CancellationToken ct)
        //    {
        //        using var client = new HttpClient();
        //        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

        //        using var content = new MultipartFormDataContent();
        //        var fileContent = new ByteArrayContent(fileData);
        //        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse(mimeType);

        //        // 檔名加入 ticks 避免衝突
        //        string fileName = $"pipe_draw_{DateTime.Now.Ticks}.pdf";
        //        content.Add(fileContent, "file", fileName);
        //        content.Add(new StringContent("assistants"), "purpose");

        //        var response = await client.PostAsync(FilesUrl, content, ct);
        //        response.EnsureSuccessStatusCode();

        //        var json = await response.Content.ReadAsStringAsync();
        //        using var doc = JsonDocument.Parse(json);
        //        return doc.RootElement.GetProperty("id").GetString();
        //    }

        //    private async Task DeleteFileFromxAIAsync(string fileId, CancellationToken ct)
        //    {
        //        try
        //        {
        //            using var client = new HttpClient();
        //            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

        //            // 呼叫 DELETE 接口
        //            await client.DeleteAsync($"{FilesUrl}/{fileId}", ct);
        //        }
        //        catch
        //        {
        //            // 刪除失敗通常不影響主程式結果，可記錄 log 但不拋出
        //        }
        //    }
        //}
        //public class xAIGrokService : IGenAiService
        //{
        //    public AiProviderType ProviderType => AiProviderType.xAIGrok;
        //    private readonly string _apiKey;
        //    private const string BaseUrl = "https://api.x.ai/v1/chat/completions";
        //    //private const string BaseUrl = "https://api.x.ai/v1/completions";

        //    public xAIGrokService(string apiKey)
        //    {
        //        if (string.IsNullOrWhiteSpace(apiKey))
        //            throw new GenAiBaseException("xAI API Key is required.");
        //        _apiKey = apiKey;
        //    }

        //    public async Task<GenAiResponse> GetCompletionAsync(PromptRequest request, CancellationToken ct = default)
        //    {
        //        var sw = Stopwatch.StartNew();
        //        using var client = new HttpClient();
        //        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

        //        try
        //        {
        //            // 1. 準備 Grok 請求物件 (採 OpenAI 相容格式)
        //            var payload = MapRequest(request);
        //            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        //            // 2. 發送 POST 請求
        //            var httpResponse = await client.PostAsync(BaseUrl, jsonContent, ct);
        //            httpResponse.EnsureSuccessStatusCode();

        //            var responseBody = await httpResponse.Content.ReadAsStringAsync(ct);
        //            using var doc = JsonDocument.Parse(responseBody);
        //            var root = doc.RootElement;

        //            sw.Stop();

        //            // 3. 解析 Grok 特有的 Usage 結構
        //            var usage = root.GetProperty("usage");
        //            var choices = root.GetProperty("choices");
        //            var firstChoice = choices[0].GetProperty("message");

        //            var metadata = new GenAiMetadata
        //            {
        //                PromptTokens = usage.GetProperty("prompt_tokens").GetInt32(),
        //                CompletionTokens = usage.GetProperty("completion_tokens").GetInt32(),
        //                TotalTokens = usage.GetProperty("total_tokens").GetInt32(),
        //                ModelName = request.ModelName,
        //                ExtraInfo = new Dictionary<string, object>
        //            {
        //                { "Id", root.GetProperty("id").GetString() },
        //                { "SystemFingerprint", root.TryGetProperty("system_fingerprint", out var sf) ? sf.GetString() : null },
        //                // Grok 特有的：如果啟動了工具搜尋
        //                { "IsAgentic", root.TryGetProperty("is_agentic", out var ia) && ia.GetBoolean() }
        //            },
        //                RawUsageJson = responseBody // 完整保留以便後續分析
        //            };

        //            return new GenAiResponse
        //            {
        //                Content = firstChoice.GetProperty("content").GetString() ?? string.Empty,
        //                IsSuccess = true,
        //                CreateTime = DateTime.Now,
        //                ElapsedTime = sw.Elapsed,
        //                Metadata = metadata
        //            };
        //        }
        //        catch (Exception ex)
        //        {
        //            sw.Stop();
        //            throw new GenAiBaseException($"xAI Grok Provider Error: {ex.Message}", ex);
        //        }
        //    }

        //    private object MapRequest(PromptRequest request)
        //    {
        //        var messages = new List<object>();
        //        string fileId = null;
        //        // 處理多模態/檔案內容
        //        // Grok-4 支援直接在 content 陣列中放入 image_url 或透過檔案 ID
        //        var contentArray = new List<object>
        //        {
        //            new { type = "text", text = request.Prompt }
        //        };

        //        if (request.FileData != null && request.FileData.Length > 0)
        //        {
        //            // 判斷是圖片還是 PDF (Grok-2-vision 以上支援圖片，Grok-4 支援 PDF 分析)
        //            if (request.MimeType.Contains("image"))
        //            {
        //                contentArray.Add(new
        //                {
        //                    type = "image_url",
        //                    image_url = new { url = $"data:{request.MimeType};base64,{Convert.ToBase64String(request.FileData)}" }
        //                });
        //            }
        //            else
        //            {
        //                // 注意：PDF 在 Grok 中通常建議先透過 Files API 上傳取得 ID
        //                // 這裡示範 Inline 處理 (如果 API 支援)
        //                contentArray.Add(new
        //                {
        //                    type = "file",
        //                    data = Convert.ToBase64String(request.FileData),
        //                    mime_type = request.MimeType
        //                });
        //            }
        //        }

        //        return new
        //        {
        //            model = request.ModelName,
        //            messages = new[] { new { role = "user", content = contentArray } },
        //            temperature = request.Temperature,
        //            max_tokens = request.MaxTokens,
        //            // Grok 專屬：開啟檔案搜尋與聯網功能 (視需求開啟)
        //            stream = false
        //        };
        //    }
        //}
}
}
