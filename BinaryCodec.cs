using System;
using System.Collections.Generic;
using System.IO;

namespace C_Hyphen
{
    public static class BinaryCodec
    {
        private const string Magic = "CHBC";
        private const byte Version = 1;

        private enum SectionType : byte
        {
            Tokens = 1,
            AstJson = 2
        }

        public static void WriteTokens(string path, List<Token> tokens)
        {
            using var fs = File.Create(path);
            using var bw = new BinaryWriter(fs);

            bw.Write(Magic.ToCharArray());
            bw.Write(Version);
            bw.Write((byte)SectionType.Tokens);
            bw.Write((uint)tokens.Count);
            foreach (var t in tokens)
            {
                bw.Write((byte)t.Type);
                bw.Write(t.Line);
                bw.Write(t.Column);
                bw.Write(t.EndLine);
                bw.Write(t.EndColumn);
                var data = System.Text.Encoding.UTF8.GetBytes(t.Value);
                bw.Write((uint)data.Length);
                bw.Write(data);
            }
        }

        public static List<Token> LoadTokens(string path)
        {
            using var fs = File.OpenRead(path);
            using var br = new BinaryReader(fs);

            var magic = new string(br.ReadChars(4));
            if (magic != Magic) throw new InvalidDataException("Invalid bytecode magic");

            var version = br.ReadByte();
            if (version != Version) throw new InvalidDataException($"Unsupported bytecode version {version}");

            var section = (SectionType)br.ReadByte();
            if (section != SectionType.Tokens) throw new InvalidDataException("Bytecode does not contain tokens section");

            var count = br.ReadUInt32();
            var tokens = new List<Token>((int)count);
            for (uint i = 0; i < count; i++)
            {
                var type = (TokenType)br.ReadByte();
                var line = br.ReadInt32();
                var col = br.ReadInt32();
                var endLine = br.ReadInt32();
                var endCol = br.ReadInt32();
                var len = br.ReadUInt32();
                var bytes = br.ReadBytes((int)len);
                var value = System.Text.Encoding.UTF8.GetString(bytes);
                tokens.Add(new Token(type, value, line, col, endLine, endCol));
            }
            return tokens;
        }

        public static string? LoadAstJson(string path)
        {
            using var fs = File.OpenRead(path);
            using var br = new BinaryReader(fs);

            var magic = new string(br.ReadChars(4));
            if (magic != Magic) throw new InvalidDataException("Invalid bytecode magic");

            var version = br.ReadByte();
            if (version != Version) throw new InvalidDataException($"Unsupported bytecode version {version}");

            var section = (SectionType)br.ReadByte();
            if (section != SectionType.AstJson) throw new InvalidDataException("Bytecode does not contain AST JSON section");

            var len = br.ReadUInt32();
            var data = br.ReadBytes((int)len);
            return System.Text.Encoding.UTF8.GetString(data);
        }
    }
}
