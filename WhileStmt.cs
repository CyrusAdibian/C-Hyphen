using System;

namespace C_Hyphen
{
    public class WhileStmt : Stmt
    {
        public Expr? Cond { get; }
        public Stmt? Body { get; }
        public WhileStmt(Expr? c, Stmt? b) { Cond = c; Body = b; }
        public override void Dump(int indent) { Indent(indent); Console.WriteLine($"While ({Line}:{Column})"); Cond?.Dump(indent+1); Body?.Dump(indent+1); }
    }
}
