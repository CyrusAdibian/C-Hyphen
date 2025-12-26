using System;
using System.Collections.Generic;

namespace C_Hyphen
{
    public class ClassDecl : Stmt
    {
        public List<string> Modifiers { get; }
        public string Name { get; }
        public List<Stmt> Members { get; }
        public ClassDecl(List<string>? modifiers, string name, List<Stmt> members)
        {
            Modifiers = modifiers ?? new List<string>();
            Name = name; Members = members;
        }
        public override void Dump(int indent)
        {
            Indent(indent); Console.WriteLine($"Class {Name} [{string.Join(' ', Modifiers)}] ({Line}:{Column})");
            foreach (var m in Members) m.Dump(indent+1);
        }
    }
}
