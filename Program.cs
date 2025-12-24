using System;
using System.IO;
using System.Collections.Generic;

namespace C_Hyphen
{
    public partial class Program
    {
        public static void Main(string[] args)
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
                    Lexer.ProcessFileCommand(input.Substring(8).Trim(), allTokens);
                    Parser.ParseTokens(allTokens);
                    allTokens.Clear();
                }
                else if (upperInput.StartsWith("LXR-F ") || upperInput == "INSECT-F")
                {
                    string? outPath = null;
                    string cmdArg = input;
                    // support: LXR-F <code> --out <file>
                    var outMarker = " --out ";
                    int idx = input.IndexOf(outMarker, StringComparison.OrdinalIgnoreCase);
                    if (idx >= 0)
                    {
                        cmdArg = input.Substring(0, idx);
                        outPath = input.Substring(idx + outMarker.Length).Trim();
                    }

                    if (upperInput.StartsWith("LXR-F "))
                        Lexer.ProcessLxrInsect(cmdArg.Substring(6).Trim(), upperInput, allTokens);
                    else
                        Lexer.ProcessLxrInsect(cmdArg, upperInput, allTokens);

                    Parser.ParseTokens(allTokens, outPath);
                    allTokens.Clear();
                }
                else if (upperInput.StartsWith("RUN-F "))
                {
                    // interpret code directly
                    var src = input.Substring(6).Trim();
                    var toks = new List<Token>();
                    Lexer.AddTokens(src, toks);
                    var prog = Parser.ParseProgramFromTokens(toks);
                    if (prog != null)
                    {
                        var interp = new Interpreter();
                        interp.Run(prog);
                        Console.WriteLine("Interpreter variables:");
                        foreach (var kv in interp.Vars) Console.WriteLine($"{kv.Key} = {kv.Value}");
                    }
                }
                else
                {
                    string result = Lexer.RunCommand(input);
                    Console.WriteLine(result);
                }
            }
        }
    }
}