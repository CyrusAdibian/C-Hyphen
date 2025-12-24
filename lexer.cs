using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;

namespace C_Hyphen
{
    public partial class Lexer
    {
        public static void Run(string[] args)
        {
            var allTokens = new List<Token>();
            while (true)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.Write($"C_Hyphen [{Environment.UserName}]$ ");
                Console.ResetColor();

                string? input = Console.ReadLine()?.Trim();
                if (string.IsNullOrEmpty(input)) continue;

                string upperInput = input.ToUpperInvariant();
                if (upperInput == "EXIT" || upperInput == "QUIT") break;

                if (upperInput.StartsWith("INDEX-F "))
                {
                    ProcessFileCommand(input.Substring(8).Trim(), allTokens);
                }
                else if (upperInput.StartsWith("LXR-F ") || upperInput == "INSECT-F")
                {
                    ProcessLxrInsect(input, upperInput, allTokens);
                }
                else
                {
                    string result = RunCommand(input);
                    Console.WriteLine(result);
                }
            }

            if (allTokens.Count > 0)
            {
                var AppendToken = Token.tokens;
                AppendToken = allTokens;
            }
        }

        

        // Helper methods moved to separate partial files: Lexer.ProcessLxrInsect, Lexer.RunCommand, Lexer.TryMatch
    }
}