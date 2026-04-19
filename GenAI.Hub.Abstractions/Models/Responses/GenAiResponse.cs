using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GenAI.Hub.Abstractions.Models.Responses
{
    public class GenAiResponse
    {
        public string TaskId { get; set; }
        public string Content { get; set; }
        public string Message { get; set; }
        public bool IsSuccess { get; set; }
        public DateTime CreateTime { get; set; }
        public TimeSpan ElapsedTime { get; set; }
        public GenAiMetadata Metadata { get; set; } = null;
        public class GenAiMetadata
        {
            // --- 診斷與追蹤 ---
            public string ModelName { get; init; } // 實際回傳結果的模型名稱
            // --- 核心共用欄位 (所有 Provider 都有的) ---
            public int PromptTokens { get; init; }
            public int CompletionTokens { get; init; }
            public int TotalTokens { get; init; }


            // --- 彈性擴充區 (關鍵設計！) ---
            // 存放特定廠商才有的欄位，例如 Google 的 ThoughtsToken 或 OpenAI 的 Fingerprint
            public IReadOnlyDictionary<string, object> ExtraInfo { get; init; } = new Dictionary<string, object>();

            // 原始 JSON，用於除錯或 Log 紀錄
            public string RawUsageJson { get; init; }
        }
    }
}
