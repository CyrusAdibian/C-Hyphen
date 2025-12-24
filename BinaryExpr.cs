using System;

namespace C_Hyphen
{
    public class BinaryExpr : Expr
    {
        public string Op { get; }
        public Expr Left { get; }
        public Expr Right { get; }
        public BinaryExpr(string op, Expr l, Expr r) { Op = op; Left = l; Right = r; }
        public override void Dump(int indent) { Indent(indent); Console.WriteLine($"Binary {Op}"); Left.Dump(indent+1); Right.Dump(indent+1); }
    }
}
