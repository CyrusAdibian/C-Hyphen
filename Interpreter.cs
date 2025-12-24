using System;
using System.Collections.Generic;

namespace C_Hyphen
{
    // Simple interpreter for a subset of the AST to demonstrate execution.
    public class Interpreter
    {
        private readonly Dictionary<string, long> _vars = new();

        public void Run(ProgramNode prog)
        {
            foreach (var s in prog.Statements)
            {
                ExecuteStmt(s);
            }
        }

        private void ExecuteStmt(Stmt? s)
        {
            switch (s)
            {
                case VarDecl v:
                    long val = 0;
                    if (v.Init != null) val = EvalExpr(v.Init);
                    _vars[v.Name] = val;
                    break;
                case ExprStmt es:
                    if (es.Expression != null) EvalExpr(es.Expression);
                    break;
                case BlockStmt b:
                    foreach (var st in b.Statements) ExecuteStmt(st);
                    break;
                case IfStmt iff:
                    if (iff.Cond != null && EvalExpr(iff.Cond) != 0) ExecuteStmt(iff.Then);
                    else ExecuteStmt(iff.Else);
                    break;
                case WhileStmt w:
                    while (w.Cond != null && EvalExpr(w.Cond) != 0) ExecuteStmt(w.Body);
                    break;
                case ForStmt f:
                    if (f.Init != null) ExecuteStmt(f.Init);
                    while (f.Cond == null || EvalExpr(f.Cond) != 0)
                    {
                        ExecuteStmt(f.Body);
                        if (f.Iter != null) EvalExpr(f.Iter);
                        // break to avoid infinite loops in demo when cond is null
                        if (f.Cond == null) break;
                    }
                    break;
                case DoWhileStmt dw:
                    do { ExecuteStmt(dw.Body); } while (dw.Cond != null && EvalExpr(dw.Cond) != 0);
                    break;
                case ReturnStmt _:
                    break;
                default:
                    break;
            }
        }

        private long EvalExpr(Expr e)
        {
            switch (e)
            {
                case LiteralExpr lit:
                    if (long.TryParse(lit.Value, out var n)) return n;
                    return 0;
                case IdentifierExpr id:
                    return _vars.TryGetValue(id.Name, out var v) ? v : 0;
                case BinaryExpr b:
                    var l = EvalExpr(b.Left);
                    var r = EvalExpr(b.Right);
                    if (b.Op == "=")
                    {
                        if (b.Left is IdentifierExpr ident) { _vars[ident.Name] = r; return r; }
                        return 0L;
                    }
                    switch (b.Op)
                    {
                        case "+": return l + r;
                        case "-": return l - r;
                        case "*": return l * r;
                        case "/": return r == 0 ? 0 : l / r;
                        case "%": return r == 0 ? 0 : l % r;
                        case "==": return l == r ? 1 : 0;
                        case "!=": return l != r ? 1 : 0;
                        case "<": return l < r ? 1 : 0;
                        case ">": return l > r ? 1 : 0;
                        case "<=": return l <= r ? 1 : 0;
                        case ">=": return l >= r ? 1 : 0;
                        case "&&": return (l != 0 && r != 0) ? 1 : 0;
                        case "||": return (l != 0 || r != 0) ? 1 : 0;
                        default: return 0L;
                    }
                case UnaryExpr u:
                    var v2 = EvalExpr(u.Operand);
                    return u.Op switch { "-" => -v2, "!" => (v2 == 0 ? 1 : 0), _ => v2 };
                case CallExpr _:
                    return 0;
                default:
                    return 0;
            }
        }

        public IReadOnlyDictionary<string,long> Vars => _vars;
    }
}
