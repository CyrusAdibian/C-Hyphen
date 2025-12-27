using System;
using System.Collections.Generic;

namespace C_Hyphen
{
    public class CallExpr : Expr
    {
        public string Callee { get; }
        public Expr? Target { get; }
        public List<Expr> Args { get; }
        public CallExpr(string callee, List<Expr> args, Expr? target = null) { Callee = callee; Args = args; Target = target; }
        public override void Dump(int indent) { Indent(indent); Console.WriteLine($"Call {Callee} target={(Target==null?"<global>":Target.GetType().Name)}"); Target?.Dump(indent+1); foreach(var a in Args) a.Dump(indent+1); }
    }
}
