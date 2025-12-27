using System;
using System.Collections.Generic;

namespace C_Hyphen
{
    public class ProgramNode : Node
    {
        public List<Stmt> Statements { get; }
        public ProgramNode(List<Stmt> stmts) => Statements = stmts;
        public override void Dump(int indent)
        {
            Console.ForegroundColor = ConsoleColor.DarkYellow;
            Indent(indent); Console.WriteLine("\nProgram");
            Console.ForegroundColor = ConsoleColor.White;
            foreach (var s in Statements) s.Dump(indent + 1);
        }
    }
}
