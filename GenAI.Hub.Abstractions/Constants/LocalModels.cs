using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GenAI.Hub.Abstractions.Constants
{
    public static class LocalModels
    {
        public const string Gemma3_27B = "gemma3:27b";
        public const string Gemma3_12B = "gemma3:12b";
        public const string Gemma3_4B = "gemma3:4b";

        public const string GptOss_120B = "gpt-oss:120b";
        public const string GptOss_20B = "gpt-oss:20b";

        public const string DeepSeek_R1_8B = "deepseek-r1:8b";


        public const string Qwen3_Coder_30B = "qwen3-coder:30b";
        public const string Qwen3_VL_30B = "qwen3-vl:30b";
        public const string Qwen3_VL_8B = "qwen3-vl:8b";
        public const string Qwen3_VL_4B = "qwen3-vl:4b";
        public const string Qwen3_30B = "qwen3:30b";
        public const string Qwen3_8B = "qwen3:8b";
        public const string Qwen3_4B = "qwen3:4b";

        public const string Llama3_8B = "llama3.1:8b";

        public const string Mixtral_8x7B_Q3 = "mixtral:8x7b-instruct-v0.1-q3_K_M";


        public const string Default = Gemma3_27B;
    }
}
