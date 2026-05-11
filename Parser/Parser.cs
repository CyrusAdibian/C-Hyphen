using System;
using System.Collections.Generic;
using System.Text.Json;
using System.IO;
using System.Security.Cryptography.X509Certificates;

namespace C_Hyphen
{
    
    public class Parser
    {
        private readonly TokenStream _ts;
        private readonly string? _source;
        private static readonly HashSet<string> TypeKeywords = TokenDictionaries.Keywords;
        
        
        private void SetEndFromPrevious(Node n)
        {
            var prev = _ts.Previous();
            if (prev != null)
            {
                n.EndLine = prev.EndLine; n.EndColumn = prev.EndColumn;
            }
            else
            {
                n.EndLine = n.Line; n.EndColumn = n.Column;
            }
        }
        
        
        private Token? Expect(TokenType type, string? value = null, string? message = null)
        {
            var p = _ts.Peek();
            if (p != null && p.Type == type && (value == null || p.Value == value))
            {
                return _ts.Next();
            }
            
            Error(message ?? $"expected {(value ?? type.ToString())}", p);
            return null;
        }

        private Stmt? ParseStatement()
        {
            var t = _ts.Peek();
            if (t == null) return null;

            if (TokenDictionaries.Keywords.Contains(t.Value))
            {
                
                if (t.Value == "public" || t.Value == "private" || t.Value == "protected" || t.Value == "static" || t.Value == "abstract" || t.Value == "final" || t.Value == "async" || t.Value == "const" || t.Value == "mut")
                {
                    var mods = ParseModifiers();
                    var next = _ts.Peek();
                    if (next == null) return null;
                    if (next.Value == "class") return ParseClass(mods);
                    if (next.Value == "function" || next.Value == "func") return ParseFunctionLike(mods);
                    if (TokenDictionaries.Keywords.Contains(next.Value) && (next.Value == "int" || next.Value == "float" || next.Value == "double" || next.Value == "char" || next.Value == "void"))
                    {
                        
                        return ParseDeclarationWithModifiers(mods);
                    }
                    
                }

                switch (t.Value)
                {
                    case "if": return ParseIf();
                    case "while": return ParseWhile();
                    case "for": return ParseFor();
                    case "do": return ParseDoWhile();
                    case "return": return ParseReturn();
                    case "break": return ParseBreak();
                    case "continue": return ParseContinue();
                    case "debugger": return ParseDebugger();
                    case "enum": return ParseEnum();
                    case "switch": return ParseSwitch();
                    case "interface": return ParseInterface();
                    case "try": return ParseTry();
                    case "throw": return ParseThrow();
                    case "class": return ParseClass(null);
                    case "yield": return ParseYield();
                    case "import": return ParseImport();
                    case "package": return ParseImport();
                    case "const":
                    case "init":
                    return ParseInitLike();
                    case "var":
                    case "let":
                    return ParseVarLike();
                    case "function":
                    case "func":
                        return ParseFunctionLike(null);
                    case "using":
                        return ParseImport();
                    case "int":
                          case "long":
                          case "short":
                          case "byte":
                          case "uint":
                          case "ulong":
                          case "ushort":
                          case "sbyte":
                          case "float":
                          case "double":
                          case "decimal":
                          case "char":
                          case "character":
                          case "void":
                          case "string":
                          case "text":
                          case "bool":
                          case "boolean":
                          case "Any":
                          case "object":
                          case "dynamic":
                        return ParseDeclaration();
                }
            }

            if (t.Value == "{") return ParseBlock();

            
            var expr = ParseExpression();
            
            var _p1 = _ts.Peek(); if (_p1 != null && _p1.Value == ";") _ts.Next();
            return new ExprStmt(expr ?? new LiteralExpr("<error>"));
        }

        private Stmt? ParseBlock()
        {
            
            _ts.Match(TokenType.Punctuator, "{");
            var stmts = new List<Stmt>();
            while (true)
            {
                var _p2 = _ts.Peek();
                if (_p2 == null || _p2.Value == "}") break;
                var s = ParseStatement();
                if (s == null) break;
                stmts.Add(s);
            }
            _ts.Match(TokenType.Punctuator, "}");
            var block = new BlockStmt(stmts);
            if (stmts.Count > 0) { block.Line = stmts[0].Line; block.Column = stmts[0].Column; }
            SetEndFromPrevious(block);
            return block;
            
        }

        private Stmt? ParseIf()
        {
            var ifTok = _ts.Next(); 
            if (!_ts.Match(TokenType.Punctuator, "(")) { Error("expected '(' after if", _ts.Peek()); Synchronize(); return null; }
            var cond = ParseExpression();
            if (!_ts.Match(TokenType.Punctuator, ")")) { Error("expected ')' after if condition", _ts.Peek()); Synchronize(); }
            var thenStmt = ParseStatement();
            Stmt? elseStmt = null;
            var _p3 = _ts.Peek();
            if (_p3 != null && _p3.Value == "else")
            {
                _ts.Next();
                elseStmt = ParseStatement();
            }
            var ifnode = new IfStmt(cond, thenStmt, elseStmt);
            if (ifTok != null) { ifnode.Line = ifTok.Line; ifnode.Column = ifTok.Column; }
            SetEndFromPrevious(ifnode);
            return ifnode;
        }

        
        private List<string> ParseModifiers()
        {
            var mods = new List<string>();
            while (true)
            {
                var p = _ts.Peek();
                if (p == null) break;
                switch (p.Value)
                {
                    case "public": case "private": case "protected": case "static": case "abstract": case "final": case "async": case "const": case "mut":
                        mods.Add(p.Value); _ts.Next(); break;
                    default: return mods;
                }
            }
            return mods;
        }

