using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using OpenAI.Responses;
using System.ClientModel;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using System.Diagnostics;

namespace C_Hyphen
{
    public partial class Core_AdI
    {
        public static bool? _enabled;
        public static string? _apiKey;
        public static string? model;
        #pragma warning disable CA2211
        public static int? maxTokens;
        #pragma warning restore CA2211
        public static bool? CV_Enabled;
        private static Dictionary<string, string> _config = new(StringComparer.OrdinalIgnoreCase);
        public static async Task RunAsync()
        {
            LoadFromConfig();

            if (_enabled != true)
            {
                System.Console.WriteLine("Adopt Intelligence is disabled. Enable it in Adopt_Intelligence/Config.yaml.");
                return;
            }

            if (string.IsNullOrWhiteSpace(_apiKey))
            {
                System.Console.WriteLine("Adopt Intelligence is enabled but no API Key is set.");
                return;
            }

            if (string.IsNullOrWhiteSpace(model))
            {
                System.Console.WriteLine("Adopt Intelligence is enabled but no model is set.");
                return;
            }

            var apiKey = ResolveApiKeyValue(_apiKey);
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                System.Console.WriteLine("Adopt Intelligence is enabled but the configured API Key is empty or placeholder. Set a valid key or environment variable.");
                return;
            }

            var errPath = Path.Combine(Program.ResolveProjectRoot(), "src", "ExeptErr.json");
            if (!File.Exists(errPath)) return;

            var errMessages = ReadErrors(errPath);
            if (errMessages.Count == 0) return;

