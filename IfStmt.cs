using System;

namespace C_Hyphen
{
    public class IfStmt : Stmt
    {
        public Expr? Cond { get; }
        public Stmt? Then { get; }
        public Stmt? Else { get; }
        public IfStmt(Expr? c, Stmt? t, Stmt? e) { Cond = c; Then = t; Else = e; }
        public override void Dump(int indent) { Indent(indent); Console.WriteLine($"If ({Line}:{Column})"); Cond?.Dump(indent+1); Then?.Dump(indent+1); Else?.Dump(indent+1); }
    }
}
