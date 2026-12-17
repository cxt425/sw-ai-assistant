using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;

namespace SWAIAssistant.Models
{
    /// <summary>
    /// AI 配置模型：使用者可自由选择服务商、API 地址、Key 与模型名。
    /// 配置保存在程序目录下的 ai-config.json，不写死在代码里。
    /// </summary>
    public class AiConfig
    {
        /// <summary>服务商名称（如 智谱GLM / DeepSeek / 自定义）</summary>
        public string Provider { get; set; } = "智谱GLM";

        /// <summary>OpenAI 兼容的 chat/completions 完整地址</summary>
        public string ApiUrl { get; set; } = "https://open.bigmodel.cn/api/paas/v4/chat/completions";

        /// <summary>API Key（优先取此处；为空时回退到环境变量）</summary>
        public string ApiKey { get; set; } = "";

        /// <summary>模型名，多个用英文逗号分隔，按顺序尝试</summary>
        public string Models { get; set; } = "glm-4-flash,glm-4-air,glm-4-plus";

        /// <summary>请求超时秒数</summary>
        public int TimeoutSeconds { get; set; } = 30;

        /// <summary>回答随机性：工程类问题建议 0.2 左右，越低越稳定。</summary>
        public double Temperature { get; set; } = 0.2;

        /// <summary>配置文件路径（程序目录下）</summary>
        [JsonIgnore]
        public string ConfigPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ai-config.json"); }
        }

        /// <summary>解析模型名列表，去掉空白项；为空时给一个默认值。</summary>
        [JsonIgnore]
        public List<string> ModelList
        {
            get
            {
                var list = new List<string>();
                if (!string.IsNullOrWhiteSpace(Models))
                {
                    foreach (var part in Models.Split(','))
                    {
                        string m = part.Trim();
                        if (m.Length > 0 && !list.Contains(m)) list.Add(m);
                    }
                }
                if (list.Count == 0) list.Add("glm-4-flash");
                return list;
            }
        }

        /// <summary>实际生效的 Key：配置里填了就用配置，否则读环境变量。</summary>
        [JsonIgnore]
        public string EffectiveKey
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(ApiKey) && ApiKey != "YOUR_API_KEY_HERE")
                    return ApiKey.Trim();
                // 按服务商给出的环境变量名兜底
                string envName = Preset.Find(Provider)?.KeyEnvVar ?? "ZHIPU_API_KEY";
                return (Environment.GetEnvironmentVariable(envName) ?? "").Trim();
            }
        }

        /// <summary>是否已配置好 Key。</summary>
        [JsonIgnore]
        public bool IsConfigured
        {
            get
            {
                string k = EffectiveKey;
                return k.Length > 10 && k != "YOUR_API_KEY_HERE";
            }
        }

        /// <summary>当前主模型名（供界面显示）。</summary>
        [JsonIgnore]
        public string MainModel { get { return ModelList[0]; } }

        /// <summary>从本地配置文件加载；文件不存在或解析失败时返回一份默认配置。</summary>
        public static AiConfig Load()
        {
            try
            {
                var probe = new AiConfig();
                if (File.Exists(probe.ConfigPath))
                {
                    string json = File.ReadAllText(probe.ConfigPath, Encoding.UTF8);
                    var cfg = JsonConvert.DeserializeObject<AiConfig>(json);
                    if (cfg != null) return cfg;
                }
            }
            catch { /* 配置损坏时用默认值，不影响启动 */ }
            return new AiConfig();
        }

        /// <summary>保存配置到本地 JSON 文件。</summary>
        public void Save()
        {
            string json = JsonConvert.SerializeObject(this, Formatting.Indented);
            File.WriteAllText(ConfigPath, json, Encoding.UTF8);
        }

        /// <summary>服务商预设：一键填充常用服务商的地址、模型与环境变量名。</summary>
        public class Preset
        {
            public string Name { get; set; } = "";
            public string ApiUrl { get; set; } = "";
            public string Models { get; set; } = "";
            public string KeyEnvVar { get; set; } = "";

            private static readonly List<Preset> All = new List<Preset>
            {
                new Preset { Name = "智谱GLM", ApiUrl = "https://open.bigmodel.cn/api/paas/v4/chat/completions", Models = "glm-4-flash,glm-4-air,glm-4-plus", KeyEnvVar = "ZHIPU_API_KEY" },
                new Preset { Name = "DeepSeek", ApiUrl = "https://api.deepseek.com/v1/chat/completions", Models = "deepseek-chat", KeyEnvVar = "DEEPSEEK_API_KEY" },
                new Preset { Name = "通义千问", ApiUrl = "https://dashscope.aliyuncs.com/compatible-mode/v1/chat/completions", Models = "qwen-plus,qwen-turbo", KeyEnvVar = "DASHSCOPE_API_KEY" },
                new Preset { Name = "OpenAI", ApiUrl = "https://api.openai.com/v1/chat/completions", Models = "gpt-4o-mini,gpt-3.5-turbo", KeyEnvVar = "OPENAI_API_KEY" },
                new Preset { Name = "月之暗面 Kimi", ApiUrl = "https://api.moonshot.cn/v1/chat/completions", Models = "moonshot-v1-8k", KeyEnvVar = "MOONSHOT_API_KEY" },
                new Preset { Name = "Ollama(本地)", ApiUrl = "http://localhost:11434/v1/chat/completions", Models = "qwen2.5", KeyEnvVar = "OLLAMA_API_KEY" },
                new Preset { Name = "自定义", ApiUrl = "", Models = "", KeyEnvVar = "SWAI_API_KEY" }
            };

            /// <summary>所有预设（供设置窗口下拉框使用）。</summary>
            public static List<Preset> GetAll() { return All; }

            /// <summary>按名称查找预设，找不到返回 null。</summary>
            public static Preset? Find(string name)
            {
                return All.Find(p => p.Name == name);
            }
        }
    }
}
