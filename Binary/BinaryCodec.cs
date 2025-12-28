using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace C_Hyphen
{
    public static class BinaryCodec
    {
        private const string NativeLibraryName = "chbinary";

        static BinaryCodec()
        {
            NativeLibrary.SetDllImportResolver(typeof(BinaryCodec).Assembly, ResolveNativeLibrary);
        }

        public static void WriteTokens(string path, List<Token> tokens)
        {
            if (tokens == null) throw new ArgumentNullException(nameof(tokens));
            var nativeTokens = new NativeToken[tokens.Count];
            var allocated = new List<IntPtr>(tokens.Count);

            try
            {
                for (int i = 0; i < tokens.Count; i++)
                {
                    var t = tokens[i] ?? throw new ArgumentNullException($"tokens[{i}]");
                    var dataPtr = Marshal.StringToCoTaskMemUTF8(t.Value);
                    allocated.Add(dataPtr);
                    nativeTokens[i] = new NativeToken
                    {
                        Type = (byte)t.Type,
                        Line = t.Line,
                        Column = t.Column,
                        EndLine = t.EndLine,
                        EndColumn = t.EndColumn,
                        Value = dataPtr,
                        ValueLen = (uint)Encoding.UTF8.GetByteCount(t.Value)
                    };
                }

                var rc = NativeWriteTokens(path, nativeTokens, (uint)nativeTokens.Length);
                if (rc != 0)
                {
                    throw new InvalidOperationException($"Native codec write failed with code {rc}");
                }
            }
            finally
            {
                foreach (var ptr in allocated)
                {
                    if (ptr != IntPtr.Zero) Marshal.FreeCoTaskMem(ptr);
                }
            }
        }

        public static List<Token> LoadTokens(string path)
        {
            IntPtr nativePtr = IntPtr.Zero;
            uint count = 0;
            try
            {
                var rc = NativeLoadTokens(path, out nativePtr, out count);
                if (rc != 0)
                {
                    throw new InvalidDataException($"Native codec load failed with code {rc}");
                }

                var tokens = new List<Token>((int)count);
                var size = Marshal.SizeOf<NativeToken>();
                for (int i = 0; i < count; i++)
                {
                    var cur = nativePtr + (i * size);
                    var nt = Marshal.PtrToStructure<NativeToken>(cur);
                    var value = Marshal.PtrToStringUTF8(nt.Value, checked((int)nt.ValueLen)) ?? string.Empty;
                    tokens.Add(new Token((TokenType)nt.Type, value, nt.Line, nt.Column, nt.EndLine, nt.EndColumn));
                }
                return tokens;
            }
            finally
            {
                if (nativePtr != IntPtr.Zero) NativeFreeTokens(nativePtr, count);
            }
        }

        public static string? LoadAstJson(string path)
        {
            IntPtr data = IntPtr.Zero;
            uint len = 0;
            try
            {
                var rc = NativeLoadAstJson(path, out data, out len);
                if (rc != 0)
                {
                    throw new InvalidDataException($"Native codec AST load failed with code {rc}");
                }

                return Marshal.PtrToStringUTF8(data, checked((int)len));
            }
            finally
            {
                if (data != IntPtr.Zero) NativeFreeBuffer(data);
            }
        }

        private static string GetPlatformLibraryName()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return "chbinary.dll";
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX)) return "libchbinary.dylib";
            return "libchbinary.so";
        }

        private static IntPtr ResolveNativeLibrary(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
        {
            if (!string.Equals(libraryName, NativeLibraryName, StringComparison.OrdinalIgnoreCase))
            {
                return IntPtr.Zero;
            }

            var libFile = GetPlatformLibraryName();
            var baseDir = AppContext.BaseDirectory ?? Directory.GetCurrentDirectory();
            var candidates = new[]
            {
                Path.Combine(baseDir, "Binary", libFile),
                Path.Combine(baseDir, libFile),
                Path.Combine(Directory.GetCurrentDirectory(), "Binary", libFile)
            };

            foreach (var candidate in candidates)
            {
                if (File.Exists(candidate) && NativeLibrary.TryLoad(candidate, out var handle))
                {
                    return handle;
                }
            }

            return IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeToken
        {
            public byte Type;
            public int Line;
            public int Column;
            public int EndLine;
            public int EndColumn;
            public IntPtr Value;
            public uint ValueLen;
        }

        [DllImport(NativeLibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "ch_write_tokens", ExactSpelling = true)]
        private static extern int NativeWriteTokens([MarshalAs(UnmanagedType.LPUTF8Str)] string path, [In] NativeToken[] tokens, uint count);

        [DllImport(NativeLibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "ch_load_tokens", ExactSpelling = true)]
        private static extern int NativeLoadTokens([MarshalAs(UnmanagedType.LPUTF8Str)] string path, out IntPtr tokens, out uint count);

        [DllImport(NativeLibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "ch_load_ast_json", ExactSpelling = true)]
        private static extern int NativeLoadAstJson([MarshalAs(UnmanagedType.LPUTF8Str)] string path, out IntPtr data, out uint len);

        [DllImport(NativeLibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "ch_free_tokens", ExactSpelling = true)]
        private static extern void NativeFreeTokens(IntPtr tokens, uint count);

        [DllImport(NativeLibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "ch_free_buffer", ExactSpelling = true)]
        private static extern void NativeFreeBuffer(IntPtr data);
    }
}