        private Stmt? ParseWhile()
        {
            var whileTok = _ts.Next(); 
            _ts.Match(TokenType.Punctuator, "(");
            var cond = ParseExpression();
            _ts.Match(TokenType.Punctuator, ")");
            var body = ParseStatement();
            var w = new WhileStmt(cond, body);
            if (whileTok != null) { w.Line = whileTok.Line; w.Column = whileTok.Column; }
            SetEndFromPrevious(w);
            return w;
        }

        private Stmt? ParseFor()
        {
            var forTok = _ts.Next(); 
            _ts.Match(TokenType.Punctuator, "(");

            
            Stmt? init = null;
            var _peekInit = _ts.Peek();
            if (_peekInit != null && _peekInit.Value != ";")
            {
                var p = _peekInit;
                if (TokenDictionaries.Keywords.Contains(p.Value) && IsTypeKeyword(p.Value))
                {
                    init = ParseDeclaration();
                }
                else
                {
                    var e = ParseExpression();
                    var _p4 = _ts.Peek(); if (_p4?.Value == ";") _ts.Next();
                    init = new ExprStmt(e);
                }
            }
            else
            {
                
                if (_ts.Peek()?.Value == ";") _ts.Next();
            }

            
            Expr? cond = null;
            var _peekCond = _ts.Peek();
            if (_peekCond != null && _peekCond.Value != ";")
            {
                cond = ParseExpression();
            }
            _ts.Match(TokenType.Punctuator, ";");

            
            Expr? iter = null;
            var _peekIter = _ts.Peek();
            if (_peekIter != null && _peekIter.Value != ")")
            {
                iter = ParseExpression();
            }
            _ts.Match(TokenType.Punctuator, ")");

            var body = ParseStatement();
            var f = new ForStmt(init, cond, iter, body);
            if (forTok != null) { f.Line = forTok.Line; f.Column = forTok.Column; }
            SetEndFromPrevious(f);
            return f;
        }

        private Stmt? ParseDoWhile()
        {
            var doTok = _ts.Next(); 
            var body = ParseStatement();
            var _p5 = _ts.Peek();
            if (_p5 != null && _p5.Value == "while")
            {
                _ts.Next();
                _ts.Match(TokenType.Punctuator, "(");
                var cond = ParseExpression();
                _ts.Match(TokenType.Punctuator, ")");
                var _p6 = _ts.Peek(); if (_p6 != null && _p6.Value == ";") _ts.Next();
                var dw = new DoWhileStmt(body, cond);
                if (doTok != null) { dw.Line = doTok.Line; dw.Column = doTok.Column; }
                SetEndFromPrevious(dw);
                return dw;
            }
            return body;
        }

        private bool IsTypeKeyword(string v) => TokenDictionaries.Keywords.Contains(v) && TypeKeywords.Contains(v);
        private static bool IsIdentifierLike(Token? token)
        {
            return token != null && (token.Type == TokenType.Identifier || token.Type == TokenType.Keyword);
        }

        private void Error(string message, Token? token)
        {
            
            Console.ForegroundColor = ConsoleColor.Red;
            if (token == null)
                Console.WriteLine($"Error: {message} (at end of input)");
            else
                Console.WriteLine($"Error: {message} at {token.Line}:{token.Column} -> '{token.Value}'");

            if (_source != null && token != null && token.Line > 0)
            {
                var lines = _source.Split(new[] { '\n' });
                int idx = Math.Max(0, token.Line - 1);
                if (idx < lines.Length)
                {
                    var srcLine = lines[idx].Replace("\r", "");
                    Console.WriteLine(srcLine);
                    int caretPos = Math.Max(0, token.Column - 1);
                    if (caretPos > srcLine.Length) caretPos = srcLine.Length;
                    Console.WriteLine(new string(' ', caretPos) + "^");
                }
            }

            Console.ResetColor();
            throw new ParseException(message, token?.Line ?? 0, token?.Column ?? 0, token?.Value, token?.EndLine ?? 0, token?.EndColumn ?? 0);
        }

        private void Synchronize()
        {
            
            var syncKeywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "int","float","double","char","void","if","for","while","do","return","else"
            };

            while (!_ts.IsAtEnd())
            {
                var t = _ts.Next();
                if (t == null) break;
                if (t.Value == ";" || t.Value == "}") break;
                if (t.Type == TokenType.Keyword && syncKeywords.Contains(t.Value))
                {
                    
                    
                    break;
                }
            }
        }

        private Stmt? ParseReturn()
        {
            var retTok = _ts.Next(); 
            var expr = ParseExpression();
            var _p7 = _ts.Peek(); if (_p7 != null && _p7.Value == ";") _ts.Next();
            var rs = new ReturnStmt(expr ?? new LiteralExpr("<null>"));
            if (retTok != null) { rs.Line = retTok.Line; rs.Column = retTok.Column; rs.EndLine = retTok.EndLine; rs.EndColumn = retTok.EndColumn; }
            SetEndFromPrevious(rs);
            return rs;
        }

