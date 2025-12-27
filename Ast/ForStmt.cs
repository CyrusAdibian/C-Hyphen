using System;

namespace C_Hyphen
{
    public class ForStmt : Stmt
    {
        public Stmt? Init { get; }
        public Expr? Cond { get; }
        public Expr? Iter { get; }
        public Stmt? Body { get; }
        public ForStmt(Stmt? init, Expr? cond, Expr? iter, Stmt? body) { Init = init; Cond = cond; Iter = iter; Body = body; }
        public override void Dump(int indent) { Indent(indent); Console.WriteLine($"For ({Line}:{Column})"); Init?.Dump(indent+1); Cond?.Dump(indent+1); Iter?.Dump(indent+1); Body?.Dump(indent+1); }
    }
}
