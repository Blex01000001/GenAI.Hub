using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GenAI.Hub.Abstractions.Exceptions
{
    /// <summary>
    /// 所有 GenAI 模組異常的基底類別
    /// </summary>
    public class GenAiBaseException : Exception
    {
        public GenAiBaseException(string message) : base(message) { }
        public GenAiBaseException(string message, Exception innerException) : base(message, innerException) { }
    }

    /// <summary>
    /// 判定為廠商 API 端的錯誤（如：429 Too Many Requests, 500 Server Error）
    /// </summary>
    public class GenAiTransientException : GenAiBaseException
    {
        public int? StatusCode { get; }
        public GenAiTransientException(string message, int? statusCode = null) : base(message) => StatusCode = statusCode;
    }

    /// <summary>
    /// 判定為客戶端請求錯誤（如：Prompt 太長、參數錯誤、API Key 無效）
    /// </summary>
    public class GenAiBadRequestException : GenAiBaseException
    {
        public GenAiBadRequestException(string message) : base(message) { }
    }

    /// <summary>
    /// 安全或內容過濾器攔截（AI 拒絕回答敏感問題）
    /// </summary>
    public class GenAiSafetyException : GenAiBaseException
    {
        public GenAiSafetyException(string message) : base(message) { }
    }
}