        private Stmt? ParseYield()
        {
            var yTok = _ts.Next();
            Expr? expr = null;
            if (_ts.Peek() != null && _ts.Peek()?.Value != ";") expr = ParseExpression();
            var _p = _ts.Peek(); if (_p != null && _p.Value == ";") _ts.Next();
            var s = new OtherStmt("yield", "");
            if (yTok != null) { s.Line = yTok.Line; s.Column = yTok.Column; }
            SetEndFromPrevious(s);
            return s;
        }

        private Stmt? ParseBreak()
        {
            var t = _ts.Next();
            var s = new OtherStmt("break", "");
            if (t != null) { s.Line = t.Line; s.Column = t.Column; }
            var _p = _ts.Peek(); if (_p != null && _p.Value == ";") _ts.Next();
            SetEndFromPrevious(s);
            return s;
        }

        private Stmt? ParseContinue()
        {
            var t = _ts.Next();
            var s = new OtherStmt("continue", "");
            if (t != null) { s.Line = t.Line; s.Column = t.Column; }
            var _p = _ts.Peek(); if (_p != null && _p.Value == ";") _ts.Next();
            SetEndFromPrevious(s);
            return s;
        }

        private Stmt? ParseDebugger()
        {
            var t = _ts.Next();
            var s = new OtherStmt("debugger", "");
            if (t != null) { s.Line = t.Line; s.Column = t.Column; }
            var _p = _ts.Peek(); if (_p != null && _p.Value == ";") _ts.Next();
            SetEndFromPrevious(s);
            return s;
        }

        private Stmt? ParseEnum()
        {
            var enumTok = _ts.Next();
            var nameTok = _ts.Peek();
            if (nameTok == null || nameTok.Type != TokenType.Identifier)
            {
                Error("expected enum name", nameTok);
                Synchronize();
                return null;
            }
            _ts.Next();

            if (!_ts.Match(TokenType.Punctuator, "{"))
            {
                Error("expected '{' to start enum body", _ts.Peek());
                Synchronize();
                return null;
            }

            var members = new List<string>();
            while (!_ts.IsAtEnd())
            {
                var p = _ts.Peek();
                if (p == null) break;
                if (p.Value == "}")
                {
                    _ts.Next();
                    break;
                }
                if (p.Type == TokenType.Identifier)
                {
                    members.Add(p.Value);
                    _ts.Next();
                }
                var comma = _ts.Peek();
                if (comma != null && comma.Value == ",") _ts.Next();
            }

            var en = new EnumDecl(nameTok.Value, members);
            if (enumTok != null) { en.Line = enumTok.Line; en.Column = enumTok.Column; }
            SetEndFromPrevious(en);
            return en;
        }

        private Stmt? ParseInterface()
        {
            var ifaceTok = _ts.Next();
            var nameTok = _ts.Peek();
            if (nameTok == null || nameTok.Type != TokenType.Identifier)
            {
                Error("expected interface name", nameTok);
                Synchronize();
                return null;
            }
            _ts.Next();

            if (!_ts.Match(TokenType.Punctuator, "{"))
            {
                Error("expected '{' to start interface body", _ts.Peek());
                Synchronize();
                return null;
            }

            var members = new List<string>();
            while (!_ts.IsAtEnd())
            {
                var p = _ts.Peek();
                if (p == null) break;
                if (p.Value == "}")
                {
                    _ts.Next();
                    break;
                }
                if (p.Type == TokenType.Identifier)
                {
                    members.Add(p.Value);
                    _ts.Next();
                    if (_ts.Peek()?.Value == ";") _ts.Next();
                    continue;
                }
                _ts.Next();
            }

            var iface = new InterfaceDecl(nameTok.Value, members);
            if (ifaceTok != null) { iface.Line = ifaceTok.Line; iface.Column = ifaceTok.Column; }
            SetEndFromPrevious(iface);
            return iface;
        }

