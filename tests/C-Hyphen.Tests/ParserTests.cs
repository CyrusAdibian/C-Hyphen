using System.Collections.Generic;
using Xunit;

namespace C_Hyphen.Tests
{
    public class ParserTests
    {
        [Fact]
        public void ParseSimpleVar()
        {
            var tokens = new List<Token>();
            Lexer.AddTokens("int x = 42;", tokens);
            var json = Parser.ParseTokensToJson(tokens);
            Assert.NotNull(json);
            Assert.Contains("\"typeName\": \"int\"", json);
            Assert.Contains("\"value\": \"42\"", json);
        }

        [Fact]
        public void ParseIfStatement()
        {
            var tokens = new List<Token>();
            Lexer.AddTokens("if (x < 10) x = x + 1;", tokens);
            var json = Parser.ParseTokensToJson(tokens);
            Assert.NotNull(json);
            Assert.Contains("\"nodeType\": \"IfStmt\"", json);
        }
    }
}
