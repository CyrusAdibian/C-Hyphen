using System;
using System.Text.RegularExpressions;
using System.Collections.Generic;

namespace C_Hyphen
{
    public partial class Lexer
    {
        public static string TryMatch(string input, ref int index, out TokenType type, out string? name)
        {
            name = null;

            if (input[index] == '/' && index + 1 < input.Length)
            {
                if (input[index + 1] == '/')
                {
                    string comment = input[index..];
                    index = input.Length;
                    type = TokenType.Comment;
                    name = "COMMENT_LINE";
                    return comment;
                }
                if (input[index + 1] == '*')
                {
                    int end = input.IndexOf("*/", index + 2);
                    if (end != -1)
                    {
                        string comment = input.Substring(index, end - index + 2);
                        index = end + 2;
                        type = TokenType.Comment;
                        name = "COMMENT_BLOCK";
                        return comment;
                    }
                }
            }

            foreach (var op in TokenDictionaries.OperatorNames)
            {
                if (input.AsSpan(index).StartsWith(op.Key.AsSpan()))
                {
                    index += op.Key.Length;
                    type = TokenType.Operator;
                    name = op.Value;
                    return op.Key;
                }
            }

            foreach (var punc in TokenDictionaries.PunctuatorNames)
            {
                if (input.AsSpan(index).StartsWith(punc.Key.AsSpan()))
                {
                    index += punc.Key.Length;
                    type = TokenType.Punctuator;
                    name = punc.Value;
                    return punc.Key;
                }
            }

            var match = Regex.Match(input.Substring(index), @"^\d+(\.\d+)?([eE][+-]?\d+)?");
            if (match.Success)
            {
                index += match.Length;
                type = TokenType.Literal;
                name = "NUMBER_LITERAL";
                return match.Value;
            }

            match = Regex.Match(input.Substring(index), "^\"(\\\\.|[^\"])*\"");
            if (match.Success)
            {
                index += match.Length;
                type = TokenType.Literal;
                name = "STRING_LITERAL";
                return match.Value;
            }

            match = Regex.Match(input.Substring(index), @"^'[^']'");
            if (match.Success)
            {
                index += match.Length;
                type = TokenType.Literal;
                name = "CHAR_LITERAL";
                return match.Value;
            }

            match = Regex.Match(input.Substring(index), @"^[a-zA-Z_]\w*");
            if (match.Success)
            {
                string word = match.Value;
                index += word.Length;
                type = TokenDictionaries.Keywords.Contains(word) ? TokenType.Keyword : TokenType.Identifier;
                name = type == TokenType.Keyword ? "KEYWORD" : "IDENTIFIER";
                return word;
            }

            type = TokenType.Unknown;
            return input[index++].ToString();
        }
    }
}
