using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GenAI.Hub.Abstractions.Models.Requests
{
    public class PromptRequest
    {
        public string ModelName { get; set; }
        public string Prompt { get; set; }
        public string FileName { get; set; } = "upload.pdf";
        public int PageIndex { get; set; } = 1;
        public byte[] FileData { get; set; } = null;
        public string MimeType { get; set; } = "application/pdf";
        public double Temperature { get; set; } = 1.0;
        public int? MaxTokens { get; set; } = 10000;
    }
}
