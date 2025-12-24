using System;

namespace C_Hyphen
{
    public class VarDecl : Stmt
    {
        public string TypeName { get; }
        public string Name { get; }
        public Expr? Init { get; }
        public VarDecl(string typeName, string name, Expr? init) { TypeName = typeName; Name = name; Init = init; }
        public override void Dump(int indent) { Indent(indent); Console.WriteLine($"VarDecl {TypeName} {Name} ({Line}:{Column})"); Init?.Dump(indent+1); }
    }
}
