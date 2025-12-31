using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace C_Hyphen
{
    public partial class Core_AdI
    {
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
                    var filePath = TryGetString(el, "file") ?? TryGetString(el, "filePath") ?? TryGetString(el, "path");
                    var (finalEndLine, finalEndColumn) = ComputeRange(line, column, endLine, endColumn, snippet);
                    return new ErrInfo(type, kind, message, line, column, finalEndLine, finalEndColumn, snippet, filePath);
                }
                catch { return null; }
            }
        }

        private static string? TryGetString(JsonElement el, string property)
        {
            try
            {
                if (el.TryGetProperty(property, out var prop) && prop.ValueKind == JsonValueKind.String)
                {
                    var value = prop.GetString();
                    if (!string.IsNullOrWhiteSpace(value)) return value;
                }
            }
            catch { }
            return null;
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

        private record ErrInfo(string Type, string Kind, string Message, int Line, int Column, int EndLine, int EndColumn, string? Snippet, string? FilePath);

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
    }
}
