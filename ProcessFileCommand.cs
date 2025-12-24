using System;
using System.IO;
using System.Collections.Generic;

namespace C_Hyphen
{
    public partial class Lexer
    {
        public static void ProcessFileCommand(string path, List<Token> allTokens)
        {
            string fullPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), path);
            if (!File.Exists(fullPath))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("Error: File not found.");
                Console.ResetColor();
                return;
            }

            string fileContents = File.ReadAllText(fullPath);
            AddTokens(fileContents, allTokens);
        }
    }
}