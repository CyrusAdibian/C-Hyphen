using System;
using System.Collections.Generic;
using System.Text;

namespace C_Hyphen.Codegen
{
    public class CSharpTranspiler
    {
        private readonly StringBuilder _sb = new();
        private int _indent;

        private static readonly HashSet<string> CsKeywords = new(StringComparer.Ordinal)
        {
            "abstract","as","base","bool","break","byte","case","catch","char","checked","class","const","continue",
            "decimal","default","delegate","do","double","else","enum","event","explicit","extern","false","finally",
            "fixed","float","for","foreach","goto","if","implicit","in","int","interface","internal","is","lock",
            "long","namespace","new","null","object","operator","out","override","params","private","protected",
            "public","readonly","ref","return","sbyte","sealed","short","sizeof","stackalloc","static","string",
            "struct","switch","this","throw","true","try","typeof","uint","ulong","unchecked","unsafe","ushort",
            "using","virtual","void","volatile","while"
        };

        public string Emit(ProgramNode prog, string className = "C_HyphenScript")
        {
            _sb.Clear();
            _indent = 0;

            AppendLine("using System;");
            AppendLine("using System.Collections.Generic;");
            AppendLine();
            AppendLine($"public static class {EscapeIdentifier(className)}");
            AppendLine("{");
            _indent++;
            EmitHelpers();

            var topLevel = new List<Stmt>();
            foreach (var stmt in prog.Statements)
            {
                switch (stmt)
                {
                    case FunctionDecl fd:
                        EmitFunction(fd);
                        AppendLine();
                        break;
                    case ClassDecl cd:
                        EmitClass(cd);
                        AppendLine();
                        break;
                    case ImportDecl:
                        break;
                    default:
                        topLevel.Add(stmt);
                        break;
                }
            }

            EmitMain(topLevel);
            _indent--;
            AppendLine("}");
            return _sb.ToString();
        }

        private void EmitHelpers()
        {
            AppendLine("private static bool ToBool(object? v)");
            AppendLine("{");
            _indent++;
            AppendLine("if (v == null) return false;");
            AppendLine("if (v is bool b) return b;");
            AppendLine("if (v is int i) return i != 0;");
            AppendLine("if (v is long l) return l != 0;");
            AppendLine("if (v is float f) return Math.Abs(f) > float.Epsilon;");
            AppendLine("if (v is double d) return Math.Abs(d) > double.Epsilon;");
            AppendLine("if (v is string s) return s.Length > 0;");
            AppendLine("return true;");
            _indent--;
            AppendLine("}");
            AppendLine();
        }

        private void EmitMain(List<Stmt> stmts)
        {
            AppendLine("public static void Main(string[] args)");
            AppendLine("{");
            _indent++;
            foreach (var stmt in stmts) EmitStmt(stmt);
            _indent--;
            AppendLine("}");
        }

        private void EmitFunction(FunctionDecl fd)
        {
            var returnType = MapTypeName(fd.ReturnType);
            var name = EscapeIdentifier(fd.Name);
            var parameters = new List<string>();
            foreach (var p in fd.Parameters)
            {
                var pType = MapTypeName(p.TypeName);
                parameters.Add($"{pType} {EscapeIdentifier(p.Name)}");
            }
            AppendLine($"public static {returnType} {name}({string.Join(", ", parameters)})");
            AppendLine("{");
            _indent++;
            EmitStmt(fd.Body);
            if (returnType == "void") AppendLine("return;");
            _indent--;
            AppendLine("}");
        }

