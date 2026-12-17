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
    /// 大模型接入服务：调用任意 OpenAI 兼容的 chat/completions 接口。
    /// 服务商、API 地址、Key、模型名全部由 AiConfig 决定，使用者可自由切换。
    /// 特性：
    /// 1) 多模型名回退，某个型号下线时自动换下一个；
    /// 2) HTTP 错误分类（401/402/429/500）+ 429 自动重试；
    /// 3) 可配置超时 + 异常兜底，断网时返回结构化结果而不是崩溃；
    /// 4) Key 来自配置或环境变量，绝不写死在代码里；
    /// 5) 显式 UTF-8 编码，避免中文乱码。
    /// </summary>
    public class AiService
    {
        private readonly AiConfig _config;

        public AiService(AiConfig config) { _config = config ?? new AiConfig(); }
        public AiService(string apiKey) { _config = new AiConfig { ApiKey = (apiKey ?? "").Trim() }; }

        public bool IsConfigured { get { return _config.IsConfigured; } }
        public string ModelName { get { return _config.MainModel; } }
        public string ProviderName { get { return _config.Provider; } }
        public string ApiUrl { get { return _config.ApiUrl; } }
        public AiConfig Config { get { return _config; } }

        /// <summary>
        /// 生成启发式提示：返回 JSON 字符串 {"hint":"..."}。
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
                    string raw = await PostChatAsync(model,
                        "你是一个耐心的工程图学老师。严格按用户要求输出 JSON，不要多余文字。",
                        prompt, 0.1);
                    if (!string.IsNullOrWhiteSpace(raw)) return raw;
                }
                catch (Exception ex) { lastError = ex.Message; }
            }
            return "{\"hint\":\"AI 暂不可用（" + Truncate(lastError, 26) + "），已使用本地规则提示\"}";
        }

        /// <summary>
        /// 通用对话：给系统提示词与用户问题，返回纯文本回答（工程咨询用）。
        /// temperature 用配置值（默认 0.2，工程类问题降低随机性）。
        /// </summary>
        public async Task<string> ChatAsync(string systemPrompt, string userMessage)
        {
            if (!IsConfigured)
                return "（未配置 API Key，工程咨询需要 AI 支持。请在「AI 设置」中配置；规则库、模型体检、学情报告等仍可离线使用。）";
            if (string.IsNullOrWhiteSpace(_config.ApiUrl))
                return "（未配置 API 地址，请在「AI 设置」中填写。）";

            string lastError = "";
            double temp = _config.Temperature > 0 ? _config.Temperature : 0.2;
            foreach (string model in _config.ModelList)
            {
                try
                {
                    string raw = await PostChatAsync(model, systemPrompt, userMessage, temp);
                    if (!string.IsNullOrWhiteSpace(raw)) return raw;
                }
                catch (Exception ex) { lastError = ex.Message; }
            }
            return "（AI 暂不可用：" + Truncate(lastError, 40) + "）";
        }

        /// <summary>
        /// 真正的 HTTP 调用：多模型回退的每一次请求都走这里。
        /// 处理状态码分类、429 重试、error 字段、纯文本提取与 UTF-8。
        /// </summary>
        private async Task<string> PostChatAsync(string model, string systemPrompt,
            string userMessage, double temperature)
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
                        new { role = "system", content = systemPrompt },
                        new { role = "user", content = userMessage }
                    },
                    temperature = temperature
                };

                string json = JsonConvert.SerializeObject(requestBody);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                // 最多请求 3 次：首次 + 429 时重试 2 次
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    var response = await client.PostAsync(_config.ApiUrl, content);
                    string result = await response.Content.ReadAsStringAsync();

                    if (!response.IsSuccessStatusCode)
                    {
                        int code = (int)response.StatusCode;
                        if (code == 429 && attempt < 2)
                        {
                            await Task.Delay(1500 * (attempt + 1)); // 退避等待
                            continue;
                        }
                        throw new Exception(ClassifyHttpError(code, result));
                    }

                    JObject obj;
                    try { obj = JObject.Parse(result); }
                    catch { return result; } // 非 JSON 直接当纯文本返回

                    if (obj["error"] != null) return ""; // 让调用方尝试下一个模型
                    string? raw = obj["choices"]?[0]?["message"]?["content"]?.ToString();
                    if (string.IsNullOrWhiteSpace(raw)) return "";

                    // 去掉可能的代码围栏
                    return raw.Replace("```json", "").Replace("```", "").Trim();
                }
                return "";
            }
        }

        /// <summary>把 HTTP 状态码翻译成人能看懂的提示。</summary>
        private static string ClassifyHttpError(int code, string body)
        {
            switch (code)
            {
                case 401: return "API Key 错误或过期（请检查 AI 设置）";
                case 402: return "账户余额不足，请到服务商平台充值";
                case 403: return "无权限访问接口（检查地址与 Key）";
                case 429: return "请求太频繁，重试后仍被限流";
                case 500: return "服务商服务端故障，请稍后再试";
                case 503: return "服务暂不可用，请稍后再试";
                default: return "请求失败（HTTP " + code + "）";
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
