using System;
using System.Collections.Generic;

namespace C_Hyphen
{
    
        public class ReturnException : Exception
        {
            public object? Value { get; }
            public ReturnException(object? value) { Value = value; }
        }

        public class Interpreter
        {
            private readonly Dictionary<string, object?> _vars = new();
            private readonly Dictionary<string, string> _types = new(); 
            private readonly Dictionary<string, FunctionDecl> _functions = new();

            public void Run(ProgramNode prog)
            {
                foreach (var s in prog.Statements)
                {
                    if (s is FunctionDecl fd)
                    {
                        if (!string.IsNullOrEmpty(fd.Name)) _functions[fd.Name] = fd;
                        continue;
                    }
                    ExecuteStmt(s);
                }
            }

            private void ExecuteStmt(Stmt? s)
            {
                switch (s)
                {
                    case CaseStmt _:
                        
                        break;
                    case VarDecl v:
                        object? val = null;
                        if (v.Init != null) val = EvalExpr(v.Init);
                        
                        if (!string.IsNullOrEmpty(v.TypeName)) _types[v.Name] = v.TypeName;
                        _vars[v.Name] = ConvertToDeclaredType(val, v.TypeName);
                        break;
                    case ExprStmt es:
                        if (es.Expression != null) EvalExpr(es.Expression);
                        break;
                    case BlockStmt b:
                        foreach (var st in b.Statements) ExecuteStmt(st);
                        break;
                    case IfStmt iff:
                        if (iff.Cond != null && ToBool(EvalExpr(iff.Cond))) ExecuteStmt(iff.Then);
                        else ExecuteStmt(iff.Else);
                        break;
                    case WhileStmt w:
                        while (w.Cond != null && ToBool(EvalExpr(w.Cond)))
                        {
                            try { ExecuteStmt(w.Body); }
                            catch (ContinueException) { continue; }
                            catch (BreakException) { break; }
                        }
                        break;
                    case ForStmt f:
                        if (f.Init != null) ExecuteStmt(f.Init);
                        while (f.Cond == null || ToBool(EvalExpr(f.Cond)))
                        {
                            try
                            {
                                ExecuteStmt(f.Body);
                            }
                            catch (ContinueException) { if (f.Iter != null) EvalExpr(f.Iter); continue; }
                            catch (BreakException) { break; }
                            if (f.Iter != null) EvalExpr(f.Iter);
                            if (f.Cond == null) break;
                        }
                        break;
                    case DoWhileStmt dw:
                        do
                        {
                            try { ExecuteStmt(dw.Body); }
                            catch (ContinueException) {  }
                            catch (BreakException) { break; }
                        } while (dw.Cond != null && ToBool(EvalExpr(dw.Cond)));
                        break;
                    case ReturnStmt rs:
                        throw new ReturnException(rs.Value != null ? EvalExpr(rs.Value) : null);
                    case ThrowStmt tsf:
                        object? throwVal = tsf.Expr != null ? EvalExpr(tsf.Expr) : null;
                        throw new RuntimeException(throwVal?.ToString() ?? "throw", tsf.Line, tsf.Column);
                    case OtherStmt _:
                        var o = s as OtherStmt;
                        if (o != null)
                        {
                            if (o.Kind == "break") throw new BreakException();
                            if (o.Kind == "continue") throw new ContinueException();
                        }
                        break;
                    case ClassDecl _:
                    case ImportDecl _:
                    case EnumDecl _:
                    case InterfaceDecl _:
                        break;
                    case SwitchStmt sw:
                        
                        var sv = sw.Expression != null ? EvalExpr(sw.Expression) : null;
                        bool matchedAny = false;
                        foreach (var csRaw in sw.Cases)
                        {
                            if (csRaw is CaseStmt cs)
                            {
                                bool isMatch = false;
                                
                                if (cs.IsBinding)
                                {
                                    
                                    if (!string.IsNullOrEmpty(cs.BindingName))
                                    {
                                        _vars[cs.BindingName] = sv;
                                        isMatch = true;
                                    }
                                    else if (cs.BindingNames != null && cs.BindingNames.Count > 0)
                                    {
                                        
                                        _vars[cs.BindingNames[0]] = sv;
                                        isMatch = true;
                                    }
                                }
                                else if (cs.Value == null)
                                {
                                    
                                    if (!matchedAny) isMatch = true;
                                }
                                else
                                {
                                    var cv = EvalExpr(cs.Value);
                                    if (Equals(cv, sv)) isMatch = true;
                                }

                                if (isMatch && cs.Where != null)
                                {
                                    var cond = ToBool(EvalExpr(cs.Where));
                                    if (!cond) isMatch = false;
                                }

                                if (isMatch)
                                {
                                    matchedAny = true;
                                    try
                                    {
                                        foreach (var b in cs.Body) ExecuteStmt(b);
                                    }
                                    catch (BreakException) { break; }
                                    finally
                                    {
                                        
                                        if (cs.IsBinding)
                                        {
                                            if (!string.IsNullOrEmpty(cs.BindingName)) _vars.Remove(cs.BindingName!);
                                            if (cs.BindingNames != null && cs.BindingNames.Count > 0) _vars.Remove(cs.BindingNames[0]);
                                        }
                                    }
                                }
                                else
                                {
                                    
                                    if (cs.IsBinding)
                                    {
                                        if (!string.IsNullOrEmpty(cs.BindingName)) _vars.Remove(cs.BindingName!);
                                        if (cs.BindingNames != null && cs.BindingNames.Count > 0) _vars.Remove(cs.BindingNames[0]);
                                    }
                                }
                            }
                        }
                        break;
                    case TryStmt ts:
                        try
                        {
                            if (ts.TryBody != null) ExecuteStmt(ts.TryBody);
                        }
                        catch (Exception ex)
                        {
                            if (ex is ReturnException || ex is BreakException || ex is ContinueException) throw;
                            bool handled = false;
                            foreach (var cc in ts.Catches)
                            {
                                if (cc.Body != null)
                                {
                                    
                                    if (!string.IsNullOrEmpty(cc.ExceptionName)) _vars[cc.ExceptionName] = ex.Message;
                                    try { ExecuteStmt(cc.Body); handled = true; break; }
                                    finally { if (!string.IsNullOrEmpty(cc.ExceptionName)) _vars.Remove(cc.ExceptionName); }
                                }
                            }
                            if (!handled) throw;
                        }
                        finally
                        {
                            if (ts.FinallyBody != null) ExecuteStmt(ts.FinallyBody);
                        }
                        break;
                    default:
                        break;
                }
            }

