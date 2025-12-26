using System.Collections.Generic;
using Xunit;

namespace C_Hyphen.Tests
{
    public class AnyTypeTests
    {
        [Fact]
        public void AnyNullableStoresInt()
        {
            var src = "Any? x = 42;";
            var toks = new List<Token>();
            Lexer.AddTokens(src, toks);
            var prog = Parser.ParseProgramFromTokens(toks, src);
            var interp = new Interpreter();
            interp.Run(prog!);
            Assert.True(interp.Vars.ContainsKey("x"));
            Assert.Equal(42L, interp.Vars["x"]);
        }

        [Fact]
        public void AnyNullableStoresNull()
        {
            var src = "Any? y = null;";
            var toks = new List<Token>();
            Lexer.AddTokens(src, toks);
            var prog = Parser.ParseProgramFromTokens(toks, src);
            var interp = new Interpreter();
            interp.Run(prog!);
            Assert.True(interp.Vars.ContainsKey("y"));
            Assert.Null(interp.Vars["y"]);
        }

        [Fact]
        public void AnyNullableCanSwitchTypes()
        {
            var src = "Any? z = 1; z = 3.14;";
            var toks = new List<Token>();
            Lexer.AddTokens(src, toks);
            var prog = Parser.ParseProgramFromTokens(toks, src);
            var interp = new Interpreter();
            interp.Run(prog!);
            Assert.True(interp.Vars.ContainsKey("z"));
            var v = interp.Vars["z"];
            Assert.IsType<double>(v);
            Assert.Equal(3.14, (double)v, 2);
        }
    }
}
