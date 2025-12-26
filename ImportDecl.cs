using System;

namespace C_Hyphen
{
    public class ImportDecl : Stmt
    {
        public string Path { get; }
        public ImportDecl(string path) { Path = path; }
        public override void Dump(int indent) { Indent(indent); Console.WriteLine($"Import {Path}"); }
    }
}
