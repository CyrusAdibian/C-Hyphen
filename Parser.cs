using System;
using System.Collections.Generic;
using System.Text.Json;
using System.IO;

namespace C_Hyphen
{
    // Advanced parser: builds a small AST and prints it.
    public class Parser
    {
        private readonly TokenStream _ts;
        private static readonly HashSet<string> TypeKeywords = TokenDictionaries.Keywords;
        
        // Helper: set node end range from most recently consumed token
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
        
        // Helper: try to consume expected token, otherwise report error and return null
        private Token? Expect(TokenType type, string? value = null, string? message = null)
        {
            var p = _ts.Peek();
            if (p != null && p.Type == type && (value == null || p.Value == value))
            {
                return _ts.Next();
            }
            // didn't match: report error and return null
            Error(message ?? $"expected {(value ?? type.ToString())}", p);
            return null;
        }

        private Stmt? ParseStatement()
        {
            var t = _ts.Peek();
            if (t == null) return null;

            if (TokenDictionaries.Keywords.Contains(t.Value))
            {
                switch (t.Value)
                {
                    case "if": return ParseIf();
                    case "while": return ParseWhile();
                    case "for": return ParseFor();
                    case "do": return ParseDoWhile();
                    case "return": return ParseReturn();
                    case "int":
                    case "float":
                    case "double":
                    case "char":
                    case "void":
                        return ParseDeclaration();
                }
            }

            if (t.Value == "{") return ParseBlock();

            // expression statement or function call
            var expr = ParseExpression();
            // optional trailing semicolon
            var _p1 = _ts.Peek(); if (_p1 != null && _p1.Value == ";") _ts.Next();
            return new ExprStmt(expr ?? new LiteralExpr("<error>"));
        }

        private Stmt? ParseBlock()
        {
            // consume '{'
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
            var ifTok = _ts.Next(); // consume 'if'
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

        private Stmt? ParseWhile()
        {
            var whileTok = _ts.Next(); // consume 'while'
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
            var forTok = _ts.Next(); // consume 'for'
            _ts.Match(TokenType.Punctuator, "(");

            // init: declaration or expression or empty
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
                // consume ';'
                if (_ts.Peek()?.Value == ";") _ts.Next();
            }

            // condition
            Expr? cond = null;
            var _peekCond = _ts.Peek();
            if (_peekCond != null && _peekCond.Value != ";")
            {
                cond = ParseExpression();
            }
            _ts.Match(TokenType.Punctuator, ";");

            // iterator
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
            var doTok = _ts.Next(); // consume 'do'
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

        private void Error(string message, Token? token)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            if (token == null)
                Console.WriteLine($"Error: {message} (at end of input)");
            else
                Console.WriteLine($"Error: {message} at {token.Line}:{token.Column} -> '{token.Value}'");
            Console.ResetColor();
        }

