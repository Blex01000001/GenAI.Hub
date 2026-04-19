using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GenAI.Hub.AppServices.Configuration
{
    public class AiOptions
    {
        public const string SectionName = "AiServices";
        public GoogleConfig Google { get; set; } = new();
        public OpenAIConfig OpenAI { get; set; } = new();
        public xAIConfig xAI { get; set; } = new();
        public AnthropicConfig Anthropic { get; set; } = new();

        public class GoogleConfig
        {
            public string ApiKey { get; set; } = string.Empty;
            //public string AssistantId { get; set; } = string.Empty; // 特定參數放這裡
        }

        public class OpenAIConfig
        {
            public string ApiKey { get; set; } = string.Empty;
            public string? AssistantId { get; set; } // 這是 OpenAI 特有的
        }
        public class xAIConfig
        {
            public string ApiKey { get; set; } = string.Empty;
        }
        public class AnthropicConfig
        {
            public string ApiKey { get; set; } = string.Empty;
        }
    }
}
