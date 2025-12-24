using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace C_Hyphen
{
    public partial class Lexer
    {
        public static string RunCommand(string command)
        {
            string shell, shellArgs;

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                shell = "cmd.exe";
                shellArgs = $"/c {command}";
            }
            else
            {
                shell = "/bin/bash";
                shellArgs = $"-c \"{command}\"";
            }

            var processInfo = new ProcessStartInfo
            {
                FileName = shell,
                Arguments = shellArgs,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(processInfo);
            if (process == null)
            {
                return "ERROR: failed to start process";
            }
            process.WaitForExit();
            string output = process.StandardOutput.ReadToEnd();
            string error = process.StandardError.ReadToEnd();
            return !string.IsNullOrEmpty(error) ? $"ERROR: {error.Trim()}" : output.Trim();
        }
    }
}
