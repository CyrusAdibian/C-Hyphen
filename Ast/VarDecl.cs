using System;

namespace C_Hyphen
{
    public class VarDecl : Stmt
    {
        public string TypeName { get; }
        public string Name { get; }
        public Expr? Init { get; }
        public bool IsConst { get; }
        public List<string> Modifiers { get; }
        public int? ArraySize { get; }

        public VarDecl(string typeName, string name, Expr? init, bool isConst = false, List<string>? modifiers = null, int? arraySize = null)
        {
            TypeName = typeName;
            Name = name;
            Init = init;
            IsConst = isConst;
            Modifiers = modifiers ?? new List<string>();
            ArraySize = arraySize;
        }
        public override void Dump(int indent)
        {
            Indent(indent);
            var tag = IsConst ? "const" : "var";
            var arr = ArraySize.HasValue ? $"[{ArraySize}]" : "";
            Console.WriteLine($"VarDecl[{tag}] {TypeName}{arr} {Name} [{string.Join(' ', Modifiers)}] ({Line}:{Column})");
            Init?.Dump(indent+1);
        }
    }
}
