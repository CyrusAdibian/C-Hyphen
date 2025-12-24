using System;

namespace C_Hyphen
{
    public class Param : Node
    {
        public string TypeName { get; }
        public string Name { get; }
        public Param(string typeName, string name, int line = 0, int column = 0) { TypeName = typeName; Name = name; Line = line; Column = column; EndLine = line; EndColumn = column; }
        public override void Dump(int indent) { Indent(indent); Console.WriteLine($"Param {TypeName} {Name} ({Line}:{Column})"); }
    }
}