            private object? EvalExpr(Expr e)
            {
                switch (e)
                {
                    case LiteralExpr lit:
                        return ParseLiteral(lit.Value);
                    case IdentifierExpr id:
                        if (_vars.TryGetValue(id.Name, out var v)) return v;
                        throw new RuntimeException($"Undefined variable '{id.Name}'", id.Line, id.Column);
                    case BinaryExpr b:
                        if (b.Op == "=")
                        {
                            if (b.Left is IdentifierExpr ident)
                            {
                                var rval = EvalExpr(b.Right);
                                if (_types.TryGetValue(ident.Name, out var declared))
                                    _vars[ident.Name] = ConvertToDeclaredType(rval, declared);
                                else
                                    _vars[ident.Name] = rval;
                                return rval;
                            }
                            return null;
                        }
                        var left = EvalExpr(b.Left);
                        var right = EvalExpr(b.Right);
                        return EvalBinary(b.Op, left, right);
                    case UnaryExpr u:
                        var o = EvalExpr(u.Operand);
                        return EvalUnary(u.Op, o);
                    case CallExpr call:
                        return EvalCall(call);
                    default:
                        return null;
                }
            }

            private object? EvalCall(CallExpr call)
            {
                
                if (call.Callee == "print")
                {
                    foreach (var arg in call.Args)
                    {
                        var val = EvalExpr(arg);
                        Console.Write(val?.ToString() ?? "null");
                    }
                    return null;
                }
                if (call.Callee == "println")
                {
                    foreach (var arg in call.Args)
                    {
                        var val = EvalExpr(arg);
                        Console.WriteLine(val?.ToString() ?? "null");
                    }
                    return null;
                }
                
                if (_functions.TryGetValue(call.Callee, out var fd))
                {
                    var args = new Dictionary<string, object?>();
                    for (int i = 0; i < fd.Parameters.Count && i < call.Args.Count; i++)
                    {
                        var raw = EvalExpr(call.Args[i]);
                        args[fd.Parameters[i].Name] = ConvertToDeclaredType(raw, fd.Parameters[i].TypeName);
                    }
                    var savedVars = new Dictionary<string, object?>(_vars);
                        var savedTypes = new Dictionary<string, string>(_types);
                    try
                    {
                        foreach (var kv in args) _vars[kv.Key] = kv.Value;
                        foreach (var kv in args) if (fd.Parameters.Find(p=>p.Name==kv.Key) is Param pp) _types[kv.Key]=pp.TypeName;
                        ExecuteStmt(fd.Body!);
                    }
                    catch (ReturnException rex)
                    {
                        _vars.Clear();
                        foreach (var kv in savedVars) _vars[kv.Key] = kv.Value;
                        _types.Clear();
                        foreach (var kv in savedTypes) _types[kv.Key] = kv.Value;
                        return rex.Value;
                    }
                    _vars.Clear();
                    foreach (var kv in savedVars) _vars[kv.Key] = kv.Value;
                    _types.Clear();
                    foreach (var kv in savedTypes) _types[kv.Key] = kv.Value;
                    return null;
                }
                throw new RuntimeException($"Undefined function '{call.Callee}'", call.Line, call.Column);
            }

