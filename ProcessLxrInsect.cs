using System;
using System.Collections.Generic;

namespace C_Hyphen
{
    public partial class Lexer
    {
        public static void ProcessLxrInsect(string input, string upperInput, List<Token> allTokens)
        {
            if (upperInput == "INSECT-F")
            {
                Console.Write(">> ");
                string? userInput = Console.ReadLine();
                if (!string.IsNullOrEmpty(userInput)) AddTokens(userInput, allTokens);
            }
            else
            {
                AddTokens(input, allTokens);
            }
        }
    }
}
