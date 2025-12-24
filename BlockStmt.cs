using System;
using System.Collections.Generic;

namespace C_Hyphen
{
    public class BlockStmt : Stmt
    {
        public List<Stmt> Statements { get; }
        public BlockStmt(List<Stmt> sts) => Statements = sts;
        public override void Dump(int indent) { Indent(indent); Console.WriteLine("Block"); foreach(var s in Statements) s.Dump(indent+1); }
    }
}