        private Stmt? ParseSwitch()
        {
            var tk = _ts.Next();
            
            if (!_ts.Match(TokenType.Punctuator, "(")) { Error("expected '(' after switch", _ts.Peek()); Synchronize(); return null; }
            var expr = ParseExpression();
            if (!_ts.Match(TokenType.Punctuator, ")")) { Error("expected ')' after switch expression", _ts.Peek()); Synchronize(); }

            if (!_ts.Match(TokenType.Punctuator, "{")) { Error("expected '{' to start switch body", _ts.Peek()); Synchronize(); return null; }

            var cases = new List<Stmt>();
            while (!_ts.IsAtEnd())
            {
                var p = _ts.Peek();
                if (p == null) break;
                if (p.Value == "}") { _ts.Next(); break; }
                if (p.Value == "case")
                {
                    _ts.Next();
                    
                    bool isBinding = false;
                    string? bindingName = null;
                    List<string>? bindingNames = null;
                    Expr? whereExpr = null;
                    Expr? caseExpr = null;
                    var next = _ts.Peek();
                    if (next != null && (next.Value == "let" || next.Value == "var"))
                    {
                        isBinding = true; _ts.Next();
                        
                        if (_ts.Peek()?.Value == "(")
                        {
                            _ts.Next();
                            bindingNames = new List<string>();
                            while (_ts.Peek() != null && _ts.Peek()?.Value != ")")
                            {
                                var id = _ts.Peek();
                                if (id != null && id.Type == TokenType.Identifier) { bindingNames.Add(id.Value); _ts.Next(); }
                                if (_ts.Peek() != null && _ts.Peek()?.Value == ",") _ts.Next();
                            }
                            _ts.Match(TokenType.Punctuator, ")");
                        }
                        else
                        {
                            var id = _ts.Peek(); if (id != null && id.Type == TokenType.Identifier) { bindingName = id.Value; _ts.Next(); }
                        }
                        if (_ts.Peek()?.Value == "where") { _ts.Next(); whereExpr = ParseExpression(); }
                        _ts.Match(TokenType.Punctuator, ":");
                    }
                    else
                    {
                        caseExpr = ParseExpression();
                        if (_ts.Peek()?.Value == "where") { _ts.Next(); whereExpr = ParseExpression(); }
                        _ts.Match(TokenType.Punctuator, ":");
                    }
                    var body = new List<Stmt>();
                    while (!_ts.IsAtEnd())
                    {
                        var q = _ts.Peek();
                        if (q == null) break;
                        if (q.Value == "case" || q.Value == "default" || q.Value == "}") break;
                        var st = ParseStatement();
                        if (st == null) break;
                        body.Add(st);
                    }
                    var cs = new CaseStmt(caseExpr, body, isBinding, bindingName, bindingNames, whereExpr);
                    if (p != null) { cs.Line = p.Line; cs.Column = p.Column; }
                    SetEndFromPrevious(cs);
                    cases.Add(cs);
                    continue;
                }
                if (p.Value == "default")
                {
                    _ts.Next();
                    _ts.Match(TokenType.Punctuator, ":");
                    var body = new List<Stmt>();
                    while (!_ts.IsAtEnd())
                    {
                        var q = _ts.Peek();
                        if (q == null) break;
                        if (q.Value == "case" || q.Value == "default" || q.Value == "}") break;
                        var st = ParseStatement();
                        if (st == null) break;
                        body.Add(st);
                    }
                    var cs = new CaseStmt(null, body);
                    if (p != null) { cs.Line = p.Line; cs.Column = p.Column; }
                    SetEndFromPrevious(cs);
                    cases.Add(cs);
                    continue;
                }
                
                _ts.Next();
            }

            var s = new SwitchStmt(expr, cases);
            if (tk != null) { s.Line = tk.Line; s.Column = tk.Column; }
            SetEndFromPrevious(s);
            return s;
        }

        private Stmt? ParseTry()
        {
            var tk = _ts.Next();
            
            Stmt? tryBody = null;
            if (_ts.Peek()?.Value == "{") tryBody = ParseBlock();

            var catches = new List<CatchClause>();
            Stmt? finallyBody = null;

            while (_ts.Peek() != null && (_ts.Peek()?.Value == "catch" || _ts.Peek()?.Value == "finally"))
            {
                var k = _ts.Next();
                if (k == null) break;
                if (k.Value == "catch")
                {
                    string? name = null;
                    if (_ts.Peek()?.Value == "(")
                    {
                        _ts.Next();
                        var id = _ts.Peek();
                        if (id != null && id.Type == TokenType.Identifier) { name = id.Value; _ts.Next(); }
                        _ts.Match(TokenType.Punctuator, ")");
                    }
                    Stmt? body = null;
                    if (_ts.Peek()?.Value == "{") body = ParseBlock();
                    catches.Add(new CatchClause(name, body));
                    continue;
                }
                if (k.Value == "finally")
                {
                    if (_ts.Peek()?.Value == "{") finallyBody = ParseBlock();
                }
            }

            var s = new TryStmt(tryBody, catches, finallyBody);
            if (tk != null) { s.Line = tk.Line; s.Column = tk.Column; }
            SetEndFromPrevious(s);
            return s;
        }

        private Stmt? ParseThrow()
        {
            var tk = _ts.Next();

            var expr = ParseExpression();
            var _p = _ts.Peek(); if (_p != null && _p.Value == ";") _ts.Next();
            var s = new ThrowStmt(expr);
            if (tk != null) { s.Line = tk.Line; s.Column = tk.Column; }
            SetEndFromPrevious(s);
            return s;
        }

        private Stmt? ParseClass(List<string>? modifiers)
        {
            var tk = _ts.Next(); 
            var nameTok = _ts.Peek();
            string name = "";
            if (nameTok != null && nameTok.Type == TokenType.Identifier) { name = nameTok.Value; _ts.Next(); }
            string? baseName = null;
            var interfaces = new List<string>();

            var look = _ts.Peek();
            if (look != null && look.Value == "extends")
            {
                _ts.Next();
                var b = _ts.Peek();
                if (b != null && b.Type == TokenType.Identifier) { baseName = b.Value; _ts.Next(); }
            }
            look = _ts.Peek();
            if (look != null && look.Value == "implements")
            {
                _ts.Next();
                while (_ts.Peek() != null && _ts.Peek()?.Value != "{")
                {
                    var iface = _ts.Peek();
                    if (iface != null && iface.Type == TokenType.Identifier) { interfaces.Add(iface.Value); _ts.Next(); }
                    var comma = _ts.Peek(); if (comma != null && comma.Value == ",") _ts.Next();
                    else break;
                }
            }

            while (_ts.Peek() != null && _ts.Peek()?.Value != "{") _ts.Next();
            var members = new List<Stmt>();
            if (_ts.Peek()?.Value == "{")
            {
                _ts.Next(); int depth = 1;
                while (!_ts.IsAtEnd() && depth > 0)
                {
                    var p = _ts.Peek();
                    if (p == null) break;
                    if (p.Value == "}") { _ts.Next(); depth--; break; }
                    var mem = ParseStatement();
                    if (mem != null) members.Add(mem);
                    else break;
                }
            }
            var s = new ClassDecl(modifiers, name, members, baseName, interfaces);
            if (tk != null) { s.Line = tk.Line; s.Column = tk.Column; }
            SetEndFromPrevious(s);
            return s;
        }

