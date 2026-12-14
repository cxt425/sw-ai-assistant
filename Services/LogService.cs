using System;
using System.IO;
using System.Text;

namespace SWAIAssistant.Services
{
    /// <summary>
    /// 结构化日志服务：把每次诊断动作写入本地日志，供学情分析消费。
    /// 日志格式固定为 6 段，与 LearningAnalytics 的解析约定一致：
    /// 时间 | 特征 | 错误类型 | 提示层级 | 动作 | 耗时毫秒
    /// </summary>
    public class LogService
    {
        private const string LogFile = "DiagnosisLog.txt";

        /// <summary>写一条完整的结构化日志。</summary>
        public void WriteLog(string featureName, string errorType, string hintLevel, string action, long elapsedMs = 0)
        {
            string line = string.Format("{0} | {1} | {2} | {3} | {4} | {5}\n",
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                featureName, errorType, hintLevel, action, elapsedMs);
            File.AppendAllText(LogFile, line, Encoding.UTF8);
        }

        /// <summary>兼容旧版的两参数写法。</summary>
        public void WriteLog(string featureName, string status)
        {
            WriteLog(featureName, "", "", status, 0);
        }

        /// <summary>日志文件完整路径。</summary>
        public string LogPath { get { return LogFile; } }
    }
}
