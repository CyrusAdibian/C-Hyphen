using System;

namespace C_Hyphen
{
    public class LiteralExpr : Expr
    {
        public string Value { get; }
        public LiteralExpr(string v) { Value = v; }
        public override void Dump(int indent) { Indent(indent); Console.WriteLine($"Literal {Value}"); }
    }
}