        private void EmitClass(ClassDecl cd)
        {
            var className = EscapeIdentifier(cd.Name);
            var bases = new List<string>();
            if (!string.IsNullOrWhiteSpace(cd.BaseName)) bases.Add(MapTypeName(cd.BaseName));
            foreach (var iface in cd.Interfaces) bases.Add(MapTypeName(iface));
            var baseClause = bases.Count > 0 ? $" : {string.Join(", ", bases)}" : "";
            AppendLine($"public class {className}{baseClause}");
            AppendLine("{");
            _indent++;
            foreach (var member in cd.Members)
            {
                switch (member)
                {
                    case VarDecl vd:
                        EmitVarDecl(vd, isField: true);
                        break;
                    case FunctionDecl fd:
                        EmitFunction(fd);
                        break;
                    default:
                        AppendLine("throw new NotSupportedException(\"Unsupported class member\");");
                        break;
                }
            }
            _indent--;
            AppendLine("}");
        }

        private void EmitStmt(Stmt? stmt)
        {
            if (stmt == null) return;
            switch (stmt)
            {
                case BlockStmt b:
                    AppendLine("{");
                    _indent++;
                    foreach (var s in b.Statements) EmitStmt(s);
                    _indent--;
                    AppendLine("}");
                    break;
                case VarDecl v:
                    EmitVarDecl(v, isField: false);
                    break;
                case ExprStmt es:
                    AppendLine($"{EmitExpr(es.Expression)};");
                    break;
                case IfStmt iff:
                    AppendLine($"if ({EmitCondition(iff.Cond)})");
                    EmitStmt(iff.Then ?? new BlockStmt(new List<Stmt>()));
                    if (iff.Else != null)
                    {
                        AppendLine("else");
                        EmitStmt(iff.Else);
                    }
                    break;
                case WhileStmt w:
                    AppendLine($"while ({EmitCondition(w.Cond)})");
                    EmitStmt(w.Body ?? new BlockStmt(new List<Stmt>()));
                    break;
                case DoWhileStmt dw:
                    AppendLine("do");
                    EmitStmt(dw.Body ?? new BlockStmt(new List<Stmt>()));
                    AppendLine($"while ({EmitCondition(dw.Cond)});");
                    break;
                case ForStmt f:
                    AppendLine($"for ({EmitForInit(f.Init)}; {EmitForCond(f.Cond)}; {EmitForIter(f.Iter)})");
                    EmitStmt(f.Body ?? new BlockStmt(new List<Stmt>()));
                    break;
                case ReturnStmt rs:
                    AppendLine(rs.Value != null ? $"return {EmitExpr(rs.Value)};" : "return;");
                    break;
                case OtherStmt o:
                    if (string.Equals(o.Kind, "break", StringComparison.OrdinalIgnoreCase)) AppendLine("break;");
                    else if (string.Equals(o.Kind, "continue", StringComparison.OrdinalIgnoreCase)) AppendLine("continue;");
                    else AppendLine("throw new NotSupportedException(\"Unsupported statement\");");
                    break;
                default:
                    AppendLine("throw new NotSupportedException(\"Unsupported statement\");");
                    break;
            }
        }

        private void EmitVarDecl(VarDecl v, bool isField)
        {
            var typeName = MapTypeName(v.TypeName);
            var name = EscapeIdentifier(v.Name);
            string init;
            if (v.Init != null)
            {
                init = EmitExpr(v.Init);
            }
            else if (v.ArraySize.HasValue)
            {
                var arrayType = typeName == "dynamic" ? "object?" : typeName;
                init = $"new {arrayType}[{v.ArraySize.Value}]";
            }
            else
            {
                init = typeName == "dynamic" ? "null" : "default";
            }

            var declType = isField ? typeName : "var";
            var prefix = v.IsConst && isField ? "readonly " : string.Empty;
            AppendLine($"{prefix}{declType} {name} = {init};");
        }

        private string EmitExpr(Expr? expr)
        {
            if (expr == null) return "null";
            switch (expr)
            {
                case LiteralExpr lit:
                    return FormatLiteral(lit.Value);
                case IdentifierExpr id:
                    return EscapeIdentifier(id.Name);
                case BinaryExpr b:
                    if (b.Op == "=") return $"{EmitExpr(b.Left)} = {EmitExpr(b.Right)}";
                    return $"({EmitExpr(b.Left)} {b.Op} {EmitExpr(b.Right)})";
                case UnaryExpr u:
                    return $"({u.Op}{EmitExpr(u.Operand)})";
                case CallExpr call:
                    return EmitCall(call);
                case MemberAccessExpr ma:
                    return $"{EmitExpr(ma.Target)}.{EscapeIdentifier(ma.Member)}";
                case NewExpr ne:
                    return $"new {MapTypeName(ne.TypeName)}()";
                case IndexExpr idx:
                    return $"{EmitExpr(idx.Target)}[{EmitExpr(idx.Index)}]";
                default:
                    return "null";
            }
        }

