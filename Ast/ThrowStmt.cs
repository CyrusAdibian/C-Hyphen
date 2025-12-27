using System;
namespace C_Hyphen
{
    public class ThrowStmt : Stmt
    {
        public Expr? Expr { get; }
        public ThrowStmt(Expr? expr) { Expr = expr; }
        public override void Dump(int indent)
        {
            Indent(indent); Console.WriteLine($"Throw ({Line}:{Column})");
            Expr?.Dump(indent+1);
        }
    }
}
