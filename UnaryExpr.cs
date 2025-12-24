using System;

namespace C_Hyphen
{
    public class UnaryExpr : Expr
    {
        public string Op { get; }
        public Expr Operand { get; }
        public UnaryExpr(string op, Expr operand) { Op = op; Operand = operand; }
        public override void Dump(int indent) { Indent(indent); Console.WriteLine($"Unary {Op}"); Operand.Dump(indent+1); }
    }
}
