using System;
using System.Collections.Generic;

namespace C_Hyphen
{
    public class CaseStmt : Stmt
    {
        public Expr? Value { get; }
        public bool IsBinding { get; }
        public string? BindingName { get; }
        public List<string>? BindingNames { get; }
        public Expr? Where { get; }
        public List<Stmt> Body { get; }
        public CaseStmt(Expr? value, List<Stmt> body, bool isBinding = false, string? bindingName = null, List<string>? bindingNames = null, Expr? where = null)
        {
            Value = value; Body = body; IsBinding = isBinding; BindingName = bindingName; BindingNames = bindingNames; Where = where;
        }
        public override void Dump(int indent)
        {
            Indent(indent); Console.WriteLine($"Case ({Line}:{Column})");
            if (IsBinding)
            {
                Indent(indent+1); Console.WriteLine($"Binding: {BindingName ?? "(" + string.Join(",", BindingNames ?? new List<string>()) + ")"}");
            }
            else
            {
                Value?.Dump(indent+1);
            }
            if (Where != null) { Indent(indent+1); Console.WriteLine("Where:"); Where.Dump(indent+2); }
            foreach (var s in Body) s.Dump(indent+1);
        }
    }
}
