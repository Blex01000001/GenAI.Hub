using GenAI.Hub.Abstractions.Models.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GenAI.Hub.Abstractions.Models.Requests
{
    public class OrchestrationRequest
    {
        public PromptRequest BaseRequest { get; set; }
        public List<ServiceTarget> Targets { get; set; }

        public OrchestrationRequest()
        {
            Targets = new List<ServiceTarget>();
        }

        public OrchestrationRequest(PromptRequest baseRequest, List<ServiceTarget> targets)
        {
            BaseRequest = baseRequest;
            Targets = targets;
        }
    }
}
