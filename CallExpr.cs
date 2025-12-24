using System;
using System.Collections.Generic;

namespace C_Hyphen
{
    public class CallExpr : Expr
    {
        public string Callee { get; }
        public List<Expr> Args { get; }
        public CallExpr(string callee, List<Expr> args) { Callee = callee; Args = args; }
        public override void Dump(int indent) { Indent(indent); Console.WriteLine($"Call {Callee}"); foreach(var a in Args) a.Dump(indent+1); }
    }
}
