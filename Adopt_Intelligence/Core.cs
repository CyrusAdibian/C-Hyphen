using System;
using System.Collections.Generic;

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
    }
}
