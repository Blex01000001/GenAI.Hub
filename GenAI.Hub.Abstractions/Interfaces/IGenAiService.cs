using GenAI.Hub.Abstractions.Enums;
using GenAI.Hub.Abstractions.Models.Requests;
using GenAI.Hub.Abstractions.Models.Responses;

namespace GenAI.Hub.Abstractions.Interfaces
{
    public interface IGenAiService
    {
        AiProviderType ProviderType { get; }
        Task<GenAiResponse> GetCompletionAsync(PromptRequest request, CancellationToken ct = default);
    }
}
