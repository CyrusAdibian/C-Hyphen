using System;
using System.Collections.Generic;

namespace C_Hyphen
{
    public class CatchClause
    {
        public string? ExceptionName { get; }
        public Stmt? Body { get; }
        public CatchClause(string? name, Stmt? body) { ExceptionName = name; Body = body; }
    }

    public class TryStmt : Stmt
    {
        public Stmt? TryBody { get; }
        public List<CatchClause> Catches { get; }
        public Stmt? FinallyBody { get; }
        public TryStmt(Stmt? tryBody, List<CatchClause> catches, Stmt? finallyBody)
        {
            TryBody = tryBody; Catches = catches; FinallyBody = finallyBody;
        }
        public override void Dump(int indent)
        {
            Indent(indent); Console.WriteLine($"Try ({Line}:{Column})");
            TryBody?.Dump(indent+1);
            foreach (var c in Catches) { Indent(indent+1); Console.WriteLine($"Catch {c.ExceptionName}"); c.Body?.Dump(indent+2); }
            if (FinallyBody != null) { Indent(indent+1); Console.WriteLine("Finally"); FinallyBody.Dump(indent+2); }
        }
    }
}