        private Stmt? ParseDeclarationWithModifiers(List<string> mods)
        {
            
            var typeTok = _ts.Next();
            var idTok = _ts.Peek();
            if (IsIdentifierLike(idTok))
            {
                _ts.Next();
                var _la = _ts.Peek();
                if (_la != null && _la.Value == "(")
                {
                    _ts.Next(); 
                    var parameters = new List<Param>();
                    while (true)
                    {
                        var _pk = _ts.Peek(); if (_pk == null || _pk.Value == ")") break;
                        var pTypeTok = _ts.Next();
                        if (pTypeTok == null || pTypeTok.Type != TokenType.Keyword)
                        {
                            Error("expected parameter type", pTypeTok);
                            Synchronize();
                            break;
                        }
                        var pNameTok = _ts.Next();
                        if (!IsIdentifierLike(pNameTok))
                        {
                            Error("expected parameter name", pNameTok);
                            Synchronize();
                            break;
                        }
                        parameters.Add(new Param(pTypeTok!.Value, pNameTok!.Value, pNameTok.Line, pNameTok.Column));
                        var _pcomma = _ts.Peek(); if (_pcomma != null && _pcomma.Value == ",") _ts.Next();
                    }
                    _ts.Match(TokenType.Punctuator, ")");

                    Stmt? body = null;
                    var nextTok = _ts.Peek();
                    if (nextTok != null && nextTok.Value == "{")
                    {
                        body = ParseBlock();
                    }
                    else
                    {
                        Error("expected function body", nextTok);
                    }

                    var func = new FunctionDecl(mods, typeTok?.Value ?? "<unknown>", idTok.Value, parameters, body, idTok.Line, idTok.Column);
                    SetEndFromPrevious(func);
                    return func;
                }

                Expr? init = null;
                var _peq = _ts.Peek(); if (_peq != null && _peq.Value == "=")
                {
                    _ts.Next();
                    init = ParseExpression();
                }
                else
                {
                    var peek = _ts.Peek();
                    if (peek != null && (peek.Type == TokenType.Literal || (peek.Value != ";" && peek.Value != "[" && peek.Value != ")" && peek.Type != TokenType.Punctuator)))
                    {
                        Error("expected '=' or ';' after declaration", peek);
                        Synchronize();
                        return null;
                    }
                }
                int? arraySize = null;
                if (_ts.Peek()?.Value == "[")
                {
                    _ts.Next();
                    var sizeTok = _ts.Peek();
                    if (sizeTok != null && sizeTok.Type == TokenType.Literal && int.TryParse(sizeTok.Value, out var sz)) { arraySize = sz; _ts.Next(); }
                    _ts.Match(TokenType.Punctuator, "]");
                }
                var _psemi = _ts.Peek(); if (_psemi != null && _psemi.Value == ";") _ts.Next();
                var vdecl = new VarDecl(typeTok?.Value ?? "<unknown>", idTok.Value, init, false, mods, arraySize);
                vdecl.Line = idTok.Line; vdecl.Column = idTok.Column; vdecl.EndLine = idTok.EndLine; vdecl.EndColumn = idTok.EndColumn;
                SetEndFromPrevious(vdecl);
                return vdecl;
            }
            
            var e = ParseExpression();
            var _p8 = _ts.Peek(); if (_p8 != null && _p8.Value == ";") _ts.Next();
            return new ExprStmt(e ?? new LiteralExpr("<error>"));
        }

        private Stmt? ParseImport()
        {
            var tk = _ts.Next();
            var content = "";
            while (_ts.Peek() != null && _ts.Peek()?.Value != ";")
            {
                var p = _ts.Next(); if (p == null) break; content += p.Value + " ";
            }
            if (_ts.Peek()?.Value == ";") _ts.Next();
            var s = new ImportDecl(content.Trim());
            if (tk != null) { s.Line = tk.Line; s.Column = tk.Column; }
            SetEndFromPrevious(s);
            return s;
        }

