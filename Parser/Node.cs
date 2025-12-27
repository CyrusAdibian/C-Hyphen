using System;

namespace C_Hyphen
{
    public abstract class Node
    {
        public int Line { get; set; }
        public int Column { get; set; }
        public int EndLine { get; set; }
        public int EndColumn { get; set; }
        public string NodeType => GetType().Name;
        public abstract void Dump(int indent);
        protected void Indent(int n) => Console.Write(new string(' ', n * 2));
    }
}
