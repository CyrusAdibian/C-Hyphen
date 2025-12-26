using System;
using System.Collections.Generic;

namespace C_Hyphen
{
    public class InterfaceDecl : Stmt
    {
        public string Name { get; }
        public List<string> Members { get; }
        public InterfaceDecl(string name, List<string> members)
        {
            Name = name; Members = members;
        }
        public override void Dump(int indent)
        {
            Indent(indent); Console.WriteLine($"Interface {Name} ({Line}:{Column})");
            foreach (var m in Members) { Indent(indent+1); Console.WriteLine(m); }
        }
    }
}
