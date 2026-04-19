using GenAI.Hub.Abstractions.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GenAI.Hub.Abstractions.Models.Common
{
    public class ServiceTarget
    {
        public AiProviderType Provider { get; set; }
        public string ModelName { get; set; }

        public ServiceTarget() { }

        public ServiceTarget(AiProviderType provider, string modelName)
        {
            Provider = provider;
            ModelName = modelName;
        }
    }
}