        private Stmt? ParseVarLike()
        {
            var tk = _ts.Next(); 
            bool isConst = string.Equals(tk?.Value, "const", StringComparison.OrdinalIgnoreCase) || string.Equals(tk?.Value, "cost", StringComparison.OrdinalIgnoreCase);

            var idTok = _ts.Peek();
            if (IsIdentifierLike(idTok))
            {
                var possibleFuncParen = _ts.Peek(1);
                if (!isConst && possibleFuncParen != null && possibleFuncParen.Value == "(")
                {
                    _ts.Next(); 
                    _ts.Next(); 

                    var parameters = new List<Param>();
                    while (true)
                    {
                        var _pk = _ts.Peek(); if (_pk == null || _pk.Value == ")") break;
                        var pTypeName = ReadTypeName();
                        var pNameTok = _ts.Next();
                        if (!IsIdentifierLike(pNameTok))
                        {
                            Error("expected parameter name", pNameTok);
                            Synchronize();
                            break;
                        }
                        parameters.Add(new Param(pTypeName, pNameTok.Value, pNameTok.Line, pNameTok.Column));
                        var _pcomma = _ts.Peek(); if (_pcomma != null && _pcomma.Value == ",") _ts.Next();
                    }
                    _ts.Match(TokenType.Punctuator, ")");

                    Stmt? body = null;
                    var nextTok = _ts.Peek();
                    if (nextTok != null && nextTok.Value == "{")
                    {
                        body = ParseBlock();
                    }
                    else
                    {
                        Error("expected function body", nextTok);
                    }

                    var func = new FunctionDecl(null, "var", idTok.Value, parameters, body, idTok.Line, idTok.Column);
                    SetEndFromPrevious(func);
                    return func;
                }

                _ts.Next(); 
            }
            int? arraySize = null;
            if (_ts.Peek()?.Value == "[")
            {
                _ts.Next();
                var sizeTok = _ts.Peek();
                if (sizeTok != null && sizeTok.Type == TokenType.Literal && int.TryParse(sizeTok.Value, out var sz)) { arraySize = sz; _ts.Next(); }
                _ts.Match(TokenType.Punctuator, "]");
            }

            Expr? init = null;
            if (_ts.Peek()?.Value == "=") { _ts.Next(); init = ParseExpression(); }
            else
            {
                var peek = _ts.Peek();
                if (peek != null && (peek.Type == TokenType.Literal || (peek.Value != ";" && peek.Value != ")" && peek.Type != TokenType.Punctuator)))
                {
                    Error("expected '=' or ';' after declaration", peek);
                    Synchronize();
                    return null;
                }
            }
            if (_ts.Peek()?.Value == ";") _ts.Next();

            if (idTok == null) return null;
            var decl = new VarDecl("var", idTok.Value, init, isConst, null, arraySize);
            decl.Line = idTok.Line; decl.Column = idTok.Column; decl.EndLine = idTok.EndLine; decl.EndColumn = idTok.EndColumn;
            SetEndFromPrevious(decl);
            if (isConst && init == null) Error("const requires initializer", idTok);
            return decl;
        }
        private Stmt? ParseInitLike()
        {
            
            var tk = _ts.Next(); 
            bool isConst = string.Equals(tk?.Value, "init:", StringComparison.OrdinalIgnoreCase);
                        
            if (_ts.Peek != null && _ts.Peek().Value == "\n") _ts.Next();
            Expr? init = null;
            var _ = _ts.Peek();
            while(_.Value == "\t"){
                var idTok = _ts.Peek(); if (idTok != null && idTok.Type == TokenType.Identifier) _ts.Next();
                _ = idTok;
                if (_ts.Peek()?.Value == "::") { _ts.Next(); }
                if (_ts.Peek()?.Value == "int" || _ts.Peek()?.Value == "string" ||
                    _ts.Peek()?.Value == "float" || _ts.Peek()?.Value == "char" ||
                    _ts.Peek()?.Value == "double") _ts.Next();
                if (_ts.Peek()?.Value == "=") { _ts.Next(); init = ParseExpression(); }
                else
                {
                    var peek = _ts.Peek();
                    if (peek != null && (peek.Type == TokenType.Literal || (peek.Value != "," && peek.Value != ")" && peek.Type != TokenType.Punctuator)))
                    {
                        Error("expected '=' or ',' after declaration", peek);
                        Synchronize();
                        return null;
                    }
                }
                if (_ts.Peek()?.Value == ",") {
                    _ts.Next(); }
                else { break; }
            }
            
            if (_ == null) return null;
            var decl = new VarDecl("var", _.Value, init, isConst, null);
            decl.Line = _.Line; decl.Column = _.Column; decl.EndLine = _.EndLine; decl.EndColumn = _.EndColumn;
            SetEndFromPrevious(decl);
            if (isConst && init == null) Error("const requires initializer", _);
            return decl;
        }
        private Stmt? ParseFunctionLike(List<string>? modifiers)
        {
            var tk = _ts.Next(); 
            var nameTok = _ts.Peek(); if (nameTok != null && nameTok.Type == TokenType.Identifier) _ts.Next();
            var parameters = new List<Param>();
            
            if (_ts.Peek()?.Value == "(") {
                _ts.Next();
                while (true)
                {
                    var _pk = _ts.Peek(); if (_pk == null || _pk.Value == ")") break;
                    var pTypeTok = _ts.Next();
                    if (pTypeTok == null) break;
                    var pNameTok = _ts.Next();
                    if (pNameTok == null) break;
                    parameters.Add(new Param(pTypeTok.Value, pNameTok.Value, pNameTok.Line, pNameTok.Column));
                    var _pcomma = _ts.Peek(); if (_pcomma != null && _pcomma.Value == ",") _ts.Next();
                }
                _ts.Match(TokenType.Punctuator, ")");
            }
            
            Stmt? body = null;
            if (_ts.Peek()?.Value == "{") body = ParseBlock();
            var retType = "void";
            var name = nameTok?.Value ?? "<anon>";
            var func = new FunctionDecl(modifiers, retType, name, parameters, body, nameTok?.Line ?? 0, nameTok?.Column ?? 0);
            SetEndFromPrevious(func);
            return func;
        }

