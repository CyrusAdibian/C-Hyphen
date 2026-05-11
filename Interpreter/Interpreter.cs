using System;
using System.Collections;
using System.Collections.Generic;
using System.Dynamic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Text;
using System.Threading;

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
            private readonly Dictionary<string, ClassInfo> _classes = new(StringComparer.OrdinalIgnoreCase);
            private readonly HashSet<string> _loadedImports = new(StringComparer.OrdinalIgnoreCase);
            private readonly HashSet<string> _consts = new(StringComparer.OrdinalIgnoreCase);
            private readonly string[]? _sourceLines;
            private readonly Stack<ClassInfo?> _classStack = new();
            private static readonly MathMarker _mathMarker = new();
            private static readonly StdNamespace _stdMarker = new();
            private static readonly NetNamespace _netMarker = new();
            private static readonly ClrNamespace _clrMarker = new("");
            private bool _stdEnabled = false;
            private bool _netEnabled = false;
            private bool _clrEnabled = false;
            private readonly List<Assembly> _clrAssemblies = new();
            private readonly Dictionary<string, Type> _clrTypeCache = new(StringComparer.Ordinal);
            private static readonly List<string> _stdMathAliases = new() { "sin","cos","tan","sqrt","abs","floor","ceil","round","exp","log","pow","min","max" };
            private static readonly HttpClient _httpClient = CreateHttpClient();

            private sealed class MathMarker { }
            private sealed class StdNamespace { }
            private sealed class NetNamespace { }
            private sealed class ClrNamespace
            {
                public string Path { get; }
                public ClrNamespace(string path) { Path = path; }
                public override string ToString() => string.IsNullOrEmpty(Path) ? "cs" : $"cs.{Path}";
            }
            private sealed class ClrTypeHandle
            {
                public Type Type { get; }
                public ClrTypeHandle(Type type) { Type = type; }
                public override string ToString() => Type.FullName ?? Type.Name;
            }
            private sealed class ClrInstanceHandle
            {
                public object Instance { get; }
                public ClrInstanceHandle(object instance) { Instance = instance; }
                public override string ToString() => Instance?.ToString() ?? "null";
            }

            public Interpreter(string? source = null)
            {
                _sourceLines = string.IsNullOrEmpty(source) ? null : source.Replace("\r", "").Split('\n');
            }

            private static HttpClient CreateHttpClient()
            {
                var client = new HttpClient();
                client.Timeout = TimeSpan.FromSeconds(10);
                try { client.DefaultRequestHeaders.UserAgent.ParseAdd("C-Hyphen-Net/0.1"); }
                catch { }
                return client;
            }

            public void Run(ProgramNode prog)
            {
                
                foreach (var s in prog.Statements)
                {
                    if (s is ClassDecl cd && !string.IsNullOrEmpty(cd.Name))
                    {
                        var ci = new ClassInfo(cd);
                        _classes[cd.Name] = ci;
                    }
                }

                
                foreach (var ci in _classes.Values)
                {
                    _classStack.Push(ci);
                    foreach (var f in ci.Fields)
                    {
                        if (!f.Modifiers.Contains("static")) continue;
                        if (f.Init != null)
                        {
                            var val = EvalExpr(f.Init);
                            ci.SetStatic(f.Name, ConvertToDeclaredType(val, f.TypeName));
                        }
                        else if (f.ArraySize.HasValue)
                        {
                            ci.SetStatic(f.Name, new object?[f.ArraySize.Value]);
                        }
                    }
                    _classStack.Pop();
                }

                foreach (var s in prog.Statements)
                {
                    if (s is FunctionDecl fd)
                    {
                        if (!string.IsNullOrEmpty(fd.Name)) _functions[fd.Name] = fd;
                        continue;
                    }
                    if (s is ClassDecl) continue;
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
                        if (v.IsConst) _consts.Add(v.Name);
                        if (v.ArraySize.HasValue && v.Init == null)
                            _vars[v.Name] = new object?[v.ArraySize.Value];
                        else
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
                            if (o.Kind == "debugger")
                            {
                                Console.ForegroundColor = ConsoleColor.Yellow;
                                Console.WriteLine($"[debugger] at {o.Line}:{o.Column}");
                                if (_sourceLines != null && o.Line > 0 && o.Line <= _sourceLines.Length)
                                {
                                    var lineText = _sourceLines[o.Line - 1];
                                    Console.WriteLine(lineText);
                                    int caret = Math.Max(0, Math.Min(o.Column - 1, lineText.Length));
                                    Console.WriteLine(new string(' ', caret) + "^");
                                }
                                Console.WriteLine("Current variables:");
                                foreach (var kv in _vars) Console.WriteLine($"  {kv.Key} = {kv.Value}");
                                Console.ResetColor();
                            }
                            if (o.Kind == "yield")
                            {
                                Console.ForegroundColor = ConsoleColor.Yellow;
                                Console.WriteLine($"[yield] at {o.Line}:{o.Column}");
                                Console.ResetColor();
                            }
                        }
                        break;
                    case ClassDecl _:
                        break;
                    case EnumDecl ed:
                        ExecuteEnum(ed);
                        break;
                    case ImportDecl imp:
                        ExecuteImport(imp);
                        break;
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
                    if (_vars.TryGetValue("this", out var th) && th is InstanceValue inst)
                    {
                        if (!inst.Class.IsStatic(id.Name) && inst.InstanceFields.TryGetValue(id.Name, out var fv)) return fv;
                        var sv = inst.Class.GetStatic(id.Name);
                        if (sv.found) return sv.value;
                    }
                    var currentClass = _classStack.Count > 0 ? _classStack.Peek() : null;
                    if (currentClass != null)
                    {
                        var sv = currentClass.GetStatic(id.Name);
                        if (sv.found) return sv.value;
                    }
                    if (_classes.TryGetValue(id.Name, out var ci)) return ci;
                    if (string.Equals(id.Name, "Math", StringComparison.OrdinalIgnoreCase) || string.Equals(id.Name, "System.Math", StringComparison.OrdinalIgnoreCase))
                        return _mathMarker;
                    if (string.Equals(id.Name, "std", StringComparison.OrdinalIgnoreCase) || string.Equals(id.Name, "stdio", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!_stdEnabled)
                            throw new RuntimeException("Namespace 'std' requires 'using std;'", id.Line, id.Column);
                        return _stdMarker;
                    }
                    if (string.Equals(id.Name, "net", StringComparison.OrdinalIgnoreCase) || string.Equals(id.Name, "network", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!_netEnabled)
                            throw new RuntimeException("Namespace 'net' requires 'using net;'", id.Line, id.Column);
                        return _netMarker;
                    }
                    if (string.Equals(id.Name, "cs", StringComparison.OrdinalIgnoreCase) || string.Equals(id.Name, "clr", StringComparison.OrdinalIgnoreCase) || string.Equals(id.Name, "dotnet", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!_clrEnabled)
                            throw new RuntimeException("Namespace 'cs' requires 'using cs;'", id.Line, id.Column);
                        return _clrMarker;
                    }
                    var suggestion = SuggestName(id.Name, _vars.Keys.Concat(_classes.Keys));
                    var msg = $"Undefined variable '{id.Name}'";
                    if (!string.IsNullOrEmpty(suggestion)) msg += $". Did you mean '{suggestion}'?";
                    throw new RuntimeException(msg, id.Line, id.Column);
                case BinaryExpr b:
                    if (b.Op == "=")
                    {
                        if (b.Left is IdentifierExpr ident)
                        {
                            if (_consts.Contains(ident.Name))
                                throw new RuntimeException($"Cannot assign to const '{ident.Name}'", ident.Line, ident.Column);
                            var rval = EvalExpr(b.Right);

                            if (_vars.TryGetValue("this", out var thisVal) && thisVal is InstanceValue thisInst)
                            {
                                var field = thisInst.Class.FindField(ident.Name);
                                if (field != null && !field.Modifiers.Contains("static"))
                                {
                                    thisInst.InstanceFields[ident.Name] = ConvertToDeclaredType(rval, field.TypeName);
                                    return rval;
                                }
                                if (thisInst.Class.IsStatic(ident.Name))
                                {
                                    thisInst.Class.SetStatic(ident.Name, rval);
                                    return rval;
                                }
                            }
                            else
                            {
                                var classCtxAssign = _classStack.Count > 0 ? _classStack.Peek() : null;
                                if (classCtxAssign != null && classCtxAssign.IsStatic(ident.Name))
                                {
                                    classCtxAssign.SetStatic(ident.Name, rval);
                                    return rval;
                                }
                            }

                            if (_types.TryGetValue(ident.Name, out var declared))
                                _vars[ident.Name] = ConvertToDeclaredType(rval, declared);
                            else
                                _vars[ident.Name] = rval;
                            return rval;
                        }
                        if (b.Left is MemberAccessExpr ma)
                        {
                            return AssignMember(ma, EvalExpr(b.Right));
                        }
                        if (b.Left is IndexExpr ie)
                        {
                            return AssignIndex(ie, EvalExpr(b.Right));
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
                case MemberAccessExpr ma:
                    return EvalMemberAccess(ma);
                case NewExpr ne:
                    return CreateInstance(ne.TypeName, e.Line, e.Column);
                case IndexExpr ie:
                    return EvalIndex(ie);
                default:
                    return null;
            }
        }

            private object? EvalCall(CallExpr call)
            {
                if (call.Callee == "init")
                {
                    System.Console.WriteLine("detected");
                }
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
                if (string.Equals(call.Callee, "Input", StringComparison.OrdinalIgnoreCase))
                {
                    if (call.Args.Count > 0)
                    {
                        var prompt = EvalExpr(call.Args[0]);
                        Console.Write(prompt?.ToString() ?? string.Empty);
                    }
                    return Console.ReadLine() ?? string.Empty;
                }
                
                if (call.Target != null)
                {
                    var targetVal = EvalExpr(call.Target);
                    if (targetVal is ClassInfo ciForStatic)
                    {
                        var m = ciForStatic.FindMethod(call.Callee, true);
                        if (m == null)
                        {
                            var suggestion = SuggestName(call.Callee, ciForStatic.Methods.Where(mm => mm.Modifiers.Contains("static")).Select(mm => mm.Name));
                            var msg = $"Undefined static method '{call.Callee}' on '{ciForStatic.Name}'";
                            if (!string.IsNullOrEmpty(suggestion)) msg += $". Did you mean '{suggestion}'?";
                            throw new RuntimeException(msg, call.Line, call.Column);
                        }
                        return InvokeMethod(m, null, call, ciForStatic);
                    }
                    if (targetVal is InstanceValue inst)
                    {
                        var m = inst.Class.FindMethod(call.Callee, false);
                        if (m == null)
                        {
                            var suggestion = SuggestName(call.Callee, inst.Class.Methods.Where(mm => !mm.Modifiers.Contains("static")).Select(mm => mm.Name));
                            var msg = $"Undefined method '{call.Callee}' on '{inst.Class.Name}'";
                            if (!string.IsNullOrEmpty(suggestion)) msg += $". Did you mean '{suggestion}'?";
                            throw new RuntimeException(msg, call.Line, call.Column);
                        }
                        return InvokeMethod(m, inst, call, inst.Class);
                    }
                    if (targetVal is MathMarker)
                    {
                        return EvalMath(call);
                    }
                    if (targetVal is StdNamespace)
                    {
                        return EvalStd(call);
                    }
                    if (targetVal is NetNamespace)
                    {
                        return EvalNet(call);
                    }
                    if (targetVal is ClrNamespace clrNs)
                    {
                        return EvalClr(call, clrNs);
                    }
                    if (targetVal is ClrTypeHandle clrType)
                    {
                        return InvokeClrMethod(clrType.Type, null, call.Callee, EvalArgs(call.Args), call.Line, call.Column);
                    }
                    if (targetVal is ClrInstanceHandle clrInst)
                    {
                        return InvokeClrMethod(clrInst.Instance.GetType(), clrInst.Instance, call.Callee, EvalArgs(call.Args), call.Line, call.Column);
                    }
                    throw new RuntimeException($"Cannot call '{call.Callee}' on target", call.Line, call.Column);
                }

                var currentClass = _classStack.Count > 0 ? _classStack.Peek() : null;
                if (currentClass != null)
                {
                    var method = currentClass.FindMethod(call.Callee, false);
                    if (method != null)
                    {
                        InstanceValue? thisInst = null;
                        if (_vars.TryGetValue("this", out var tv) && tv is InstanceValue iv) thisInst = iv;
                        if (method.Modifiers != null && method.Modifiers.Contains("static")) thisInst = null;
                        return InvokeMethod(method, thisInst, call, currentClass);
                    }
                }
                if (_functions.TryGetValue(call.Callee, out var fd))
                {
                    return InvokeMethod(fd, null, call, null);
                }
                var suggestionGlobal = SuggestName(call.Callee, _functions.Keys);
                var msgGlobal = $"Undefined function '{call.Callee}'";
                if (!string.IsNullOrEmpty(suggestionGlobal)) msgGlobal += $". Did you mean '{suggestionGlobal}'?";
                throw new RuntimeException(msgGlobal, call.Line, call.Column);
            }

            private object? InvokeMethod(FunctionDecl fd, InstanceValue? instance, CallExpr call, ClassInfo? classCtx)
            {
                bool isStatic = fd.Modifiers != null && fd.Modifiers.Contains("static");
                if (instance == null && !isStatic) throw new RuntimeException($"Method '{fd.Name}' is not static", call.Line, call.Column);
                if (instance != null && isStatic) throw new RuntimeException($"Static method '{fd.Name}' cannot be called on instance", call.Line, call.Column);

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
                    if (instance != null) _vars["this"] = instance;
                    if (classCtx != null) _classStack.Push(classCtx);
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
                    if (classCtx != null) _classStack.Pop();
                    return rex.Value;
                }
                _vars.Clear();
                foreach (var kv in savedVars) _vars[kv.Key] = kv.Value;
                _types.Clear();
                foreach (var kv in savedTypes) _types[kv.Key] = kv.Value;
                if (classCtx != null) _classStack.Pop();
                return null;
            }

            private object? ConvertToDeclaredType(object? val, string typeName)
            {
                if (string.IsNullOrEmpty(typeName)) return val;
                var tRaw = typeName.Trim();
                bool nullable = tRaw.EndsWith("?");
                var t = nullable ? tRaw.Substring(0, tRaw.Length - 1).ToLowerInvariant() : tRaw.ToLowerInvariant();

                if (nullable && val == null) return null;
                try
                {
                    switch (t)
                    {
                        case "byte": return (byte)ToLong(val);
                        case "sbyte": return (sbyte)ToLong(val);
                        case "short": return (short)ToLong(val);
                        case "ushort": return (ushort)ToLong(val);
                        case "int": return (int)ToLong(val);
                        case "uint": return (uint)ToLong(val);
                        case "long": return ToLong(val);
                        case "ulong": return (ulong)ToLong(val);

                        case "double": return ToDouble(val);
                        case "float": return (float)ToDouble(val);
                        case "decimal": return (decimal)ToDouble(val);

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

            private void ExecuteImport(ImportDecl imp)
            {
                var rawPath = imp.Path.Trim();
                if (rawPath.StartsWith("\"") && rawPath.EndsWith("\"")) rawPath = rawPath.Substring(1, rawPath.Length - 2);
                if (string.IsNullOrEmpty(rawPath)) return;

                if (string.Equals(rawPath, "std", StringComparison.OrdinalIgnoreCase) || string.Equals(rawPath, "stdio", StringComparison.OrdinalIgnoreCase))
                {
                    _stdEnabled = true;
                    return;
                }
                if (string.Equals(rawPath, "net", StringComparison.OrdinalIgnoreCase) || string.Equals(rawPath, "network", StringComparison.OrdinalIgnoreCase))
                {
                    _netEnabled = true;
                    return;
                }
                if (string.Equals(rawPath, "cs", StringComparison.OrdinalIgnoreCase) || string.Equals(rawPath, "clr", StringComparison.OrdinalIgnoreCase) || string.Equals(rawPath, "dotnet", StringComparison.OrdinalIgnoreCase))
                {
                    _clrEnabled = true;
                    return;
                }

                var fullPath = ResolvePath(rawPath);
                if (fullPath == null || !File.Exists(fullPath))
                {
                    throw new RuntimeException($"import not found: {rawPath}", imp.Line, imp.Column);
                }

                if (_loadedImports.Contains(fullPath)) return;
                _loadedImports.Add(fullPath);

                var src = File.ReadAllText(fullPath);
                var toks = new List<Token>();
                Lexer.AddTokens(src, toks);
                var prog = Parser.ParseProgramFromTokens(toks, src);
                if (prog != null) Run(prog);
            }

            private string? ResolvePath(string path)
            {
                if (Path.IsPathRooted(path) && File.Exists(path)) return Path.GetFullPath(path);
                var cwd = Directory.GetCurrentDirectory();
                var probe1 = Path.Combine(cwd, path);
                if (File.Exists(probe1)) return Path.GetFullPath(probe1);
                var baseDir = AppContext.BaseDirectory ?? cwd;
                var probe2 = Path.Combine(baseDir, path);
                if (File.Exists(probe2)) return Path.GetFullPath(probe2);
                var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                var probe3 = Path.Combine(home, path);
                if (File.Exists(probe3)) return Path.GetFullPath(probe3);
                return null;
            }

            private void ExecuteEnum(EnumDecl ed)
            {
                long value = 0;
                foreach (var m in ed.Members)
                {
                    var fullName = $"{ed.Name}.{m}";
                    _vars[fullName] = value;
                    _consts.Add(fullName);
                    value++;
                }
            }

            private InstanceValue CreateInstance(string typeName, int line, int col)
            {
                if (!_classes.TryGetValue(typeName, out var ci))
                    throw new RuntimeException($"Unknown class '{typeName}'", line, col);
                var inst = new InstanceValue(ci);
                var saved = _vars.ContainsKey("this") ? _vars["this"] : null;
                var hadThis = _vars.ContainsKey("this");
                try
                {
                    _vars["this"] = inst;
                    foreach (var f in ci.Fields)
                    {
                        if (f.Modifiers.Contains("static")) continue;
                        if (f.Init != null)
                        {
                            var val = EvalExpr(f.Init);
                            inst.InstanceFields[f.Name] = ConvertToDeclaredType(val, f.TypeName);
                        }
                        else if (f.ArraySize.HasValue)
                        {
                            inst.InstanceFields[f.Name] = new object?[f.ArraySize.Value];
                        }
                    }
                }
                finally
                {
                    if (hadThis) _vars["this"] = saved;
                    else _vars.Remove("this");
                }
                return inst;
            }

            private object? EvalMemberAccess(MemberAccessExpr ma)
            {
                var target = EvalExpr(ma.Target);
                if (target is InstanceValue inst)
                {
                    if (inst.InstanceFields.TryGetValue(ma.Member, out var v)) return v;
                    var staticVal = inst.Class.GetStatic(ma.Member);
                    if (staticVal.found) return staticVal.value;
                    var suggestion = SuggestName(ma.Member, inst.InstanceFields.Keys.Concat(inst.Class.Fields.Select(f=>f.Name)));
                    var msg = $"Undefined member '{ma.Member}' on '{inst.Class.Name}'";
                    if (!string.IsNullOrEmpty(suggestion)) msg += $". Did you mean '{suggestion}'?";
                    throw new RuntimeException(msg, ma.Line, ma.Column);
                }
                if (target is ClassInfo ci)
                {
                    var sv = ci.GetStatic(ma.Member);
                    if (sv.found) return sv.value;
                    var suggestion = SuggestName(ma.Member, ci.Fields.Where(f=>f.Modifiers.Contains("static")).Select(f=>f.Name));
                    var msg = $"Undefined static member '{ma.Member}' on '{ci.Name}'";
                    if (!string.IsNullOrEmpty(suggestion)) msg += $". Did you mean '{suggestion}'?";
                    throw new RuntimeException(msg, ma.Line, ma.Column);
                }
                if (target is ClrNamespace clrNs)
                {
                    var nextPath = string.IsNullOrEmpty(clrNs.Path) ? ma.Member : $"{clrNs.Path}.{ma.Member}";
                    var resolved = ResolveClrType(nextPath);
                    if (resolved != null) return new ClrTypeHandle(resolved);
                    return new ClrNamespace(nextPath);
                }
                if (target is ClrTypeHandle clrType)
                {
                    var nested = clrType.Type.GetNestedType(ma.Member, BindingFlags.Public);
                    if (nested != null) return new ClrTypeHandle(nested);
                    return GetClrMemberValue(clrType.Type, null, ma.Member, ma.Line, ma.Column);
                }
                if (target is ClrInstanceHandle clrInst)
                {
                    return GetClrMemberValue(clrInst.Instance.GetType(), clrInst.Instance, ma.Member, ma.Line, ma.Column);
                }
                if (target is MathMarker) return _mathMarker;
                if (target is StdNamespace) return _stdMarker;
                if (target is NetNamespace) return _netMarker;
                throw new RuntimeException($"Cannot access member '{ma.Member}'", ma.Line, ma.Column);
            }

            private object? EvalIndex(IndexExpr idx)
            {
                var target = EvalExpr(idx.Target);
                var indexVal = ToLong(EvalExpr(idx.Index));
                if (target is object?[] arr)
                {
                    if (indexVal < 0 || indexVal >= arr.Length) throw new RuntimeException("Index out of range", idx.Line, idx.Column);
                    return arr[indexVal];
                }
                throw new RuntimeException("Target is not indexable", idx.Line, idx.Column);
            }

            private object? AssignIndex(IndexExpr idx, object? value)
            {
                var target = EvalExpr(idx.Target);
                var indexVal = ToLong(EvalExpr(idx.Index));
                if (target is object?[] arr)
                {
                    if (indexVal < 0 || indexVal >= arr.Length) throw new RuntimeException("Index out of range", idx.Line, idx.Column);
                    arr[indexVal] = value;
                    return value;
                }
                throw new RuntimeException("Target is not indexable", idx.Line, idx.Column);
            }

            private object? AssignMember(MemberAccessExpr ma, object? value)
            {
                var target = EvalExpr(ma.Target);
                if (target is InstanceValue inst)
                {
                    if (inst.Class.IsStatic(ma.Member))
                        throw new RuntimeException($"Member '{ma.Member}' is static", ma.Line, ma.Column);
                    inst.InstanceFields[ma.Member] = value;
                    return value;
                }
                if (target is ClassInfo ci)
                {
                    if (!ci.IsStatic(ma.Member))
                        throw new RuntimeException($"Member '{ma.Member}' is not static", ma.Line, ma.Column);
                    ci.SetStatic(ma.Member, value);
                    return value;
                }
                if (target is ClrTypeHandle clrType)
                {
                    SetClrMemberValue(clrType.Type, null, ma.Member, value, ma.Line, ma.Column);
                    return value;
                }
                if (target is ClrInstanceHandle clrInst)
                {
                    SetClrMemberValue(clrInst.Instance.GetType(), clrInst.Instance, ma.Member, value, ma.Line, ma.Column);
                    return value;
                }
                throw new RuntimeException($"Cannot assign member '{ma.Member}'", ma.Line, ma.Column);
            }

            private object? EvalUnary(string op, object? operand)
            {
                if (op == "-")
                {
                    if (operand is long l) return -l;
                    if (operand is double d) return -d;
                }
                if (op == "await") return operand; 
                if (op == "!") return !ToBool(operand);
                return operand;
            }

            private object? EvalMath(CallExpr call)
            {
                string name = call.Callee.ToLowerInvariant();
                double Arg(int idx) => ToDouble(EvalExpr(call.Args[idx]));

                switch (name)
                {
                    case "sin": return Math.Sin(Arg(0));
                    case "cos": return Math.Cos(Arg(0));
                    case "tan": return Math.Tan(Arg(0));
                    case "sqrt": return Math.Sqrt(Arg(0));
                    case "abs": return Math.Abs(Arg(0));
                    case "floor": return Math.Floor(Arg(0));
                    case "ceil": return Math.Ceiling(Arg(0));
                    case "round": return Math.Round(Arg(0));
                    case "exp": return Math.Exp(Arg(0));
                    case "log": return Math.Log(Arg(0));
                    case "pow": return Math.Pow(Arg(0), Arg(1));
                    case "min": return Math.Min(Arg(0), Arg(1));
                    case "max": return Math.Max(Arg(0), Arg(1));
                    default:
                        var suggestion = SuggestName(call.Callee, new [] { "sin","cos","tan","sqrt","abs","floor","ceil","round","exp","log","pow","min","max" });
                        var msg = $"Unsupported Math method '{call.Callee}'";
                        if (!string.IsNullOrEmpty(suggestion)) msg += $". Did you mean '{suggestion}'?";
                        throw new RuntimeException(msg, call.Line, call.Column);
                }
            }

            private object? EvalStd(CallExpr call)
            {
                var name = call.Callee.ToLowerInvariant();
                if (name is "cout" or "print" or "printf" or "puts")
                {
                    foreach (var arg in call.Args)
                    {
                        var val = EvalExpr(arg);
                        Console.Write(val?.ToString() ?? "null");
                    }
                    return null;
                }
                if (name is "println" or "putln")
                {
                    foreach (var arg in call.Args)
                    {
                        var val = EvalExpr(arg);
                        Console.WriteLine(val?.ToString() ?? "null");
                    }
                    return null;
                }
                if (name is "clear" or "cls")
                {
                    try { Console.Clear(); }
                    catch { for (int i = 0; i < 50; i++) Console.WriteLine(); }
                    return null;
                }
                if (name is "read" or "readln")
                {
                    if (call.Args.Count > 0)
                    {
                        var prompt = EvalExpr(call.Args[0]);
                        Console.Write(prompt?.ToString() ?? "");
                    }
                    return Console.ReadLine() ?? "";
                }
                if (name is "readint")
                {
                    if (call.Args.Count > 0)
                    {
                        var prompt = EvalExpr(call.Args[0]);
                        Console.Write(prompt?.ToString() ?? "");
                    }
                    var line = Console.ReadLine();
                    return long.TryParse(line, out var n) ? n : 0L;
                }
                if (name is "readdouble")
                {
                    if (call.Args.Count > 0)
                    {
                        var prompt = EvalExpr(call.Args[0]);
                        Console.Write(prompt?.ToString() ?? "");
                    }
                    var line = Console.ReadLine();
                    return double.TryParse(line, out var d) ? d : 0.0;
                }
                if (name == "len" && call.Args.Count == 1)
                {
                    var v = EvalExpr(call.Args[0]);
                    if (v is string s) return (long)s.Length;
                    if (v is object?[] arr) return (long)arr.Length;
                    if (v is List<object?> list) return (long)list.Count;
                    return 0L;
                }
                if (name == "push" && call.Args.Count == 2)
                {
                    var target = EvalExpr(call.Args[0]);
                    var val = EvalExpr(call.Args[1]);
                    if (target is List<object?> list)
                    {
                        list.Add(val);
                        return list;
                    }
                    if (target is object?[] arr)
                    {
                        var l = arr.ToList();
                        l.Add(val);
                        return l.ToArray();
                    }
                    if (target == null)
                    {
                        var l = new List<object?> { val };
                        return l;
                    }
                    throw new RuntimeException("push target not a list/array", call.Line, call.Column);
                }
                if (name == "pop" && call.Args.Count == 1)
                {
                    var target = EvalExpr(call.Args[0]);
                    if (target is List<object?> list)
                    {
                        if (list.Count == 0) return null;
                        var last = list[^1];
                        list.RemoveAt(list.Count - 1);
                        return last;
                    }
                    if (target is object?[] arr)
                    {
                        if (arr.Length == 0) return null;
                        var l = arr.ToList();
                        var last = l[^1];
                        l.RemoveAt(l.Count - 1);
                        return last;
                    }
                    throw new RuntimeException("pop target not a list/array", call.Line, call.Column);
                }
                if (_stdMathAliases.Contains(name))
                {
                    return EvalMath(new CallExpr(call.Callee, call.Args, null) { Line = call.Line, Column = call.Column });
                }
                throw new RuntimeException($"Unsupported std member '{call.Callee}'", call.Line, call.Column);
            }

            private object? EvalNet(CallExpr call)
            {
                var name = call.Callee.ToLowerInvariant();

                if ((name == "get" || name == "httpget") && call.Args.Count >= 1)
                {
                    var url = EvalExpr(call.Args[0])?.ToString() ?? "";
                    var timeout = call.Args.Count >= 2 ? (int)ToLong(EvalExpr(call.Args[1])) : 10000;
                    return SendHttpText(HttpMethod.Get, url, null, null, timeout, call.Line, call.Column);
                }
                if ((name == "getbytes" || name == "httpgetbytes") && call.Args.Count >= 1)
                {
                    var url = EvalExpr(call.Args[0])?.ToString() ?? "";
                    var timeout = call.Args.Count >= 2 ? (int)ToLong(EvalExpr(call.Args[1])) : 10000;
                    var data = SendHttpBytes(HttpMethod.Get, url, null, null, timeout, call.Line, call.Column, out _);
                    return BytesToArray(data);
                }
                if ((name == "post" || name == "httppost") && call.Args.Count >= 2)
                {
                    var url = EvalExpr(call.Args[0])?.ToString() ?? "";
                    var body = EvalExpr(call.Args[1])?.ToString() ?? "";
                    var contentType = call.Args.Count >= 3 ? EvalExpr(call.Args[2])?.ToString() : "text/plain";
                    var timeout = call.Args.Count >= 4 ? (int)ToLong(EvalExpr(call.Args[3])) : 10000;
                    return SendHttpText(HttpMethod.Post, url, body, contentType, timeout, call.Line, call.Column);
                }
                if (name == "download" && call.Args.Count >= 2)
                {
                    var url = EvalExpr(call.Args[0])?.ToString() ?? "";
                    var path = EvalExpr(call.Args[1])?.ToString() ?? "";
                    var timeout = call.Args.Count >= 3 ? (int)ToLong(EvalExpr(call.Args[2])) : 10000;
                    var bytes = SendHttpBytes(HttpMethod.Get, url, null, null, timeout, call.Line, call.Column, out _);
                    if (string.IsNullOrWhiteSpace(path))
                        throw new RuntimeException("net.download requires an output path", call.Line, call.Column);
                    var fullPath = Path.GetFullPath(path);
                    var dir = Path.GetDirectoryName(fullPath);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllBytes(fullPath, bytes);
                    return fullPath;
                }
                if (name == "resolve" || name == "dns")
                {
                    if (call.Args.Count < 1)
                        throw new RuntimeException("net.resolve requires a host name", call.Line, call.Column);
                    var host = EvalExpr(call.Args[0])?.ToString() ?? "";
                    if (string.IsNullOrWhiteSpace(host))
                        throw new RuntimeException("net.resolve requires a host name", call.Line, call.Column);
                    try
                    {
                        var addrs = Dns.GetHostAddresses(host);
                        var arr = new object?[addrs.Length];
                        for (int i = 0; i < addrs.Length; i++) arr[i] = addrs[i].ToString();
                        return arr;
                    }
                    catch (Exception ex)
                    {
                        throw new RuntimeException($"net.resolve failed: {ex.Message}", call.Line, call.Column);
                    }
                }
                if (name == "ping")
                {
                    if (call.Args.Count < 1)
                        throw new RuntimeException("net.ping requires a host name", call.Line, call.Column);
                    var host = EvalExpr(call.Args[0])?.ToString() ?? "";
                    var timeout = call.Args.Count >= 2 ? (int)ToLong(EvalExpr(call.Args[1])) : 4000;
                    if (string.IsNullOrWhiteSpace(host))
                        throw new RuntimeException("net.ping requires a host name", call.Line, call.Column);
                    try
                    {
                        using var ping = new Ping();
                        var reply = ping.Send(host, NormalizeTimeoutMs(timeout, 4000));
                        if (reply != null && reply.Status == IPStatus.Success) return (long)reply.RoundtripTime;
                        return -1L;
                    }
                    catch (Exception ex)
                    {
                        throw new RuntimeException($"net.ping failed: {ex.Message}", call.Line, call.Column);
                    }
                }

                throw new RuntimeException($"Unsupported net member '{call.Callee}'", call.Line, call.Column);
            }

            private object? EvalClr(CallExpr call, ClrNamespace clrNs)
            {
                var name = call.Callee.ToLowerInvariant();
                if (string.IsNullOrEmpty(clrNs.Path))
                {
                    switch (name)
                    {
                        case "load":
                        case "loadfrom":
                        case "addref":
                        case "ref":
                            if (call.Args.Count < 1)
                                throw new RuntimeException("cs.load requires an assembly path or name", call.Line, call.Column);
                            var rawAsm = EvalExpr(call.Args[0])?.ToString() ?? "";
                            var asm = LoadClrAssembly(rawAsm, call.Line, call.Column);
                            return asm.FullName ?? asm.GetName().Name ?? rawAsm;
                        case "type":
                            if (call.Args.Count < 1)
                                throw new RuntimeException("cs.type requires a type name", call.Line, call.Column);
                            var baseTypeValue = EvalExpr(call.Args[0]);
                            if (call.Args.Count == 1)
                            {
                                var directType = TryResolveClrTypeFromValue(baseTypeValue);
                                if (directType == null)
                                    throw new RuntimeException($"cs.type: type not found '{baseTypeValue}'", call.Line, call.Column);
                                return new ClrTypeHandle(directType);
                            }
                            else
                            {
                                var typeArgs = ResolveClrTypeArgsFromCall(call.Args, 1, call.Line, call.Column);
                                var baseType = ResolveClrGenericDefinition(baseTypeValue, typeArgs.Count, call.Line, call.Column);
                                var closed = baseType.MakeGenericType(typeArgs.ToArray());
                                return new ClrTypeHandle(closed);
                            }
                        case "new":
                            if (call.Args.Count < 1)
                                throw new RuntimeException("cs.new requires a type or type name", call.Line, call.Column);
                            var newTypeArg = EvalExpr(call.Args[0]);
                            var newType = ResolveClrTypeFromValue(newTypeArg, call.Line, call.Column, allowInstance: false);
                            var ctorArgs = EvalArgs(call.Args, 1);
                            return CreateClrInstance(newType, ctorArgs, call.Line, call.Column);
                        case "call":
                            if (call.Args.Count < 2)
                                throw new RuntimeException("cs.call requires a target and method name", call.Line, call.Column);
                            var callTarget = EvalExpr(call.Args[0]);
                            var methodName = EvalExpr(call.Args[1])?.ToString() ?? "";
                            var callArgs = EvalArgs(call.Args, 2);
                            return InvokeClrTarget(callTarget, methodName, callArgs, call.Line, call.Column);
                        case "callg":
                            if (call.Args.Count < 3)
                                throw new RuntimeException("cs.callg requires a target, method name, and type arguments", call.Line, call.Column);
                            var callTargetG = EvalExpr(call.Args[0]);
                            var methodNameG = EvalExpr(call.Args[1])?.ToString() ?? "";
                            var typeArgsG = ResolveClrTypeArgsFromValue(EvalExpr(call.Args[2]), call.Line, call.Column);
                            var callArgsG = EvalArgs(call.Args, 3);
                            return InvokeClrGenericTarget(callTargetG, methodNameG, typeArgsG, callArgsG, call.Line, call.Column);
                        case "get":
                            if (call.Args.Count < 2)
                                throw new RuntimeException("cs.get requires a target and member name", call.Line, call.Column);
                            var getTarget = EvalExpr(call.Args[0]);
                            var memberName = EvalExpr(call.Args[1])?.ToString() ?? "";
                            return GetClrMember(getTarget, memberName, call.Line, call.Column);
                        case "set":
                            if (call.Args.Count < 3)
                                throw new RuntimeException("cs.set requires a target, member name, and value", call.Line, call.Column);
                            var setTarget = EvalExpr(call.Args[0]);
                            var setMember = EvalExpr(call.Args[1])?.ToString() ?? "";
                            var setValue = EvalExpr(call.Args[2]);
                            SetClrMember(setTarget, setMember, setValue, call.Line, call.Column);
                            return setValue;
                        case "typeof":
                            if (call.Args.Count < 1)
                                throw new RuntimeException("cs.typeof requires a value or type name", call.Line, call.Column);
                            var typeOfArg = EvalExpr(call.Args[0]);
                            var typeOfResolved = ResolveClrTypeFromValue(typeOfArg, call.Line, call.Column, allowInstance: true);
                            return new ClrTypeHandle(typeOfResolved);
                        case "assemblies":
                        case "list":
                            return ListClrAssemblies();
                    }
                }

                var targetType = ResolveClrType(clrNs.Path);
                if (targetType != null)
                {
                    var args = EvalArgs(call.Args);
                    return InvokeClrMethod(targetType, null, call.Callee, args, call.Line, call.Column);
                }

                var ctorTypeName = $"{clrNs.Path}.{call.Callee}";
                var ctorType = ResolveClrType(ctorTypeName);
                if (ctorType != null)
                {
                    var args = EvalArgs(call.Args);
                    return CreateClrInstance(ctorType, args, call.Line, call.Column);
                }

                throw new RuntimeException($"CLR type not found '{clrNs.Path}'", call.Line, call.Column);
            }

            private List<object?> EvalArgs(List<Expr> args, int startIndex = 0)
            {
                var list = new List<object?>();
                for (int i = startIndex; i < args.Count; i++) list.Add(EvalExpr(args[i]));
                return list;
            }

            private List<Type> ResolveClrTypeArgsFromCall(List<Expr> args, int startIndex, int line, int column)
            {
                if (args.Count <= startIndex) return new List<Type>();
                if (args.Count - startIndex == 1)
                {
                    return ResolveClrTypeArgsFromValue(EvalExpr(args[startIndex]), line, column);
                }
                var list = new List<Type>();
                for (int i = startIndex; i < args.Count; i++)
                {
                    list.Add(ResolveClrTypeFromValue(EvalExpr(args[i]), line, column, allowInstance: false));
                }
                return list;
            }

            private List<Type> ResolveClrTypeArgsFromValue(object? value, int line, int column)
            {
                var list = new List<Type>();
                switch (value)
                {
                    case object?[] arr:
                        foreach (var item in arr)
                        {
                            list.Add(ResolveClrTypeFromValue(item, line, column, allowInstance: false));
                        }
                        break;
                    case List<object?> l:
                        foreach (var item in l)
                        {
                            list.Add(ResolveClrTypeFromValue(item, line, column, allowInstance: false));
                        }
                        break;
                    default:
                        list.Add(ResolveClrTypeFromValue(value, line, column, allowInstance: false));
                        break;
                }
                return list;
            }

            private Type ResolveClrGenericDefinition(object? value, int genericArgCount, int line, int column)
            {
                var baseType = TryResolveClrTypeFromValue(value, genericArgCount);
                if (baseType == null)
                    throw new RuntimeException($"cs.type: type not found '{value}'", line, column);

                if (baseType.IsGenericType && !baseType.IsGenericTypeDefinition)
                    baseType = baseType.GetGenericTypeDefinition();

                if (!baseType.IsGenericTypeDefinition)
                    throw new RuntimeException($"cs.type: '{baseType.FullName ?? baseType.Name}' is not a generic type definition", line, column);

                if (baseType.GetGenericArguments().Length != genericArgCount)
                    throw new RuntimeException($"cs.type: expected {baseType.GetGenericArguments().Length} type args for '{baseType.FullName ?? baseType.Name}'", line, column);

                return baseType;
            }

            private Assembly LoadClrAssembly(string raw, int line, int column)
            {
                if (string.IsNullOrWhiteSpace(raw))
                    throw new RuntimeException("cs.load requires an assembly path or name", line, column);

                Assembly asm;
                var resolved = ResolvePath(raw);
                if (!string.IsNullOrEmpty(resolved) && File.Exists(resolved))
                {
                    asm = Assembly.LoadFrom(resolved);
                }
                else
                {
                    asm = Assembly.Load(raw);
                }

                if (_clrAssemblies.All(a => !string.Equals(a.FullName, asm.FullName, StringComparison.OrdinalIgnoreCase)))
                {
                    _clrAssemblies.Add(asm);
                    _clrTypeCache.Clear();
                }
                return asm;
            }

            private object?[] ListClrAssemblies()
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var list = new List<object?>();
                foreach (var asm in GetClrAssemblies())
                {
                    var name = asm.FullName ?? asm.GetName().Name ?? "";
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    if (seen.Add(name)) list.Add(name);
                }
                return list.ToArray();
            }

            private IEnumerable<Assembly> GetClrAssemblies()
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    var name = asm.FullName ?? asm.GetName().Name ?? "";
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    if (seen.Add(name)) yield return asm;
                }
                foreach (var asm in _clrAssemblies)
                {
                    var name = asm.FullName ?? asm.GetName().Name ?? "";
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    if (seen.Add(name)) yield return asm;
                }
            }

            private Type? ResolveClrType(string name)
            {
                if (string.IsNullOrWhiteSpace(name)) return null;
                if (_clrTypeCache.TryGetValue(name, out var cached)) return cached;

                var t = Type.GetType(name, false, false) ?? Type.GetType(name, false, true);
                if (t == null)
                {
                    foreach (var asm in GetClrAssemblies())
                    {
                        try
                        {
                            t = asm.GetType(name, false, false) ?? asm.GetType(name, false, true);
                        }
                        catch
                        {
                            t = null;
                        }
                        if (t != null) break;
                    }
                }
                if (t != null) _clrTypeCache[name] = t;
                return t;
            }

            private static string AppendGenericArity(string name, int count)
            {
                if (string.IsNullOrWhiteSpace(name) || count <= 0) return name;
                return name.Contains("`", StringComparison.Ordinal) ? name : $"{name}`{count}";
            }

            private Type? TryResolveClrTypeFromValue(object? value, int genericArgCount = 0)
            {
                if (value is ClrTypeHandle clrType) return clrType.Type;
                if (value is Type t) return t;

                string? name = value switch
                {
                    ClrNamespace clrNs => clrNs.Path,
                    string s => s,
                    _ => null
                };

                if (!string.IsNullOrWhiteSpace(name))
                {
                    var resolved = ResolveClrType(name);
                    if (resolved == null && genericArgCount > 0)
                        resolved = ResolveClrType(AppendGenericArity(name, genericArgCount));
                    return resolved;
                }
                return null;
            }

            private Type ResolveClrTypeFromValue(object? value, int line, int column, bool allowInstance)
            {
                var resolved = TryResolveClrTypeFromValue(value);
                if (resolved != null) return resolved;
                if (allowInstance && value is ClrInstanceHandle clrInst) return clrInst.Instance.GetType();
                if (allowInstance && value != null) return value.GetType();
                throw new RuntimeException("cs.typeof/cs.new: cannot resolve CLR type", line, column);
            }

            private object? InvokeClrTarget(object? target, string methodName, List<object?> args, int line, int column)
            {
                if (string.IsNullOrWhiteSpace(methodName))
                    throw new RuntimeException("cs.call: method name is required", line, column);

                object? instance = null;
                Type? targetType = null;

                switch (target)
                {
                    case ClrInstanceHandle clrInst:
                        instance = clrInst.Instance;
                        targetType = clrInst.Instance.GetType();
                        break;
                    case ClrTypeHandle clrType:
                        targetType = clrType.Type;
                        break;
                    case ClrNamespace clrNs:
                        targetType = ResolveClrType(clrNs.Path);
                        break;
                    case Type t:
                        targetType = t;
                        break;
                    case string s:
                        targetType = ResolveClrType(s);
                        if (targetType == null) instance = s;
                        break;
                    default:
                        instance = target;
                        targetType = target?.GetType();
                        break;
                }

                if (targetType == null)
                    throw new RuntimeException("cs.call: target type could not be resolved", line, column);

                return InvokeClrMethod(targetType, instance, methodName, args, line, column);
            }

            private object? InvokeClrGenericTarget(object? target, string methodName, List<Type> genericArgs, List<object?> args, int line, int column)
            {
                if (string.IsNullOrWhiteSpace(methodName))
                    throw new RuntimeException("cs.callg: method name is required", line, column);
                if (genericArgs.Count == 0)
                    throw new RuntimeException("cs.callg: type arguments are required", line, column);

                object? instance = null;
                Type? targetType = null;

                switch (target)
                {
                    case ClrInstanceHandle clrInst:
                        instance = clrInst.Instance;
                        targetType = clrInst.Instance.GetType();
                        break;
                    case ClrTypeHandle clrType:
                        targetType = clrType.Type;
                        break;
                    case ClrNamespace clrNs:
                        targetType = ResolveClrType(clrNs.Path);
                        break;
                    case Type t:
                        targetType = t;
                        break;
                    case string s:
                        targetType = ResolveClrType(s);
                        if (targetType == null) instance = s;
                        break;
                    default:
                        instance = target;
                        targetType = target?.GetType();
                        break;
                }

                if (targetType == null)
                    throw new RuntimeException("cs.callg: target type could not be resolved", line, column);

                return InvokeClrGenericMethod(targetType, instance, methodName, genericArgs, args, line, column);
            }

            private object? GetClrMember(object? target, string memberName, int line, int column)
            {
                if (string.IsNullOrWhiteSpace(memberName))
                    throw new RuntimeException("cs.get: member name is required", line, column);

                if (target is ClrInstanceHandle clrInst)
                    return GetClrMemberValue(clrInst.Instance.GetType(), clrInst.Instance, memberName, line, column);
                if (target is ClrTypeHandle clrType)
                    return GetClrMemberValue(clrType.Type, null, memberName, line, column);
                if (target is ClrNamespace clrNs)
                {
                    var t = ResolveClrType(clrNs.Path);
                    if (t != null) return GetClrMemberValue(t, null, memberName, line, column);
                }
                if (target is Type tType)
                    return GetClrMemberValue(tType, null, memberName, line, column);
                if (target is string s)
                {
                    var t = ResolveClrType(s);
                    if (t != null) return GetClrMemberValue(t, null, memberName, line, column);
                }
                if (target != null)
                    return GetClrMemberValue(target.GetType(), target, memberName, line, column);
                throw new RuntimeException("cs.get: target is null", line, column);
            }

            private void SetClrMember(object? target, string memberName, object? value, int line, int column)
            {
                if (string.IsNullOrWhiteSpace(memberName))
                    throw new RuntimeException("cs.set: member name is required", line, column);

                if (target is ClrInstanceHandle clrInst)
                {
                    SetClrMemberValue(clrInst.Instance.GetType(), clrInst.Instance, memberName, value, line, column);
                    return;
                }
                if (target is ClrTypeHandle clrType)
                {
                    SetClrMemberValue(clrType.Type, null, memberName, value, line, column);
                    return;
                }
                if (target is ClrNamespace clrNs)
                {
                    var t = ResolveClrType(clrNs.Path);
                    if (t != null)
                    {
                        SetClrMemberValue(t, null, memberName, value, line, column);
                        return;
                    }
                }
                if (target is Type tType)
                {
                    SetClrMemberValue(tType, null, memberName, value, line, column);
                    return;
                }
                if (target is string s)
                {
                    var t = ResolveClrType(s);
                    if (t != null)
                    {
                        SetClrMemberValue(t, null, memberName, value, line, column);
                        return;
                    }
                }
                if (target != null)
                {
                    SetClrMemberValue(target.GetType(), target, memberName, value, line, column);
                    return;
                }
                throw new RuntimeException("cs.set: target is null", line, column);
            }

            private object? GetClrMemberValue(Type type, object? instance, string memberName, int line, int column)
            {
                var flags = BindingFlags.Public | (instance == null ? BindingFlags.Static : BindingFlags.Instance);
                var prop = type.GetProperty(memberName, flags);
                if (prop != null)
                {
                    try { return WrapClrValue(prop.GetValue(instance)); }
                    catch (Exception ex) { throw new RuntimeException($"cs.get failed: {ex.Message}", line, column); }
                }
                var field = type.GetField(memberName, flags);
                if (field != null)
                {
                    try { return WrapClrValue(field.GetValue(instance)); }
                    catch (Exception ex) { throw new RuntimeException($"cs.get failed: {ex.Message}", line, column); }
                }
                var suggestion = SuggestName(memberName, type.GetMembers(flags).Select(m => m.Name));
                var msg = $"cs.get: member '{memberName}' not found on '{type.FullName ?? type.Name}'";
                if (!string.IsNullOrEmpty(suggestion)) msg += $". Did you mean '{suggestion}'?";
                throw new RuntimeException(msg, line, column);
            }

            private void SetClrMemberValue(Type type, object? instance, string memberName, object? value, int line, int column)
            {
                var flags = BindingFlags.Public | (instance == null ? BindingFlags.Static : BindingFlags.Instance);
                var prop = type.GetProperty(memberName, flags);
                if (prop != null)
                {
                    if (!prop.CanWrite)
                        throw new RuntimeException($"cs.set: property '{memberName}' is read-only", line, column);
                    if (!TryConvertArg(value, prop.PropertyType, out var converted, out _))
                        throw new RuntimeException($"cs.set: cannot convert value to '{prop.PropertyType.Name}'", line, column);
                    try { prop.SetValue(instance, converted); }
                    catch (Exception ex) { throw new RuntimeException($"cs.set failed: {ex.Message}", line, column); }
                    return;
                }
                var field = type.GetField(memberName, flags);
                if (field != null)
                {
                    if (field.IsInitOnly)
                        throw new RuntimeException($"cs.set: field '{memberName}' is read-only", line, column);
                    if (!TryConvertArg(value, field.FieldType, out var converted, out _))
                        throw new RuntimeException($"cs.set: cannot convert value to '{field.FieldType.Name}'", line, column);
                    try { field.SetValue(instance, converted); }
                    catch (Exception ex) { throw new RuntimeException($"cs.set failed: {ex.Message}", line, column); }
                    return;
                }
                var suggestion = SuggestName(memberName, type.GetMembers(flags).Select(m => m.Name));
                var msg = $"cs.set: member '{memberName}' not found on '{type.FullName ?? type.Name}'";
                if (!string.IsNullOrEmpty(suggestion)) msg += $". Did you mean '{suggestion}'?";
                throw new RuntimeException(msg, line, column);
            }

            private object? InvokeClrMethod(Type type, object? instance, string methodName, List<object?> args, int line, int column)
            {
                var flags = BindingFlags.Public | (instance == null ? BindingFlags.Static : BindingFlags.Instance);
                var methods = type.GetMethods(flags).Where(m => string.Equals(m.Name, methodName, StringComparison.Ordinal)).ToArray();
                if (methods.Length == 0)
                {
                    methods = type.GetMethods(flags).Where(m => string.Equals(m.Name, methodName, StringComparison.OrdinalIgnoreCase)).ToArray();
                }
                if (methods.Length == 0)
                {
                    var suggestion = SuggestName(methodName, type.GetMethods(flags).Select(m => m.Name));
                    var msg = $"CLR method '{methodName}' not found on '{type.FullName ?? type.Name}'";
                    if (!string.IsNullOrEmpty(suggestion)) msg += $". Did you mean '{suggestion}'?";
                    throw new RuntimeException(msg, line, column);
                }

                MethodInfo? best = null;
                object?[]? bestArgs = null;
                int bestScore = int.MaxValue;
                foreach (var method in methods)
                {
                    if (!TryBuildArguments(method.GetParameters(), args, out var convertedArgs, out var score))
                        continue;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = method;
                        bestArgs = convertedArgs;
                    }
                }
                if (best == null || bestArgs == null)
                    throw new RuntimeException($"CLR method '{methodName}' argument mismatch", line, column);

                try
                {
                    var result = best.Invoke(instance, bestArgs);
                    return WrapClrValue(result);
                }
                catch (TargetInvocationException tie) when (tie.InnerException != null)
                {
                    throw new RuntimeException($"CLR call failed: {tie.InnerException.Message}", line, column);
                }
                catch (Exception ex)
                {
                    throw new RuntimeException($"CLR call failed: {ex.Message}", line, column);
                }
            }

            private object? InvokeClrGenericMethod(Type type, object? instance, string methodName, List<Type> genericArgs, List<object?> args, int line, int column)
            {
                var flags = BindingFlags.Public | (instance == null ? BindingFlags.Static : BindingFlags.Instance);
                var methods = type.GetMethods(flags)
                    .Where(m => string.Equals(m.Name, methodName, StringComparison.Ordinal) || string.Equals(m.Name, methodName, StringComparison.OrdinalIgnoreCase))
                    .Where(m => m.IsGenericMethodDefinition && m.GetGenericArguments().Length == genericArgs.Count)
                    .ToArray();

                if (methods.Length == 0)
                {
                    var suggestion = SuggestName(methodName, type.GetMethods(flags).Select(m => m.Name));
                    var msg = $"CLR generic method '{methodName}' not found on '{type.FullName ?? type.Name}'";
                    if (!string.IsNullOrEmpty(suggestion)) msg += $". Did you mean '{suggestion}'?";
                    throw new RuntimeException(msg, line, column);
                }

                MethodInfo? best = null;
                object?[]? bestArgs = null;
                int bestScore = int.MaxValue;

                foreach (var method in methods)
                {
                    MethodInfo closed;
                    try
                    {
                        closed = method.MakeGenericMethod(genericArgs.ToArray());
                    }
                    catch
                    {
                        continue;
                    }

                    if (!TryBuildArguments(closed.GetParameters(), args, out var convertedArgs, out var score))
                        continue;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = closed;
                        bestArgs = convertedArgs;
                    }
                }

                if (best == null || bestArgs == null)
                    throw new RuntimeException($"CLR generic method '{methodName}' argument mismatch", line, column);

                try
                {
                    var result = best.Invoke(instance, bestArgs);
                    return WrapClrValue(result);
                }
                catch (TargetInvocationException tie) when (tie.InnerException != null)
                {
                    throw new RuntimeException($"CLR call failed: {tie.InnerException.Message}", line, column);
                }
                catch (Exception ex)
                {
                    throw new RuntimeException($"CLR call failed: {ex.Message}", line, column);
                }
            }

            private object? CreateClrInstance(Type type, List<object?> args, int line, int column)
            {
                var ctors = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance);
                if (ctors.Length == 0 && args.Count == 0)
                {
                    try { return WrapClrValue(Activator.CreateInstance(type)); }
                    catch (Exception ex) { throw new RuntimeException($"cs.new failed: {ex.Message}", line, column); }
                }
                ConstructorInfo? best = null;
                object?[]? bestArgs = null;
                int bestScore = int.MaxValue;
                foreach (var ctor in ctors)
                {
                    if (!TryBuildArguments(ctor.GetParameters(), args, out var convertedArgs, out var score))
                        continue;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = ctor;
                        bestArgs = convertedArgs;
                    }
                }
                if (best == null || bestArgs == null)
                    throw new RuntimeException($"cs.new: no matching constructor for '{type.FullName ?? type.Name}'", line, column);

                try
                {
                    var instance = best.Invoke(bestArgs);
                    return WrapClrValue(instance);
                }
                catch (TargetInvocationException tie) when (tie.InnerException != null)
                {
                    throw new RuntimeException($"cs.new failed: {tie.InnerException.Message}", line, column);
                }
                catch (Exception ex)
                {
                    throw new RuntimeException($"cs.new failed: {ex.Message}", line, column);
                }
            }

            private bool TryBuildArguments(ParameterInfo[] parameters, List<object?> args, out object?[]? convertedArgs, out int score)
            {
                convertedArgs = null;
                score = 0;
                var converted = new object?[parameters.Length];
                int argIndex = 0;

                for (int i = 0; i < parameters.Length; i++)
                {
                    var p = parameters[i];
                    bool isParamsArray = i == parameters.Length - 1 && p.GetCustomAttribute<ParamArrayAttribute>() != null;
                    if (isParamsArray)
                    {
                        var elemType = p.ParameterType.GetElementType() ?? typeof(object);
                        int remaining = args.Count - argIndex;
                        if (remaining < 0) remaining = 0;
                        var arr = Array.CreateInstance(elemType, remaining);
                        for (int j = 0; j < remaining; j++)
                        {
                            if (!TryConvertArg(args[argIndex + j], elemType, out var conv, out var convScore))
                                return false;
                            score += convScore;
                            arr.SetValue(conv, j);
                        }
                        converted[i] = arr;
                        argIndex = args.Count;
                        continue;
                    }

                    if (argIndex >= args.Count)
                    {
                        if (p.HasDefaultValue)
                        {
                            converted[i] = p.DefaultValue;
                            score += 3;
                            continue;
                        }
                        return false;
                    }

                    if (!TryConvertArg(args[argIndex], p.ParameterType, out var convertedArg, out var argScore))
                        return false;
                    converted[i] = convertedArg;
                    score += argScore;
                    argIndex++;
                }

                if (argIndex < args.Count) return false;
                convertedArgs = converted;
                return true;
            }

            private object? UnwrapClrValue(object? value)
            {
                return value switch
                {
                    ClrInstanceHandle clrInst => clrInst.Instance,
                    ClrTypeHandle clrType => clrType.Type,
                    ClrNamespace clrNs => TryResolveClrTypeFromValue(clrNs) ?? value,
                    _ => value
                };
            }

            private bool TryConvertInstanceValue(InstanceValue inst, Type targetType, out object? converted, out int score)
            {
                converted = null;
                score = 0;

                if (typeof(IDynamicMetaObjectProvider).IsAssignableFrom(targetType))
                {
                    var expando = new ExpandoObject();
                    var dict = (IDictionary<string, object?>)expando;
                    foreach (var kv in inst.InstanceFields)
                    {
                        dict[kv.Key] = UnwrapClrValue(kv.Value);
                    }
                    converted = expando;
                    score = 2;
                    return true;
                }

                if (TryConvertInstanceToDictionary(inst, targetType, out converted, out score))
                    return true;

                return false;
            }

            private bool TryConvertInstanceToDictionary(InstanceValue inst, Type targetType, out object? converted, out int score)
            {
                converted = null;
                score = 0;

                if (targetType.IsGenericType)
                {
                    var def = targetType.GetGenericTypeDefinition();
                    if (def == typeof(Dictionary<,>) || def == typeof(IDictionary<,>) || def == typeof(IReadOnlyDictionary<,>))
                    {
                        var keyType = targetType.GetGenericArguments()[0];
                        var valueType = targetType.GetGenericArguments()[1];
                        if (keyType != typeof(string)) return false;

                        var dictType = typeof(Dictionary<,>).MakeGenericType(keyType, valueType);
                        var dict = (IDictionary)Activator.CreateInstance(dictType)!;
                        foreach (var kv in inst.InstanceFields)
                        {
                            object? convertedValue;
                            int convertedScore;
                            if (!TryConvertArg(kv.Value, valueType, out convertedValue, out convertedScore))
                            {
                                convertedValue = UnwrapClrValue(kv.Value);
                                convertedScore = 2;
                            }
                            score += convertedScore;
                            dict[kv.Key] = convertedValue;
                        }
                        converted = dict;
                        score += 2;
                        return true;
                    }
                }

                if (typeof(IDictionary).IsAssignableFrom(targetType))
                {
                    var dict = new Dictionary<string, object?>();
                    foreach (var kv in inst.InstanceFields)
                    {
                        dict[kv.Key] = UnwrapClrValue(kv.Value);
                    }
                    converted = dict;
                    score = 2;
                    return true;
                }

                return false;
            }

            private bool TryConvertArg(object? value, Type targetType, out object? converted, out int score)
            {
                converted = null;
                score = 0;

                value = UnwrapClrValue(value);

                if (value is InstanceValue inst && TryConvertInstanceValue(inst, targetType, out converted, out score))
                    return true;

                if (value == null)
                {
                    if (!targetType.IsValueType || Nullable.GetUnderlyingType(targetType) != null)
                        return true;
                    return false;
                }

                if (targetType == typeof(Type))
                {
                    if (value is Type t)
                    {
                        converted = t;
                        return true;
                    }
                    if (value is string s)
                    {
                        var resolved = ResolveClrType(s);
                        if (resolved != null)
                        {
                            converted = resolved;
                            score = 1;
                            return true;
                        }
                    }
                }

                var valueType = value.GetType();
                if (targetType.IsAssignableFrom(valueType))
                {
                    converted = value;
                    return true;
                }

                var nullableUnderlying = Nullable.GetUnderlyingType(targetType);
                if (nullableUnderlying != null)
                {
                    if (TryConvertArg(value, nullableUnderlying, out var inner, out var innerScore))
                    {
                        converted = inner;
                        score = innerScore + 1;
                        return true;
                    }
                }

                if (targetType.IsEnum)
                {
                    try
                    {
                        if (value is string es)
                        {
                            converted = Enum.Parse(targetType, es, true);
                            score = 1;
                            return true;
                        }
                        if (IsNumeric(value))
                        {
                            converted = Enum.ToObject(targetType, Convert.ToInt64(value));
                            score = 1;
                            return true;
                        }
                    }
                    catch
                    {
                        return false;
                    }
                }

                if (targetType == typeof(string))
                {
                    converted = value.ToString() ?? "";
                    score = 1;
                    return true;
                }

                if (targetType == typeof(char))
                {
                    if (value is char c)
                    {
                        converted = c;
                        return true;
                    }
                    if (value is string cs && cs.Length > 0)
                    {
                        converted = cs[0];
                        score = 1;
                        return true;
                    }
                    if (IsNumeric(value))
                    {
                        converted = (char)Convert.ToInt32(value);
                        score = 1;
                        return true;
                    }
                }

                if (targetType == typeof(bool))
                {
                    if (value is bool b)
                    {
                        converted = b;
                        return true;
                    }
                    if (IsNumeric(value))
                    {
                        converted = Convert.ToInt64(value) != 0;
                        score = 1;
                        return true;
                    }
                    if (value is string bs && bool.TryParse(bs, out var bv))
                    {
                        converted = bv;
                        score = 1;
                        return true;
                    }
                }

                if (IsNumericType(targetType))
                {
                    try
                    {
                        converted = Convert.ChangeType(value, targetType);
                        score = 1;
                        return true;
                    }
                    catch
                    {
                        return false;
                    }
                }

                if (TryConvertEnumerable(value, targetType, out var enumConverted, out var enumScore))
                {
                    converted = enumConverted;
                    score = enumScore;
                    return true;
                }

                return false;
            }

            private bool TryConvertEnumerable(object? value, Type targetType, out object? converted, out int score)
            {
                converted = null;
                score = 0;

                object?[]? items = value switch
                {
                    object?[] arr => arr,
                    List<object?> list => list.ToArray(),
                    _ => null
                };
                if (items == null) return false;

                if (targetType.IsArray)
                {
                    var elemType = targetType.GetElementType() ?? typeof(object);
                    var arr = Array.CreateInstance(elemType, items.Length);
                    for (int i = 0; i < items.Length; i++)
                    {
                        if (!TryConvertArg(items[i], elemType, out var convertedItem, out var convScore))
                            return false;
                        score += convScore;
                        arr.SetValue(convertedItem, i);
                    }
                    converted = arr;
                    score += 1;
                    return true;
                }

                if (targetType.IsGenericType)
                {
                    var def = targetType.GetGenericTypeDefinition();
                    if (def == typeof(IEnumerable<>) || def == typeof(IList<>) || def == typeof(ICollection<>) ||
                        def == typeof(IReadOnlyList<>) || def == typeof(IReadOnlyCollection<>) || def == typeof(List<>))
                    {
                        var elemType = targetType.GetGenericArguments()[0];
                        var listType = typeof(List<>).MakeGenericType(elemType);
                        var list = (System.Collections.IList)Activator.CreateInstance(listType)!;
                        for (int i = 0; i < items.Length; i++)
                        {
                            if (!TryConvertArg(items[i], elemType, out var convertedItem, out var convScore))
                                return false;
                            score += convScore;
                            list.Add(convertedItem);
                        }
                        converted = list;
                        score += 1;
                        return true;
                    }
                }

                return false;
            }

            private static bool IsNumeric(object value)
            {
                var tc = Type.GetTypeCode(value.GetType());
                return tc == TypeCode.Byte || tc == TypeCode.SByte || tc == TypeCode.Int16 || tc == TypeCode.UInt16 ||
                       tc == TypeCode.Int32 || tc == TypeCode.UInt32 || tc == TypeCode.Int64 || tc == TypeCode.UInt64 ||
                       tc == TypeCode.Single || tc == TypeCode.Double || tc == TypeCode.Decimal;
            }

            private static bool IsNumericType(Type type)
            {
                var tc = Type.GetTypeCode(type);
                return tc == TypeCode.Byte || tc == TypeCode.SByte || tc == TypeCode.Int16 || tc == TypeCode.UInt16 ||
                       tc == TypeCode.Int32 || tc == TypeCode.UInt32 || tc == TypeCode.Int64 || tc == TypeCode.UInt64 ||
                       tc == TypeCode.Single || tc == TypeCode.Double || tc == TypeCode.Decimal;
            }

            private object? WrapClrValue(object? value)
            {
                if (value == null) return null;
                if (value is ClrInstanceHandle || value is ClrTypeHandle || value is ClrNamespace) return value;
                if (value is Type t) return new ClrTypeHandle(t);
                if (value is string || value is bool) return value;
                if (value is char c) return c;

                switch (Type.GetTypeCode(value.GetType()))
                {
                    case TypeCode.Byte:
                    case TypeCode.SByte:
                    case TypeCode.Int16:
                    case TypeCode.UInt16:
                    case TypeCode.Int32:
                    case TypeCode.UInt32:
                    case TypeCode.Int64:
                    case TypeCode.UInt64:
                        try { return Convert.ToInt64(value); }
                        catch { return Convert.ToDouble(value); }
                    case TypeCode.Single:
                    case TypeCode.Double:
                    case TypeCode.Decimal:
                        return Convert.ToDouble(value);
                }

                if (value is Array arr)
                {
                    var outArr = new object?[arr.Length];
                    for (int i = 0; i < arr.Length; i++)
                    {
                        outArr[i] = WrapClrValue(arr.GetValue(i));
                    }
                    return outArr;
                }

                return new ClrInstanceHandle(value);
            }

            private byte[] SendHttpBytes(HttpMethod method, string url, string? body, string? contentType, int timeoutMs, int line, int column, out string? charset)
            {
                charset = null;
                if (string.IsNullOrWhiteSpace(url))
                    throw new RuntimeException("net: url is required", line, column);

                using var req = new HttpRequestMessage(method, url);
                if (body != null)
                {
                    var media = string.IsNullOrWhiteSpace(contentType) ? "text/plain" : contentType;
                    req.Content = new StringContent(body, Encoding.UTF8, media);
                }

                var effectiveTimeout = NormalizeTimeoutMs(timeoutMs, 10000);
                using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(effectiveTimeout));
                try
                {
                    using var resp = _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token).GetAwaiter().GetResult();
                    resp.EnsureSuccessStatusCode();
                    charset = resp.Content.Headers.ContentType?.CharSet;
                    return resp.Content.ReadAsByteArrayAsync(cts.Token).GetAwaiter().GetResult();
                }
                catch (OperationCanceledException)
                {
                    throw new RuntimeException($"net request timed out after {effectiveTimeout} ms", line, column);
                }
                catch (Exception ex)
                {
                    throw new RuntimeException($"net.{method.Method.ToLowerInvariant()} failed: {ex.Message}", line, column);
                }
            }

            private string SendHttpText(HttpMethod method, string url, string? body, string? contentType, int timeoutMs, int line, int column)
            {
                var data = SendHttpBytes(method, url, body, contentType, timeoutMs, line, column, out var charset);
                var encoding = Encoding.UTF8;
                if (!string.IsNullOrWhiteSpace(charset))
                {
                    try { encoding = Encoding.GetEncoding(charset!); }
                    catch { }
                }
                return encoding.GetString(data);
            }

            private static object?[] BytesToArray(byte[] data)
            {
                var arr = new object?[data.Length];
                for (int i = 0; i < data.Length; i++) arr[i] = (long)data[i];
                return arr;
            }

            private static int NormalizeTimeoutMs(int raw, int fallback)
            {
                if (raw <= 0) return fallback;
                if (raw > 120000) return 120000;
                return raw;
            }

            private object? EvalBinary(string op, object? left, object? right)
            {
                if (left == null && right == null) return null;
                if (op == "+")
                {
                    if (left is string || right is string) return (left?.ToString() ?? "") + (right?.ToString() ?? "");
                    if (left is InstanceValue || right is InstanceValue) return "[object]";
                    if (left is double || right is double) return ToDouble(left) + ToDouble(right);
                    return ToLong(left) + ToLong(right);
                }
                if (op == "-")
                {
                    if (left is double || right is double) return ToDouble(left) - ToDouble(right);
                    return ToLong(left) - ToLong(right);
                }
                if (op == "<<" )
                {
                    if (left is string || right is string) return (left?.ToString() ?? "") + (right?.ToString() ?? "");
                    return ToLong(left) << (int)ToLong(right);
                }
                if (op == ">>")
                {
                    if (left is string || right is string) return (left?.ToString() ?? "") + (right?.ToString() ?? "");
                    return ToLong(left) >> (int)ToLong(right);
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
                if (string.Equals(lit, "null", StringComparison.OrdinalIgnoreCase)) return null;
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

            private string? SuggestName(string target, IEnumerable<string> candidates)
            {
                if (string.IsNullOrEmpty(target) || candidates == null) return null;
                var best = (name: (string?)null, score: int.MaxValue);
                foreach (var cand in candidates)
                {
                    if (string.IsNullOrEmpty(cand)) continue;
                    var s = LevenshteinDistance(target, cand);
                    if (s < best.score) best = (cand, s);
                }
                return best.score <= Math.Max(2, target.Length / 2) ? best.name : null;
            }

            private int LevenshteinDistance(string a, string b)
            {
                int n = a.Length, m = b.Length;
                var dp = new int[n + 1, m + 1];
                for (int i = 0; i <= n; i++) dp[i, 0] = i;
                for (int j = 0; j <= m; j++) dp[0, j] = j;
                for (int i = 1; i <= n; i++)
                {
                    for (int j = 1; j <= m; j++)
                    {
                        int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                        dp[i, j] = Math.Min(
                            Math.Min(dp[i - 1, j] + 1, dp[i, j - 1] + 1),
                            dp[i - 1, j - 1] + cost);
                    }
                }
                return dp[n, m];
            }

            public IReadOnlyDictionary<string, object?> Vars => _vars;
        }

}
