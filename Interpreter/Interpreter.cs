using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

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
            private bool _stdEnabled = false;
            private static readonly List<string> _stdMathAliases = new() { "sin","cos","tan","sqrt","abs","floor","ceil","round","exp","log","pow","min","max" };

            private sealed class MathMarker { }
            private sealed class StdNamespace { }

            public Interpreter(string? source = null)
            {
                _sourceLines = string.IsNullOrEmpty(source) ? null : source.Replace("\r", "").Split('\n');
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
                if (target is MathMarker) return _mathMarker;
                if (target is StdNamespace) return _stdMarker;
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