        private void Synchronize()
        {
            // simple sync: advance until semicolon or closing brace or end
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
                    // step back one so caller can reprocess this token
                    // our TokenStream doesn't support rewind, so approximate by stopping here
                    break;
                }
            }
        }

        private Stmt? ParseReturn()
        {
            var retTok = _ts.Next(); // consume 'return'
            var expr = ParseExpression();
            var _p7 = _ts.Peek(); if (_p7 != null && _p7.Value == ";") _ts.Next();
            var rs = new ReturnStmt(expr ?? new LiteralExpr("<null>"));
            if (retTok != null) { rs.Line = retTok.Line; rs.Column = retTok.Column; rs.EndLine = retTok.EndLine; rs.EndColumn = retTok.EndColumn; }
            SetEndFromPrevious(rs);
            return rs;
        }

        private Stmt? ParseDeclaration()
        {
            // simple variable declaration: 'type ident [= expr] ;'
            var typeTok = _ts.Next();
            var idTok = _ts.Peek();
            if (idTok != null && idTok.Type == TokenType.Identifier)
            {
                _ts.Next();
                // function definition? lookahead for '('
                var _la = _ts.Peek();
                if (_la != null && _la.Value == "(")
                {
                    // function declaration/definition: parse parameters and body
                    _ts.Next(); // consume '('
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
                        if (pNameTok == null || pNameTok.Type != TokenType.Identifier)
                        {
                            Error("expected parameter name", pNameTok);
                            Synchronize();
                            break;
                        }
                        parameters.Add(new Param(pTypeTok!.Value, pNameTok!.Value, pNameTok.Line, pNameTok.Column));
                        var _pcomma = _ts.Peek(); if (_pcomma != null && _pcomma.Value == ",") _ts.Next();
                    }
                    _ts.Match(TokenType.Punctuator, ")");

                    // parse function body (expect block)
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

                        var func = new FunctionDecl(typeTok?.Value ?? "<unknown>", idTok.Value, parameters, body, idTok.Line, idTok.Column);
                        SetEndFromPrevious(func);
                        return func;
                }

                Expr? init = null;
                var _peq = _ts.Peek(); if (_peq != null && _peq.Value == "=")
                {
                    _ts.Next();
                    init = ParseExpression();
                }
                var _psemi = _ts.Peek(); if (_psemi != null && _psemi.Value == ";") _ts.Next();
                var vdecl = new VarDecl(typeTok?.Value ?? "<unknown>", idTok.Value, init);
                vdecl.Line = idTok.Line; vdecl.Column = idTok.Column; vdecl.EndLine = idTok.EndLine; vdecl.EndColumn = idTok.EndColumn;
                SetEndFromPrevious(vdecl);
                return vdecl;
            }
            // fallback: treat as expression statement
            var e = ParseExpression();
            var _p8 = _ts.Peek(); if (_p8 != null && _p8.Value == ";") _ts.Next();
            return new ExprStmt(e ?? new LiteralExpr("<error>"));
        }

        // Pratt-style expression parser
        private Expr? ParseExpression(int minPrec = 0)
        {
            var left = ParseUnary();
            while (true)
            {
                var op = _ts.Peek();
                if (op == null) break;
                int prec = GetPrecedence(op.Value);
                // don't treat punctuation/unknown tokens (prec == 0) as operators
                if (prec == 0 || prec < minPrec) break;

                // handle right-associative assignment
                bool rightAssoc = op.Value == "=";
                _ts.Next(); // consume operator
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
                return e;
            }

            if (t.Type == TokenType.Literal)
            {
                _ts.Next();
                var lit = new LiteralExpr(t.Value);
                lit.Line = t.Line; lit.Column = t.Column;
                lit.EndLine = t.EndLine; lit.EndColumn = t.EndColumn;
                SetEndFromPrevious(lit);
                return lit;
            }

            if (t.Type == TokenType.Identifier)
            {
                var id = t.Value;
                _ts.Next();
                // function call
                var _callPeek = _ts.Peek();
                if (_callPeek != null && _callPeek.Value == "(")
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
                        var call = new CallExpr(id, args);
                        call.Line = t.Line; call.Column = t.Column;
                        call.EndLine = t.EndLine; call.EndColumn = t.EndColumn;
                        SetEndFromPrevious(call);
                        return call;
                }
                var ident = new IdentifierExpr(id);
                ident.Line = t.Line; ident.Column = t.Column;
                ident.EndLine = t.EndLine; ident.EndColumn = t.EndColumn;
                SetEndFromPrevious(ident);
                return ident;
            }

            // fallback: consume token and return literal
            _ts.Next();
            var fallback = new LiteralExpr(t.Value);
            fallback.Line = t.Line; fallback.Column = t.Column; fallback.EndLine = t.EndLine; fallback.EndColumn = t.EndColumn;
            SetEndFromPrevious(fallback);
            return fallback;
        }

        private int GetPrecedence(string op)
        {
            // higher number => higher precedence
            return op switch
            {
                "=" => 1,
                "||" => 2,
                "&&" => 3,
                "==" or "!=" => 4,
                "<" or ">" or "<=" or ">=" => 5,
                "+" or "-" => 6,
                "*" or "/" or "%" => 7,
                _ => 0
            };
        }

        // ctor
        public Parser(TokenStream ts)
        {
            _ts = ts;
        }

        // parse entire translation unit into a ProgramNode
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

        // Static helpers used by the CLI/tests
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

        public static ProgramNode? ParseProgramFromTokens(List<Token> tokens)
        {
            var ts = new TokenStream(tokens);
            var parser = new Parser(ts);
            return parser.ParseProgram();
        }
    }

    // AST node classes moved to AstNodes.cs
}
