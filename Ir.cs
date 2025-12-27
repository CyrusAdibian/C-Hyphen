using System;
using System.Collections.Generic;

namespace C_Hyphen.IR
{
    public enum OpCode
    {
        Nop,
        Mov,
        Add,
        Sub,
        Mul,
        Div,
        Mod,
        Cmp,
        Jump,
        JumpIf,
        Return,
        Load,
        Store,
        BoundsCheck,
    }

    public enum OperandKind
    {
        Temp,
        Register,
        Const,
        StackSlot
    }

    public record Operand(OperandKind Kind, int Value);

    public record Instruction(OpCode Op, Operand? Dest, Operand? Src1 = null, Operand? Src2 = null, string? Label = null);

    public class BasicBlock
    {
        public string Name { get; }
        public List<Instruction> Instructions { get; } = new();
        public BasicBlock(string name) { Name = name; }
    }

    public class IRFunction
    {
        public string Name { get; }
        public List<BasicBlock> Blocks { get; } = new();
        public int TempCount { get; set; }
        public IRFunction(string name) { Name = name; }
    }
}
