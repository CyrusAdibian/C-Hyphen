using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using OpenAI.Responses;

namespace C_Hyphen
{
    public partial class Core_AdI
    {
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
                        if (CV_Enabled == true)
                        {
                            await TryApplyReplacementAsync(text, err);
                        }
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

        private static async Task TryApplyReplacementAsync(string responseText, ErrInfo err)
        {
            try
            {
                using var doc = JsonDocument.Parse(responseText);
                var root = doc.RootElement;
                var replacement = TryReadString(root, "CorrectedSnippet");
                if (string.IsNullOrWhiteSpace(replacement)) return;

                var line = TryReadInt(root, "Line") ?? err.Line;
                var startCol = TryReadInt(root, "Column") ?? err.Column;
                var endCol = TryReadInt(root, "End_Column") ?? err.EndColumn;
                var filePath = TryReadString(root, "FilePath") ?? TryReadString(root, "File") ?? err.FilePath;
                if (string.IsNullOrWhiteSpace(filePath)) return;

                await ApplyReplacementAsync(filePath, line, startCol, endCol, replacement!);
            }
            catch (JsonException jex)
            {
                System.Console.WriteLine(jex.Message);
            }
            catch (Exception ex)
            {
                System.Console.WriteLine($"Failed to apply replacement: {ex.Message}");
            }
        }

        private static int? TryReadInt(JsonElement root, string propertyName)
        {
            try
            {
                if (root.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out var v))
                {
                    return v;
                }
            }
            catch { }
            return null;
        }

        private static string? TryReadString(JsonElement root, string propertyName)
        {
            try
            {
                if (root.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.String)
                {
                    var value = prop.GetString();
                    if (!string.IsNullOrWhiteSpace(value)) return value;
                }
            }
            catch { }
            return null;
        }
    }
}
