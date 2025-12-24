using System;

namespace C_Hyphen
{
    public class ReturnStmt : Stmt
    {
        public Expr Value { get; }
        public ReturnStmt(Expr v) { Value = v; }
        public override void Dump(int indent) { Indent(indent); Console.WriteLine("Return"); Value?.Dump(indent+1); }
    }
}
