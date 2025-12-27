using System;

namespace C_Hyphen
{
    public class IndexExpr : Expr
    {
        public Expr Target { get; }
        public Expr Index { get; }

        public IndexExpr(Expr target, Expr index)
        {
            Target = target;
            Index = index;
        }

        public override void Dump(int indent)
        {
            Indent(indent);
            Console.WriteLine("IndexExpr");
            Target.Dump(indent + 1);
            Index.Dump(indent + 1);
        }
    }
}
