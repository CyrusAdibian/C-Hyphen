using System;

namespace C_Hyphen
{
    public class IdentifierExpr : Expr
    {
        public string Name { get; }
        public IdentifierExpr(string n) { Name = n; }
        public override void Dump(int indent) { Indent(indent); Console.WriteLine($"Identifier {Name}"); }
    }
}
