using System;
using System.Collections.Generic;
using C_Hyphen.IR;

namespace C_Hyphen.Codegen
{
    public class IRLowerer
    {
        private readonly Dictionary<string, int> _locals = new(StringComparer.OrdinalIgnoreCase);
        private readonly IRFunction _func;
        private readonly BasicBlock _entry;
        private int _temp;

        public IRLowerer(string name = "main")
        {
            _func = new IRFunction(name);
            _entry = new BasicBlock("entry");
            _func.Blocks.Add(_entry);
        }

        public IRFunction Lower(ProgramNode prog)
        {
            foreach (var stmt in prog.Statements)
            {
                LowerStmt(stmt);
            }

            
            _entry.Instructions.Add(new Instruction(OpCode.Return, null));
            _func.TempCount = _temp;
            return _func;
        }

        private void LowerStmt(Stmt? s)
        {
            switch (s)
            {
                case VarDecl v:
                    {
                        var initOp = LowerExpr(v.Init) ?? new Operand(OperandKind.Const, 0);
                        var t = NewTemp();
                        _locals[v.Name] = t;
                        _entry.Instructions.Add(new Instruction(OpCode.Mov, new Operand(OperandKind.Temp, t), initOp));
                        break;
                    }
                case ExprStmt es:
                    LowerExpr(es.Expression);
                    break;
                case ReturnStmt rs:
                    {
                        var r = LowerExpr(rs.Value) ?? new Operand(OperandKind.Const, 0);
                        _entry.Instructions.Add(new Instruction(OpCode.Mov, new Operand(OperandKind.Register, 0), r));
                        _entry.Instructions.Add(new Instruction(OpCode.Return, null));
                        break;
                    }
                default:
                    
                    break;
            }
        }

        private Operand? LowerExpr(Expr? e)
        {
            if (e == null) return null;
            switch (e)
            {
                case LiteralExpr lit:
                    {
                        if (long.TryParse(lit.Value.Trim('"'), out var n))
                            return new Operand(OperandKind.Const, (int)n);
                        return new Operand(OperandKind.Const, 0);
                    }
                case IdentifierExpr id:
                    {
                        if (_locals.TryGetValue(id.Name, out var t))
                            return new Operand(OperandKind.Temp, t);
                        return new Operand(OperandKind.Const, 0);
                    }
                case BinaryExpr b:
                    {
                        if (b.Op == "=" && b.Left is IdentifierExpr lhs)
                        {
                            var rval = LowerExpr(b.Right) ?? new Operand(OperandKind.Const, 0);
                            if (!_locals.TryGetValue(lhs.Name, out var lt))
                            {
                                lt = NewTemp();
                                _locals[lhs.Name] = lt;
                            }
                            _entry.Instructions.Add(new Instruction(OpCode.Mov, new Operand(OperandKind.Temp, lt), rval));
                            return new Operand(OperandKind.Temp, lt);
                        }

                        var left = LowerExpr(b.Left) ?? new Operand(OperandKind.Const, 0);
                        var right = LowerExpr(b.Right) ?? new Operand(OperandKind.Const, 0);
                        var dest = new Operand(OperandKind.Temp, NewTemp());
                        var op = b.Op switch
                        {
                            "+" => OpCode.Add,
                            "-" => OpCode.Sub,
                            "*" => OpCode.Mul,
                            "/" => OpCode.Div,
                            "%" => OpCode.Mod,
                            _ => OpCode.Nop
                        };
                        _entry.Instructions.Add(new Instruction(op, dest, left, right));
                        return dest;
                    }
                default:
                    return null;
            }
        }

        private int NewTemp() => _temp++;
    }
}
