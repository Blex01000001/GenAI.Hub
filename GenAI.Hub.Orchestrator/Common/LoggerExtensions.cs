using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GenAI.Hub.Orchestrator.Common
{
    public static class LoggerExtensions
    {
        // 進入 Operation 範圍 (只需在 Orchestrator 最外層呼叫一次)
        public static IDisposable BeginOperation(this ILogger logger, string operationId)
        {
            return logger.BeginScope(new Dictionary<string, object> { ["OperationId"] = operationId });
        }

        // 進入特定 Provider 的 Log 範圍
        public static IDisposable BeginProviderScope(this ILogger logger, string provider, string modelName, string pageTag ,string logType)
        {
            return logger.BeginScope(new Dictionary<string, object>
            {
                ["Page"] = pageTag,
                ["Provider"] = provider,
                ["Model"] = modelName.Replace(":", "-"),
                ["LogType"] = logType
            });
        }
    }
}