        private Stmt? ParseDeclaration()
        {
            
            var typeName = ReadTypeName();
            var idTok = _ts.Peek();
            if (IsIdentifierLike(idTok))
            {
                _ts.Next();
                
                var _la = _ts.Peek();
                if (_la != null && _la.Value == "(")
                {
                    
                    _ts.Next(); 
                    var parameters = new List<Param>();
                    while (true)
                    {
                        var _pk = _ts.Peek(); if (_pk == null || _pk.Value == ")") break;
                        var pTypeName = ReadTypeName();
                        var pNameTok = _ts.Next();
                        if (!IsIdentifierLike(pNameTok))
                        {
                            Error("expected parameter name", pNameTok);
                            Synchronize();
                            break;
                        }
                        parameters.Add(new Param(pTypeName, pNameTok!.Value, pNameTok.Line, pNameTok.Column));
                        var _pcomma = _ts.Peek(); if (_pcomma != null && _pcomma.Value == ",") _ts.Next();
                    }
                    _ts.Match(TokenType.Punctuator, ")");

                    
                    Stmt? body = null;
                    var nextTok = _ts.Peek();
                    if (nextTok != null && nextTok.Value == "{")
                    {
                        body = ParseBlock();
                    }
                    else
                    {
                        Error("expected function body", nextTok);
                    }

                        var func = new FunctionDecl(null, typeName, idTok.Value, parameters, body, idTok.Line, idTok.Column);
                        SetEndFromPrevious(func);
                        return func;
                }

                Expr? init = null;
                var _peq = _ts.Peek(); if (_peq != null && _peq.Value == "=")
                {
                    _ts.Next();
                    init = ParseExpression();
                }
                int? arraySize = null;
                if (_ts.Peek()?.Value == "[")
                {
                    _ts.Next();
                    var sizeTok = _ts.Peek();
                    if (sizeTok != null && sizeTok.Type == TokenType.Literal && int.TryParse(sizeTok.Value, out var sz)) { arraySize = sz; _ts.Next(); }
                    _ts.Match(TokenType.Punctuator, "]");
                }
                var _psemi = _ts.Peek(); if (_psemi != null && _psemi.Value == ";") _ts.Next();
                var vdecl = new VarDecl(typeName, idTok.Value, init, false, null, arraySize);
                vdecl.Line = idTok.Line; vdecl.Column = idTok.Column; vdecl.EndLine = idTok.EndLine; vdecl.EndColumn = idTok.EndColumn;
                SetEndFromPrevious(vdecl);
                return vdecl;
            }
            
            var e = ParseExpression();
            var _p8 = _ts.Peek(); if (_p8 != null && _p8.Value == ";") _ts.Next();
            return new ExprStmt(e ?? new LiteralExpr("<error>"));
        }

        
        private Expr? ParseExpression(int minPrec = 0)
        {
            var left = ParseUnary();
            while (true)
            {
                var op = _ts.Peek();
                if (op == null) break;
                int prec = GetPrecedence(op.Value);
                
                if (prec == 0 || prec < minPrec) break;

                
                bool rightAssoc = op.Value == "=";
                _ts.Next(); 
                int nextMin = rightAssoc ? prec : prec + 1;
                var right = ParseExpression(nextMin);
                var bin = new BinaryExpr(op.Value, left ?? new LiteralExpr("<err>"), right ?? new LiteralExpr("<err>"));
                bin.Line = op.Line; bin.Column = op.Column;
                bin.EndLine = op.EndLine; bin.EndColumn = op.EndColumn;
                left = bin;
            }
            return left;
        }

        private Expr? ParseUnary()
        {
            var t = _ts.Peek();
            if (t != null && (t.Value == "-" || t.Value == "!"))
            {
                _ts.Next();
                var operand = ParseUnary();
                var u = new UnaryExpr(t.Value, operand ?? new LiteralExpr("<err>"));
                u.Line = t.Line; u.Column = t.Column;
                u.EndLine = t.EndLine; u.EndColumn = t.EndColumn;
                SetEndFromPrevious(u);
                return u;
            }
            if (t != null && t.Type == TokenType.Keyword && t.Value == "await")
            {
                _ts.Next();
                var operand = ParseUnary();
                var u = new UnaryExpr("await", operand ?? new LiteralExpr("<err>"));
                u.Line = t.Line; u.Column = t.Column;
                u.EndLine = t.EndLine; u.EndColumn = t.EndColumn;
                SetEndFromPrevious(u);
                return u;
            }
            return ParsePrimary();
        }

