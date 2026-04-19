using GenAI.Hub.Abstractions.Models.Requests;
using GenAI.Hub.Abstractions.Models.Responses;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GenAI.Hub.Orchestrator
{
    public interface IAiTaskOrchestrator
    {
        Task<List<GenAiResponse>> ExecuteParallelAsync(OrchestrationRequest bigRequest, CancellationToken ct = default);
    }
}
