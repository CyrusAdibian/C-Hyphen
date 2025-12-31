using System;
using System.IO;
using System.Threading.Tasks;

namespace C_Hyphen
{
    public partial class Core_AdI
    {
        public static async Task ApplyReplacementAsync(
            string inputFilePath,
            int lineNumber,
            int startColumn,
            int endColumn,
            string replacement)
        {
            try
            {
                if (lineNumber <= 0) throw new ArgumentOutOfRangeException(nameof(lineNumber));
                if (startColumn <= 0 || endColumn < startColumn) throw new ArgumentOutOfRangeException(nameof(startColumn));

                var lines = await File.ReadAllLinesAsync(inputFilePath);
                var targetIndex = lineNumber - 1;
                if (targetIndex < 0 || targetIndex >= lines.Length) throw new ArgumentOutOfRangeException(nameof(lineNumber));

                var line = lines[targetIndex];
                var startIdx = Math.Max(0, Math.Min(startColumn - 1, line.Length));
                var length = Math.Min(line.Length - startIdx, Math.Max(0, endColumn - startColumn + 1));
                var before = line[..startIdx];
                var after = startIdx + length < line.Length ? line[(startIdx + length)..] : string.Empty;

                lines[targetIndex] = before + replacement + after;
                await File.WriteAllLinesAsync(inputFilePath, lines);
            }
            catch (Exception ex)
            {
                System.Console.WriteLine(ex.Message);
            }
        }
    }
}
