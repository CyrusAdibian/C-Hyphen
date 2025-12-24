using System;

namespace C_Hyphen
{
    public class DoWhileStmt : Stmt
    {
        public Stmt? Body { get; }
        public Expr? Cond { get; }
        public DoWhileStmt(Stmt? body, Expr? cond) { Body = body; Cond = cond; }
        public override void Dump(int indent) { Indent(indent); Console.WriteLine($"DoWhile ({Line}:{Column})"); Body?.Dump(indent+1); Cond?.Dump(indent+1); }
    }
}