        private string EmitCall(CallExpr call)
        {
            if (call.Target == null)
            {
                if (string.Equals(call.Callee, "print", StringComparison.OrdinalIgnoreCase))
                {
                    if (call.Args.Count == 0) return "Console.Write(\"\")";
                    return $"Console.Write({EmitConcat(call.Args)})";
                }
                if (string.Equals(call.Callee, "println", StringComparison.OrdinalIgnoreCase))
                {
                    if (call.Args.Count == 0) return "Console.WriteLine()";
                    return $"Console.WriteLine({EmitConcat(call.Args)})";
                }
            }

            var target = call.Target != null ? $"{EmitExpr(call.Target)}." : "";
            var args = new List<string>();
            foreach (var arg in call.Args) args.Add(EmitExpr(arg));
            return $"{target}{EscapeIdentifier(call.Callee)}({string.Join(", ", args)})";
        }

        private string EmitConcat(List<Expr> args)
        {
            if (args.Count == 1) return EmitExpr(args[0]);
            var parts = new List<string>();
            foreach (var arg in args) parts.Add(EmitExpr(arg));
            return $"string.Concat(new object?[] {{ {string.Join(", ", parts)} }})";
        }

        private string EmitCondition(Expr? expr)
        {
            if (expr == null) return "true";
            return $"ToBool({EmitExpr(expr)})";
        }

        private string EmitForInit(Stmt? init)
        {
            return init switch
            {
                VarDecl v => $"{MapTypeName(v.TypeName)} {EscapeIdentifier(v.Name)} = {EmitExpr(v.Init)}",
                ExprStmt es => EmitExpr(es.Expression),
                _ => string.Empty
            };
        }

        private string EmitForCond(Expr? cond)
        {
            return cond == null ? "true" : EmitCondition(cond);
        }

        private string EmitForIter(Expr? iter)
        {
            return iter == null ? string.Empty : EmitExpr(iter);
        }

        private string FormatLiteral(string raw)
        {
            if (string.Equals(raw, "null", StringComparison.OrdinalIgnoreCase)) return "null";
            if (string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase)) return "true";
            if (string.Equals(raw, "false", StringComparison.OrdinalIgnoreCase)) return "false";
            return raw;
        }

        private string MapTypeName(string typeName)
        {
            if (string.IsNullOrWhiteSpace(typeName)) return "dynamic";
            var t = typeName.Trim();
            return t.ToLowerInvariant() switch
            {
                "void" => "void",
                "unit" => "void",
                "int" => "int",
                "long" => "long",
                "short" => "short",
                "byte" => "byte",
                "uint" => "uint",
                "ulong" => "ulong",
                "ushort" => "ushort",
                "sbyte" => "sbyte",
                "float" => "float",
                "double" => "double",
                "decimal" => "decimal",
                "bool" => "bool",
                "boolean" => "bool",
                "char" => "char",
                "character" => "char",
                "string" => "string",
                "text" => "string",
                "object" => "object",
                "dynamic" => "dynamic",
                "any" => "dynamic",
                _ => EscapeIdentifier(t)
            };
        }

        private string EscapeIdentifier(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            return CsKeywords.Contains(name) ? $"@{name}" : name;
        }

        private void AppendLine(string line = "")
        {
            if (line.Length == 0)
            {
                _sb.AppendLine();
                return;
            }
            _sb.Append(new string(' ', _indent * 4));
            _sb.AppendLine(line);
        }
    }
}
