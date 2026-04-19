using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GenAI.Hub.AppServices.Models.Request
{
    public class PromptRequest
    {
        public string Prompt { get; set; }
        public byte[] FileData { get; set; } = null;
        public string MimeType { get; set; } = "application/pdf";
        public double Temperature { get; set; } = 1.0;
        public int? MaxTokens { get; set; } = 10000;
    }
}
