using System;
using System.Collections.Generic;

namespace C_Hyphen
{
    public partial class Lexer
    {
        public static void AddTokens(string input, List<Token> allTokens)
        {
            if (string.IsNullOrEmpty(input)) return;

            int index = 0;
            int line = 1;
            int column = 1;
            while (index < input.Length)
            {
                char c = input[index];
                if (char.IsWhiteSpace(c))
                {
                    if (c == '\n') { line++; column = 1; }
                    else column++;
                    index++;
                    continue;
                }

                int tokenStartLine = line;
                int tokenStartColumn = column;

                string token = TryMatch(input, ref index, out TokenType type, out string? name);

                // update line/column based on consumed token
                for (int i = 0; i < token.Length; i++)
                {
                    if (token[i] == '\n') { line++; column = 1; }
                    else column++;
                }

                Console.WriteLine($"[{type}, {name ?? token}, {token}]");
                allTokens.Add(new Token(type, token, tokenStartLine, tokenStartColumn));
            }
        }
    }
}