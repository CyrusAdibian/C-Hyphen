using System.Collections.Generic;
using System.Text;
using C_Hyphen.IR;

namespace C_Hyphen.Codegen
{
    public static class CodegenArm64
    {
        private static readonly Dictionary<TargetRegister, string> RegNames = new()
        {
            { TargetRegister.X0, "x0" },{ TargetRegister.X1, "x1" },{ TargetRegister.X2, "x2" },{ TargetRegister.X3, "x3" },
            { TargetRegister.X4, "x4" },{ TargetRegister.X5, "x5" },{ TargetRegister.X6, "x6" },{ TargetRegister.X7, "x7" },
            { TargetRegister.X8, "x8" },{ TargetRegister.X9, "x9" },{ TargetRegister.X10, "x10" },{ TargetRegister.X11, "x11" },
            { TargetRegister.X12, "x12" },{ TargetRegister.X13, "x13" },{ TargetRegister.X14, "x14" },{ TargetRegister.X15, "x15" },
        };

        public static string Emit(IRFunction func, Dictionary<int, Allocation> allocs)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"; function {func.Name}");
            foreach (var block in func.Blocks)
            {
                sb.AppendLine($"{block.Name}:");
                foreach (var ins in block.Instructions)
                {
                    sb.AppendLine("    " + EmitInstr(ins, allocs));
                }
            }
            return sb.ToString();
        }

        private static string EmitInstr(Instruction ins, Dictionary<int, Allocation> allocs)
        {
            return ins.Op switch
            {
                OpCode.Mov => $"mov {Fmt(ins.Dest, allocs)}, {Fmt(ins.Src1, allocs)}",
                OpCode.Add => $"add {Fmt(ins.Dest, allocs)}, {Fmt(ins.Src1, allocs)}, {Fmt(ins.Src2, allocs)}",
                OpCode.Sub => $"sub {Fmt(ins.Dest, allocs)}, {Fmt(ins.Src1, allocs)}, {Fmt(ins.Src2, allocs)}",
                OpCode.Mul => $"mul {Fmt(ins.Dest, allocs)}, {Fmt(ins.Src1, allocs)}, {Fmt(ins.Src2, allocs)}",
                OpCode.Div => $"sdiv {Fmt(ins.Dest, allocs)}, {Fmt(ins.Src1, allocs)}, {Fmt(ins.Src2, allocs)}",
                OpCode.Mod => $"sdiv x16, {Fmt(ins.Src1, allocs)}, {Fmt(ins.Src2, allocs)} ; rem via mul/sub",
                OpCode.Cmp => $"cmp {Fmt(ins.Src1, allocs)}, {Fmt(ins.Src2, allocs)}",
                OpCode.Jump => $"b {ins.Label}",
                OpCode.JumpIf => $"b.ne {ins.Label}",
                OpCode.Return => $"ret",
                OpCode.BoundsCheck => $"; boundscheck {Fmt(ins.Src1, allocs)} < {Fmt(ins.Src2, allocs)}",
                _ => "; nop",
            };
        }

        private static string Fmt(Operand? op, Dictionary<int, Allocation> allocs)
        {
            if (op == null) return "";
            return op.Kind switch
            {
                OperandKind.Const => $"#{op.Value}",
                OperandKind.Temp => RegNames[allocs[op.Value].Register],
                OperandKind.Register => RegNames[(TargetRegister)op.Value],
                OperandKind.StackSlot => $"[sp, #{op.Value}]",
                _ => "?"
            };
        }
    }
}
