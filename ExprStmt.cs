using System;

namespace C_Hyphen
{
    public class ExprStmt : Stmt
    {
        public Expr? Expression { get; }
        public ExprStmt(Expr? e) => Expression = e;
        public override void Dump(int indent) { Indent(indent); Console.WriteLine($"ExprStmt ({Line}:{Column})"); Expression?.Dump(indent+1); }
    }
}
