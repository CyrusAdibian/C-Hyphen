using System;

namespace C_Hyphen
{
    public class MemberAccessExpr : Expr
    {
        public Expr Target { get; }
        public string Member { get; }
        public MemberAccessExpr(Expr target, string member)
        {
            Target = target; Member = member;
        }
        public override void Dump(int indent)
        {
            Indent(indent); Console.WriteLine($"MemberAccess .{Member}");
            Target.Dump(indent+1);
        }
    }
}
