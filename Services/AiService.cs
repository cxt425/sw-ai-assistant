using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SWAIAssistant.Models;

namespace SWAIAssistant.Services
{
    /// <summary>
    /// 大模型接入服务：调用任意 OpenAI 兼容的 chat/completions 接口生成启发式提示。
    /// 服务商、API 地址、Key、模型名全部由 AiConfig 决定，使用者可自由切换。
    /// 特性：
    /// 1) 多模型名回退，某个型号下线时自动换下一个；
    /// 2) 可配置超时 + 异常兜底，断网时返回结构化错误而不是崩溃；
    /// 3) Key 来自配置或环境变量，绝不写死在代码里。
    /// </summary>
    public class AiService
    {
        private readonly AiConfig _config;

        /// <summary>使用配置创建对象。</summary>
        public AiService(AiConfig config)
        {
            _config = config ?? new AiConfig();
        }

        /// <summary>兼容旧写法：用默认配置 + 指定 Key 创建对象。</summary>
        public AiService(string apiKey)
        {
            _config = new AiConfig { ApiKey = (apiKey ?? "").Trim() };
        }

        /// <summary>Key 是否已配置（占位符视为未配置）。</summary>
        public bool IsConfigured { get { return _config.IsConfigured; } }

        /// <summary>当前使用的模型名（供界面显示）。</summary>
        public string ModelName { get { return _config.MainModel; } }

        /// <summary>当前服务商名称（供界面显示）。</summary>
        public string ProviderName { get { return _config.Provider; } }

        /// <summary>当前 API 地址（供设置窗口显示）。</summary>
        public string ApiUrl { get { return _config.ApiUrl; } }

        /// <summary>当前配置对象（设置窗口读取用）。</summary>
        public AiConfig Config { get { return _config; } }

        /// <summary>
        /// 根据提示词请求 AI 提示，返回 JSON 字符串 {"hint":"..."}。
        /// 顺序尝试配置中的模型，任一成功即返回；全部失败返回结构化错误 JSON。
        /// </summary>
        public async Task<string> GetHintAsync(string prompt)
        {
            if (!IsConfigured)
                return "{\"hint\":\"未配置 API Key，已使用本地规则提示\"}";

            if (string.IsNullOrWhiteSpace(_config.ApiUrl))
                return "{\"hint\":\"未配置 API 地址，请在「AI 设置」中填写\"}";

            string lastError = "";
            foreach (string model in _config.ModelList)
            {
                try
                {
                    string reply = await PostAsync(model, prompt);
                    if (!string.IsNullOrWhiteSpace(reply)) return reply;
                }
                catch (Exception ex)
                {
                    lastError = ex.Message;
                }
            }
            return "{\"hint\":\"AI 暂不可用（" + Truncate(lastError, 24) + "），已使用本地规则提示\"}";
        }

        /// <summary>向指定模型发起一次请求，提取纯 JSON 内容。</summary>
        private async Task<string> PostAsync(string model, string prompt)
        {
            using (HttpClient client = new HttpClient())
            {
                client.Timeout = TimeSpan.FromSeconds(_config.TimeoutSeconds > 0 ? _config.TimeoutSeconds : 30);
                client.DefaultRequestHeaders.Add("Authorization", "Bearer " + _config.EffectiveKey);

                var requestBody = new
                {
                    model = model,
                    messages = new[]
                    {
                        new { role = "system", content = "你是一个耐心的工程图学老师。严格按用户要求输出 JSON，不要多余文字。" },
                        new { role = "user", content = prompt }
                    },
                    temperature = 0.1
                };

                string json = JsonConvert.SerializeObject(requestBody);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await client.PostAsync(_config.ApiUrl, content);
                string result = await response.Content.ReadAsStringAsync();

                JObject obj = JObject.Parse(result);
                if (obj["error"] != null) return ""; // 让调用方尝试下一个模型
                string? raw = obj["choices"]?[0]?["message"]?["content"]?.ToString();
                if (string.IsNullOrWhiteSpace(raw)) return "";

                // 去掉可能的代码围栏
                return raw.Replace("```json", "").Replace("```", "").Trim();
            }
        }

        /// <summary>从 AI 回复里稳妥地取出 hint 字段；解析失败时给出兜底文案。</summary>
        public static string ParseHint(string reply)
        {
            try
            {
                JObject json = JObject.Parse(reply);
                return json["hint"]?.ToString() ?? "请检查尺寸与几何约束";
            }
            catch
            {
                return "请检查尺寸与几何约束";
            }
        }

        private static string Truncate(string text, int max)
        {
            if (string.IsNullOrEmpty(text)) return "未知错误";
            return text.Length <= max ? text : text.Substring(0, max) + "…";
        }
    }
}
