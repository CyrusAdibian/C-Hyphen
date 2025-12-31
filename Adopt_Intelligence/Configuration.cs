using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace C_Hyphen
{
    public partial class Core_AdI
    {
        public static void InitDefaults(string? configPath = null)
        {
            _enabled = false;
            _apiKey = "";
            model = "";
            maxTokens = null;
            CV_Enabled = false;
            LoadFromConfig(configPath);
        }

        private static void LoadFromConfig(string? path = null)
        {
            try
            {
                var baseDir = Program.ResolveProjectRoot();
                var defaultPath = Path.Combine(baseDir, "Adopt_Intelligence", "Config.yaml");
                var cfgPath = !string.IsNullOrEmpty(path) ? path : defaultPath;
                if (!File.Exists(cfgPath))
                {
                    var alt = Path.Combine(AppContext.BaseDirectory ?? baseDir, "Adopt_Intelligence", "Config.yaml");
                    if (File.Exists(alt)) cfgPath = alt;
                }
                if (!File.Exists(cfgPath)) return;

                _config = ParseSimpleYaml(cfgPath);

                _enabled = GetBool("C_Hyphen.Engine.CAI.Enabled") ?? _enabled;
                _apiKey = GetString("C_Hyphen.Engine.CAI.APIKey") ?? _apiKey;
                model = GetString("C_Hyphen.Engine.CAI.Model") ?? model;
                CV_Enabled = GetBool("C_Hyphen.Engine.CAI.Conversation.Enabled") ?? CV_Enabled;
            }
            catch(Exception ex)
            {
                System.Console.WriteLine(ex.Message);
            }
        }

        private static Dictionary<string, string> ParseSimpleYaml(string path)
        {
            var lines = File.ReadAllLines(path);
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var stack = new List<(int indent, string key)>();
            foreach (var raw in lines)
            {
                var line = raw.TrimEnd();
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (line.TrimStart().StartsWith("#")) continue;

                int indent = raw.Length - raw.TrimStart().Length;
                var parts = line.Split(':', 2);
                if (parts.Length < 1) continue;
                var key = parts[0].Trim();
                var value = parts.Length > 1 ? parts[1].Trim() : "";

                while (stack.Count > 0 && stack[^1].indent >= indent)
                    stack.RemoveAt(stack.Count - 1);

                stack.Add((indent, key));
                var pathKeys = stack.Select(s => s.key).ToArray();
                var fullKey = string.Join('.', pathKeys);

                if (!string.IsNullOrEmpty(value))
                {
                    value = value.Trim();
                    var hashIdx = value.IndexOf('#');
                    if (hashIdx >= 0) value = value.Substring(0, hashIdx).Trim();
                    if ((value.StartsWith("\"") && value.EndsWith("\"")) || (value.StartsWith("'") && value.EndsWith("'")))
                        value = value.Substring(1, value.Length - 2);
                    if (!string.IsNullOrEmpty(value)) result[fullKey] = value;
                }
            }
            return result;
        }

        private static string? GetString(string key) => _config.TryGetValue(key, out var v) ? v : null;

        private static bool? GetBool(string key)
        {
            if (!_config.TryGetValue(key, out var v)) return null;
            if (bool.TryParse(v, out var b)) return b;
            return null;
        }

        private static int? GetInt(string key)
        {
            if (!_config.TryGetValue(key, out var v)) return null;
            if (int.TryParse(v, out var i)) return i;
            return null;
        }

        private static string? ResolveApiKeyValue(string? configuredValue)
        {
            if (string.IsNullOrWhiteSpace(configuredValue)) return null;
            var fromEnv = Environment.GetEnvironmentVariable(configuredValue);
            if (!string.IsNullOrWhiteSpace(fromEnv)) return fromEnv;
            if (IsPlaceholder(configuredValue)) return null;
            return configuredValue;
        }

        private static bool IsPlaceholder(string value) =>
            value.StartsWith("YOUR_API_KEY", StringComparison.OrdinalIgnoreCase);
    }
}