            #pragma warning disable OPENAI001
            try
            {
                var responsesClient = new ResponsesClient(model!, apiKey);
                foreach (var err in errMessages)
                {
                    Console.ResetColor();
                    var prompt = BuildPrompt(err);
                    using var spinnerCts = new CancellationTokenSource();
                    var spinner = RunSpinner("Generating", spinnerCts.Token);
                    var response = await responsesClient.CreateResponseAsync(prompt, previousResponseId: null, cancellationToken: CancellationToken.None);
                    spinnerCts.Cancel();
                    await spinner;
                    System.Console.WriteLine();
                    var text = ExtractResponseText(response);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        System.Console.WriteLine("\n=== Adopt Intelligence ===");
                        System.Console.WriteLine(text.Trim());
                        System.Console.WriteLine("==========================\n\n");
                    }
                }
            }
            catch (Exception ex)
            {
                var msg = ex.Message ?? string.Empty;
                if (msg.Contains("429", StringComparison.OrdinalIgnoreCase) || msg.Contains("insufficient_quota", StringComparison.OrdinalIgnoreCase))
                {
                    System.Console.WriteLine("Adopt Intelligence unavailable: API quota exceeded for the configured key.");
                }
                else
                {
                    System.Console.WriteLine($"Adopt Intelligence failed to respond: {ex.Message}");
                }
            }
            #pragma warning restore OPENAI001

        }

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

        private static List<ErrInfo> ReadErrors(string path)
        {
            try
            {
                var json = File.ReadAllText(path);
                var list = new List<ErrInfo>();

                var doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var el in doc.RootElement.EnumerateArray())
                    {
                        var info = FromElement(el);
                        if (info != null) list.Add(info);
                    }
                }
                else
                {
                    var info = FromElement(doc.RootElement);
                    if (info != null) list.Add(info);
                }
                return list;
            }
            catch
            {
                return new List<ErrInfo>();
            }

            static ErrInfo? FromElement(JsonElement el)
            {
                try
                {
                    string type = el.GetProperty("type").GetString() ?? "Unknown";
                    string kind = el.GetProperty("kind").GetString() ?? "error";
                    string message = el.GetProperty("message").GetString() ?? "";
                    int line = el.TryGetProperty("line", out var l) ? l.GetInt32() : 0;
                    int column = el.TryGetProperty("column", out var c) ? c.GetInt32() : 0;
                    int endLine = el.TryGetProperty("endLine", out var eline) ? eline.GetInt32() : line;
                    int endColumn = el.TryGetProperty("endColumn", out var ecol) ? ecol.GetInt32() : column;
                    var snippet = GetSnippet(el);
                    var (finalEndLine, finalEndColumn) = ComputeRange(line, column, endLine, endColumn, snippet);
                    return new ErrInfo(type, kind, message, line, column, finalEndLine, finalEndColumn, snippet);
                }
                catch { return null; }
            }
        }

        private static (int endLine, int endColumn) ComputeRange(int line, int column, int endLine, int endColumn, string? snippet)
        {
            var finalEndLine = endLine > 0 ? endLine : line;
            var finalEndColumn = endColumn > 0 ? endColumn : column;
            if (finalEndLine <= 0 || column <= 0) return (finalEndLine, finalEndColumn);

            if ((endColumn <= 0 || endColumn == column) && !string.IsNullOrEmpty(snippet))
            {
                int startIdx = Math.Max(0, Math.Min(column - 1, snippet.Length - 1));
                int len = 0;
                for (int i = startIdx; i < snippet.Length; i++)
                {
                    char ch = snippet[i];
                    if (char.IsLetterOrDigit(ch) || ch == '_') len++;
                    else
                    {
                        if (len == 0) len = 1;
                        break;
                    }
                }
                if (len == 0) len = 1;
                finalEndColumn = column + len - 1;
            }
            return (finalEndLine, finalEndColumn);
        }

        private static string? GetSnippet(JsonElement el)
        {
            if (el.TryGetProperty("snippet", out var sn) && sn.ValueKind == JsonValueKind.String)
            {
                var s = sn.GetString();
                if (!string.IsNullOrWhiteSpace(s)) return s;
            }
            return ExtractLineContent(el);
        }

        private static string? ExtractLineContent(JsonElement el)
        {
            try
            {
                if (!el.TryGetProperty("source", out var srcEl)) return null;
                var src = srcEl.GetString();
                if (string.IsNullOrEmpty(src)) return null;
                var line = el.TryGetProperty("line", out var l) ? l.GetInt32() : 0;
                if (line <= 0) return null;
                var lines = src.Replace("\r", "").Split('\n');
                if (line - 1 < 0 || line - 1 >= lines.Length) return null;
                return lines[line - 1];
            }
            catch { return null; }
        }

        private record ErrInfo(string Type, string Kind, string Message, int Line, int Column, int EndLine, int EndColumn, string? Snippet);

        private static string BuildPrompt(ErrInfo err)
        {
            var sb = new StringBuilder();
            sb.AppendLine("You are an expert C# developer. Provide a concise explanation of the error and suggest a minimal fix.");
            sb.AppendLine($"Type: {err.Type} (kind: {err.Kind})");
            sb.AppendLine($"Location: line {err.Line}, col {err.Column} to line {err.EndLine}, col {err.EndColumn}");
            sb.AppendLine($"Message: {err.Message}");
            if (!string.IsNullOrWhiteSpace(err.Snippet))
            {
                sb.AppendLine("Code:");
                sb.AppendLine(err.Snippet);
            }

            if (CV_Enabled == true)
            {
                sb.AppendLine("Return JSON with keys CorrectedSnippet, Line, Column, End_Line, End_Column, explanation.");
            }
            else
            {
                sb.AppendLine("Return a short textual suggestion.");
            }
            return sb.ToString();
        }

        #pragma warning disable OPENAI001
        private static string ExtractResponseText(ClientResult<ResponseResult> response)
        {
            try
            {
                var value = response.Value;
                var text = TryExtractText(value);
                if (!string.IsNullOrWhiteSpace(text)) return text!;

                var raw = response.GetRawResponse();
                if (raw?.ContentStream != null)
                {
                    if (raw.ContentStream.CanSeek) raw.ContentStream.Position = 0;
                    using var reader = new StreamReader(raw.ContentStream, leaveOpen: true);
                    return reader.ReadToEnd();
                }
            }
            catch { }
            return string.Empty;
        }
        #pragma warning restore OPENAI001

        private static string? TryExtractText(object? value)
        {
            if (value == null) return null;
            try
            {
                var type = value.GetType();
                var outputItemsProp = type.GetProperty("OutputItems");
                if (outputItemsProp?.GetValue(value) is System.Collections.IEnumerable items)
                {
                    foreach (var item in items)
                    {
                        var txt = ExtractTextFromItem(item);
                        if (!string.IsNullOrWhiteSpace(txt)) return txt;
                    }
                }

                var textProp = type.GetProperty("Text") ?? type.GetProperty("Message");
                if (textProp?.GetValue(value) is string s && !string.IsNullOrWhiteSpace(s)) return s;
            }
            catch { }
            var fallback = value.ToString();
            if (!string.IsNullOrWhiteSpace(fallback) && !fallback.StartsWith("OpenAI.", StringComparison.OrdinalIgnoreCase)) return fallback;
            return null;
        }

        private static string? ExtractTextFromItem(object? item)
        {
            if (item == null) return null;
            try
            {
                var itemType = item.GetType();
                var contentProp = itemType.GetProperty("Content");
                if (contentProp?.GetValue(item) is System.Collections.IEnumerable contentSeq)
                {
                    foreach (var c in contentSeq)
                    {
                        var textProp = c?.GetType().GetProperty("Text") ?? c?.GetType().GetProperty("Delta");
                        if (textProp?.GetValue(c) is string text && !string.IsNullOrWhiteSpace(text)) return text;
                    }
                }

                var summaryProp = itemType.GetProperty("Summary");
                if (summaryProp?.GetValue(item) is System.Collections.IEnumerable summarySeq)
                {
                    foreach (var s in summarySeq)
                    {
                        var textProp = s?.GetType().GetProperty("Text");
                        if (textProp?.GetValue(s) is string text && !string.IsNullOrWhiteSpace(text)) return text;
                    }
                }

                var errorProp = itemType.GetProperty("Error");
                if (errorProp?.GetValue(item) is object errObj)
                {
                    var msgProp = errObj.GetType().GetProperty("Message");
                    if (msgProp?.GetValue(errObj) is string errMsg && !string.IsNullOrWhiteSpace(errMsg)) return errMsg;
                }

                var itemText = itemType.GetProperty("Text")?.GetValue(item) as string;
                if (!string.IsNullOrWhiteSpace(itemText)) return itemText;
            }
            catch { }
            var fallback = item.ToString();
            if (!string.IsNullOrWhiteSpace(fallback) && !fallback.StartsWith("OpenAI.", StringComparison.OrdinalIgnoreCase)) return fallback;
            return null;
        }

        private static async Task RunSpinner(string message, CancellationToken token)
        {
            var frames = new[] { '⠋','⠙','⠹','⠸','⠼','⠴','⠦','⠧','⠇','⠏' };
            int idx = 0;
            try
            {
                while (!token.IsCancellationRequested)
                {
                    var ch = frames[idx++ % frames.Length];
                    System.Console.Write($"\r{ch} {message}...");
                    await Task.Delay(100, token).ConfigureAwait(false);
                }
            }
            catch (TaskCanceledException) { }
            System.Console.Write("\r" + new string(' ', message.Length + 4) + "\r");
        }
    }
}
