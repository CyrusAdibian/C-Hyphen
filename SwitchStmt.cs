using System;
using System.Collections.Generic;

namespace C_Hyphen
{
    public class SwitchStmt : Stmt
    {
        public Expr? Expression { get; }
        public List<Stmt> Cases { get; }
        public SwitchStmt(Expr? expression, List<Stmt> cases)
        {
            Expression = expression; Cases = cases;
        }
        public override void Dump(int indent)
        {
            Indent(indent); Console.WriteLine($"Switch ({Line}:{Column})");
            Expression?.Dump(indent+1);
            foreach (var c in Cases) c.Dump(indent+1);
        }
    }
}