        private Expr? ParsePrimary()
        {
            var t = _ts.Peek();
            if (t == null) return new LiteralExpr("<eof>");

            if (t.Value == "(")
            {
                _ts.Next();
                var e = ParseExpression();
                _ts.Match(TokenType.Punctuator, ")");
                return ParsePostfix(e);
            }

            if (t.Type == TokenType.Literal)
            {
                _ts.Next();
                var lit = new LiteralExpr(t.Value);
                lit.Line = t.Line; lit.Column = t.Column;
                lit.EndLine = t.EndLine; lit.EndColumn = t.EndColumn;
                SetEndFromPrevious(lit);
                return ParsePostfix(lit);
            }

            if (t.Type == TokenType.Keyword && string.Equals(t.Value, "endl", StringComparison.OrdinalIgnoreCase))
            {
                _ts.Next();
                var lit = new LiteralExpr("\"\\n\"");
                lit.Line = t.Line; lit.Column = t.Column;
                lit.EndLine = t.EndLine; lit.EndColumn = t.EndColumn;
                SetEndFromPrevious(lit);
                return ParsePostfix(lit);
            }

            if (t.Type == TokenType.Keyword && string.Equals(t.Value, "new", StringComparison.OrdinalIgnoreCase))
            {
                _ts.Next();
                var nameTok = _ts.Peek();
                if (nameTok != null && nameTok.Type == TokenType.Identifier)
                {
                    _ts.Next();
                    _ts.Match(TokenType.Punctuator, "(");
                    _ts.Match(TokenType.Punctuator, ")");
                    var ne = new NewExpr(nameTok.Value);
                    ne.Line = t.Line; ne.Column = t.Column;
                    ne.EndLine = t.EndLine; ne.EndColumn = t.EndColumn;
                    SetEndFromPrevious(ne);
                    return ParsePostfix(ne);
                }
                Error("expected type name after new", nameTok);
                return null;
            }

            if (t.Type == TokenType.Identifier || t.Type == TokenType.Keyword)
            {
                var id = t.Value;
                _ts.Next();
                var ident = new IdentifierExpr(id);
                ident.Line = t.Line; ident.Column = t.Column;
                ident.EndLine = t.EndLine; ident.EndColumn = t.EndColumn;
                SetEndFromPrevious(ident);
                return ParsePostfix(ident);
            }

            
            _ts.Next();
            var fallback = new LiteralExpr(t.Value);
            fallback.Line = t.Line; fallback.Column = t.Column; fallback.EndLine = t.EndLine; fallback.EndColumn = t.EndColumn;
            SetEndFromPrevious(fallback);
            return ParsePostfix(fallback);
        }

        private Expr? ParsePostfix(Expr? expr)
        {
            if (expr == null) return null;
            while (true)
            {
                var p = _ts.Peek();
                if (p == null) break;
                if (p.Value == ".")
                {
                    _ts.Next();
                    var id = _ts.Peek();
                    if (id != null && (id.Type == TokenType.Identifier || id.Type == TokenType.Keyword))
                    {
                        _ts.Next();
                        expr = new MemberAccessExpr(expr, id.Value);
                    }
                    else
                    {
                        Error("expected member name after '.'", id);
                        break;
                    }
                    continue;
                }
                if (p.Value == "(")
                {
                    _ts.Next();
                    var args = new List<Expr>();
                    while (true)
                    {
                        var _argPeek = _ts.Peek(); if (_argPeek == null || _argPeek.Value == ")") break;
                        args.Add(ParseExpression() ?? new LiteralExpr("<err>"));
                        var _commaPeek = _ts.Peek(); if (_commaPeek != null && _commaPeek.Value == ",") _ts.Next();
                    }
                    _ts.Match(TokenType.Punctuator, ")");
                    if (expr is IdentifierExpr idExpr)
                    {
                        expr = new CallExpr(idExpr.Name, args, null);
                    }
                    else if (expr is MemberAccessExpr ma)
                    {
                        expr = new CallExpr(ma.Member, args, ma.Target);
                    }
                    else
                    {
                        expr = new CallExpr("<call>", args, expr);
                    }
                    continue;
                }
                if (p.Value == "[")
                {
                    _ts.Next();
                    var idxExpr = ParseExpression();
                    _ts.Match(TokenType.Punctuator, "]");
                    expr = new IndexExpr(expr, idxExpr ?? new LiteralExpr("<err>"));
                    continue;
                }
                break;
            }
            return expr;
        }

        private int GetPrecedence(string op)
        {
            
            return op switch
            {
                "=" => 1,
                "||" => 2,
                "&&" => 3,
                "==" or "!=" => 4,
                "<" or ">" or "<=" or ">=" => 5,
                "<<" or ">>" => 6,
                "+" or "-" => 7,
                "*" or "/" or "%" => 8,
                _ => 0
            };
        }

        
        public Parser(TokenStream ts, string? source = null)
        {
            _ts = ts;
            _source = source;
        }

        
        public ProgramNode ParseProgram()
        {
            var stmts = new List<Stmt>();
            while (!_ts.IsAtEnd())
            {
                var s = ParseStatement();
                if (s == null) break;
                stmts.Add(s);
            }
            var prog = new ProgramNode(stmts);
            if (stmts.Count > 0) { prog.Line = stmts[0].Line; prog.Column = stmts[0].Column; }
            SetEndFromPrevious(prog);
            return prog;
        }

        
        private string ReadTypeName()
        {
            var typeTok = _ts.Peek();
            if (typeTok == null) return "<unknown>";
            string typeName = typeTok.Value;
            _ts.Next();
            
            if (_ts.Peek()?.Value == "?")
            {
                _ts.Next();
                typeName += "?";
            }
            return typeName;
        }

        public static string ParseTokensToJson(List<Token> tokens)
        {
            var ts = new TokenStream(tokens);
            var parser = new Parser(ts);
            var prog = parser.ParseProgram();
            var opts = new JsonSerializerOptions { WriteIndented = true };
            return JsonSerializer.Serialize(prog, opts);
        }

        public static void ParseTokens(List<Token> tokens, string? outPath = null)
        {
            var json = ParseTokensToJson(tokens);
            if (!string.IsNullOrEmpty(outPath)) File.WriteAllText(outPath, json);
            else Console.WriteLine(json);
        }

        public static ProgramNode? ParseProgramFromTokens(List<Token> tokens, string? source = null)
        {
            var ts = new TokenStream(tokens);
            var parser = new Parser(ts, source);
            return parser.ParseProgram();
        }
    }

    
}
