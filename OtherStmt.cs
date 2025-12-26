using System;

namespace C_Hyphen
{
    public class OtherStmt : Stmt
    {
        public string Kind { get; }
        public string Content { get; }
        public OtherStmt(string kind, string content)
        {
            Kind = kind; Content = content;
        }
        public override void Dump(int indent)
        {
            Indent(indent); Console.WriteLine($"{Kind} {Content} ({Line}:{Column})");
        }
    }
}
