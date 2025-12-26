using System;
using System.Collections.Generic;

namespace C_Hyphen
{
    public class FunctionDecl : Stmt
    {
        public List<string> Modifiers { get; }
        public string ReturnType { get; }
        public string Name { get; }
        public List<Param> Parameters { get; }
        public Stmt? Body { get; }
        public FunctionDecl(List<string>? modifiers, string retType, string name, List<Param> parameters, Stmt? body, int line = 0, int column = 0)
        {
            Modifiers = modifiers ?? new List<string>();
            ReturnType = retType; Name = name; Parameters = parameters; Body = body; Line = line; Column = column; EndLine = line; EndColumn = column;
        }
        public override void Dump(int indent)
        {
            Indent(indent); Console.WriteLine($"Function {ReturnType} {Name} [{string.Join(' ', Modifiers)}] ({Line}:{Column})");
            if (Parameters != null && Parameters.Count > 0)
            {
                Indent(indent+1); Console.WriteLine("Parameters:");
                foreach (var p in Parameters) p.Dump(indent+2);
            }
            Body?.Dump(indent+1);
        }
    }
}
