using GenAI.Hub.Abstractions.Enums;
using GenAI.Hub.Abstractions.Exceptions;
using GenAI.Hub.Abstractions.Interfaces;
using GenAI.Hub.Abstractions.Models.Requests;
using GenAI.Hub.Abstractions.Models.Responses;
using GenAI.Hub.Abstractions.Models;
using GenerativeAI.Types;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Anthropic.SDK;
using Anthropic.SDK.Messaging;
using AnthropicImage = Anthropic.SDK.Messaging.ImageSource;
using GenAI.Hub.AppServices.Configuration;
using Microsoft.Extensions.Options;

namespace GenAI.Hub.Providers.Anthropic
{
    public class AnthropicAIService : IGenAiService
    {
        public AiProviderType ProviderType => AiProviderType.Anthropic;
        private readonly AiOptions.AnthropicConfig _config;
        private readonly string _apiKey;

        public AnthropicAIService(IOptions<AiOptions> options)
        {
            _config = options.Value.Anthropic;
            if (string.IsNullOrWhiteSpace(_config.ApiKey)) throw new GenAiBaseException("Anthropic API Key is required.");
            _apiKey = _config.ApiKey;
        }

        public async Task<GenAiResponse> GetCompletionAsync(PromptRequest request, CancellationToken ct = default)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                var client = new AnthropicClient(_apiKey);
                var parameters = MapRequest(request);
                var response = await client.Messages.GetClaudeMessageAsync(parameters, ct);
                sw.Stop();

                var metadata = new GenAiResponse.GenAiMetadata
                {
                    PromptTokens = response.Usage.InputTokens,
                    CompletionTokens = response.Usage.OutputTokens,
                    TotalTokens = response.Usage.InputTokens + response.Usage.OutputTokens,
                    ModelName = request.ModelName,
                    ExtraInfo = new Dictionary<string, object>
                {
                    { "MessageId", response.Id },
                    { "StopReason", response.StopReason },
                    { "Role", response.Role }
                },
                    RawUsageJson = JsonSerializer.Serialize(response.Usage)
                };

                // ✅ 修正點 5：正確取得文字回應，需 cast 為 TextContent
                var textContent = response.Content
                    .OfType<TextContent>()
                    .FirstOrDefault();

                return new GenAiResponse
                {
                    Content = textContent?.Text ?? string.Empty,
                    IsSuccess = true,
                    CreateTime = DateTime.Now,
                    ElapsedTime = sw.Elapsed,
                    Metadata = metadata
                };
            }
            catch (Exception ex)
            {
                sw.Stop();
                throw new GenAiBaseException($"Anthropic Provider Error: {ex.Message}", ex);
            }
        }

        private MessageParameters MapRequest(PromptRequest request)
        {
            // ✅ 修正點 1：使用 ContentBase 子類別，而非 ContentBlock
            var contentBlocks = new List<ContentBase>();

            if (request.FileData != null && request.FileData.Length > 0)
            {
                var base64Data = Convert.ToBase64String(request.FileData);
                var source = new AnthropicImage
                {
                    Type = SourceType.base64,
                    MediaType = request.MimeType,
                    Data = base64Data
                };

                // ✅ 修正點 4：PDF 用 DocumentContent，圖片用 ImageContent
                if (request.MimeType == "application/pdf")
                {
                    contentBlocks.Add(new DocumentContent
                    {
                        Source = new DocumentSource
                        {
                            Type = SourceType.base64,
                            MediaType = "application/pdf",
                            Data = base64Data
                        }
                    });
                }
                else
                {
                    contentBlocks.Add(new ImageContent
                    {
                        Source = new AnthropicImage
                        {
                            Type = SourceType.base64,
                            MediaType = request.MimeType,
                            Data = base64Data
                        }
                    });
                }
            }

            contentBlocks.Add(new TextContent
            {
                Text = request.Prompt
            });

            return new MessageParameters
            {
                Model = request.ModelName,
                // ✅ 修正點 2 & 3：使用 RoleType.User，Message 用物件初始化語法
                Messages = new List<Message>
            {
                new Message
                {
                    Role = RoleType.User,
                    Content = contentBlocks
                }
            },
                MaxTokens = request.MaxTokens ?? 4096,
                Temperature = (decimal)request.Temperature
            };
        }
    }
}