            private object? ConvertToDeclaredType(object? val, string typeName)
            {
                if (string.IsNullOrEmpty(typeName)) return val;
                var t = typeName.Trim().ToLowerInvariant();
                try
                {
                    switch (t)
                    {
                        
                        case "int":
                        case "long":
                        case "short":
                        case "byte":
                        case "uint":
                        case "ulong":
                        case "ushort":
                        case "sbyte":
                            return ToLong(val);
                        
                        case "double":
                        case "float":
                        case "decimal":
                            return ToDouble(val);
                        
                        case "bool":
                        case "boolean":
                            return ToBool(val);
                        
                        case "any":
                        case "any?":
                        case "object":
                        case "dynamic":
                            return val;
                        
                        case "string":
                        case "text":
                            return val?.ToString() ?? "";
                        
                        case "char":
                        case "character":
                            if (val is char c) return c;
                            if (val is string s && s.Length > 0) return s[0];
                            if (val is long l) return (char)l;
                            return '\0';
                        
                        case "void":
                        case "unit":
                            return null;
                        
                        default:
                            return val;
                    }
                }
                catch
                {
                    return val;
                }
            }

            private object? EvalUnary(string op, object? operand)
            {
                if (op == "-")
                {
                    if (operand is long l) return -l;
                    if (operand is double d) return -d;
                }
                if (op == "!") return !ToBool(operand);
                return operand;
            }

            private object? EvalBinary(string op, object? left, object? right)
            {
                if (left == null && right == null) return null;
                if (op == "+")
                {
                    if (left is string || right is string) return (left?.ToString() ?? "") + (right?.ToString() ?? "");
                    if (left is double || right is double) return ToDouble(left) + ToDouble(right);
                    return ToLong(left) + ToLong(right);
                }
                if (op == "-")
                {
                    if (left is double || right is double) return ToDouble(left) - ToDouble(right);
                    return ToLong(left) - ToLong(right);
                }
                if (op == "*")
                {
                    if (left is double || right is double) return ToDouble(left) * ToDouble(right);
                    return ToLong(left) * ToLong(right);
                }
                if (op == "/")
                {
                    if (ToDouble(right) == 0) return 0;
                    if (left is double || right is double) return ToDouble(left) / ToDouble(right);
                    return ToLong(left) / ToLong(right);
                }
                if (op == "%")
                {
                    if (ToLong(right) == 0) return 0;
                    return ToLong(left) % ToLong(right);
                }
                if (op == "==") return Equals(left, right) ? 1L : 0L;
                if (op == "!=") return !Equals(left, right) ? 1L : 0L;
                if (op == "<") return ToDouble(left) < ToDouble(right) ? 1L : 0L;
                if (op == ">") return ToDouble(left) > ToDouble(right) ? 1L : 0L;
                if (op == "<=") return ToDouble(left) <= ToDouble(right) ? 1L : 0L;
                if (op == ">=") return ToDouble(left) >= ToDouble(right) ? 1L : 0L;
                if (op == "&&") return (ToBool(left) && ToBool(right)) ? 1L : 0L;
                if (op == "||") return (ToBool(left) || ToBool(right)) ? 1L : 0L;
                return null;
            }

            private static long ToLong(object? v)
            {
                if (v is long l) return l;
                if (v is int i) return i;
                if (v is double d) return (long)d;
                if (v is bool b) return b ? 1L : 0L;
                if (v is string s && long.TryParse(s, out var n)) return n;
                return 0L;
            }

            private static double ToDouble(object? v)
            {
                if (v is double d) return d;
                if (v is long l) return l;
                if (v is int i) return i;
                if (v is bool b) return b ? 1.0 : 0.0;
                if (v is string s && double.TryParse(s, out var x)) return x;
                return 0.0;
            }

            private static bool ToBool(object? v)
            {
                if (v is bool b) return b;
                if (v is long l) return l != 0;
                if (v is double d) return Math.Abs(d) > double.Epsilon;
                if (v is string s) return !string.IsNullOrEmpty(s);
                return v != null;
            }

            private static object? ParseLiteral(string lit)
            {
                if (lit.StartsWith("\"") && lit.EndsWith("\"")) return lit.Substring(1, lit.Length - 2).Replace("\\\"", "\"");
                if (lit.StartsWith("'") && lit.EndsWith("'") && lit.Length >= 3) return lit[1];
                if (double.TryParse(lit, out var d))
                {
                    if (lit.Contains('.') || lit.Contains('e') || lit.Contains('E')) return d;
                    return (long)d;
                }
                if (lit == "true") return true;
                if (lit == "false") return false;
                return lit;
            }

            public IReadOnlyDictionary<string, object?> Vars => _vars;
        }

}
