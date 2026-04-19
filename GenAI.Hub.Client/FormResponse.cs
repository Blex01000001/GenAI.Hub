using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace GenAI.Hub.Client
{
    public class FormResponse
    {
        [JsonPropertyName("status")]
        public string Status { get; set; }

        [JsonPropertyName("message")]
        public string Message { get; set; }


        // 外層的固定清單
        [JsonPropertyName("dimensions")]
        public List<TableRow> DataRows { get; set; } = new();
        public class TableRow
        {
            [JsonPropertyName("size_inch")]
            public string SizeInch { get; set; }

            [JsonPropertyName("size_mm")]
            public string SizeMm { get; set; }

            // 重點：內層使用 Dictionary 儲存所有動態欄位 (A, F, H, K, tag_no, item 等)
            [JsonPropertyName("dimensions")]
            public Dictionary<string, string> Details { get; set; } = new();
        }
    }
}
