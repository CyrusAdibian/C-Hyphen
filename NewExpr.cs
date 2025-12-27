using System;

namespace C_Hyphen
{
    public class NewExpr : Expr
    {
        public string TypeName { get; }
        public NewExpr(string typeName) { TypeName = typeName; }
        public override void Dump(int indent) { Indent(indent); Console.WriteLine($"New {TypeName}"); }
    }
}
