using System;
using System.Collections.Generic;
using C_Hyphen.IR;

namespace C_Hyphen.Codegen
{
    public enum TargetRegister
    {
        X0, X1, X2, X3, X4, X5, X6, X7,
        X8, X9, X10, X11, X12, X13, X14, X15
    }

    public record Allocation(TargetRegister Register, int? StackSlot);

    public class LinearScanAllocator
    {
        private readonly TargetRegister[] _allocatable = {
            TargetRegister.X0, TargetRegister.X1, TargetRegister.X2, TargetRegister.X3,
            TargetRegister.X4, TargetRegister.X5, TargetRegister.X6, TargetRegister.X7,
            TargetRegister.X8, TargetRegister.X9, TargetRegister.X10, TargetRegister.X11,
            TargetRegister.X12, TargetRegister.X13, TargetRegister.X14, TargetRegister.X15
        };

        public Dictionary<int, Allocation> Allocate(IRFunction func)
        {
            var map = new Dictionary<int, Allocation>();
            int stackSlot = 0;
            int regIdx = 0;

            for (int temp = 0; temp < func.TempCount; temp++)
            {
                if (regIdx < _allocatable.Length)
                {
                    map[temp] = new Allocation(_allocatable[regIdx], null);
                    regIdx++;
                }
                else
                {
                    map[temp] = new Allocation(_allocatable[_allocatable.Length - 1], stackSlot);
                    stackSlot += 8; 
                }
            }
            return map;
        }
    }
}
