using System;
using System.Collections.Generic;

namespace C_Hyphen
{
    public class ClassDecl : Stmt
    {
        public List<string> Modifiers { get; }
        public string Name { get; }
        public List<Stmt> Members { get; }
        public string? BaseName { get; }
        public List<string> Interfaces { get; }
        public ClassDecl(List<string>? modifiers, string name, List<Stmt> members, string? baseName = null, List<string>? interfaces = null)
        {
            Modifiers = modifiers ?? new List<string>();
            Name = name;
            Members = members;
            BaseName = baseName;
            Interfaces = interfaces ?? new List<string>();
        }
        public override void Dump(int indent)
        {
            Indent(indent); Console.WriteLine($"Class {Name} [{string.Join(' ', Modifiers)}] extends {BaseName ?? "<none>"} implements {string.Join(',', Interfaces)} ({Line}:{Column})");
            foreach (var m in Members) m.Dump(indent+1);
        }
    }
}
