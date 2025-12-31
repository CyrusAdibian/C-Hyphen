using System.IO;
using System.ClientModel;
using OpenAI.Responses;

namespace C_Hyphen
{
    public partial class Core_AdI
    {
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
            if (!string.IsNullOrWhiteSpace(fallback) && !fallback.StartsWith("OpenAI.", System.StringComparison.OrdinalIgnoreCase)) return fallback;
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
            if (!string.IsNullOrWhiteSpace(fallback) && !fallback.StartsWith("OpenAI.", System.StringComparison.OrdinalIgnoreCase)) return fallback;
            return null;
        }
    }
}
