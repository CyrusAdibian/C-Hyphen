using System;

namespace C_Hyphen
{
    public class ParseException : Exception
    {
        public int Line { get; }
        public int Column { get; }
        public string? Token { get; }
        public ParseException(string message, int line = 0, int column = 0, string? token = null) : base(message)
        {
            Line = line; Column = column; Token = token;
        }
        public override string ToString()
        {
            if (!string.IsNullOrEmpty(Token))
                return $"Parse error: {Message} at {Line}:{Column} -> '{Token}'";
            if (Line != 0 || Column != 0)
                return $"Parse error: {Message} at {Line}:{Column}";
            return $"Parse error: {Message}";
        }
    }

    public class RuntimeException : Exception
    {
        public int Line { get; }
        public int Column { get; }
        public RuntimeException(string message, int line = 0, int column = 0) : base(message)
        {
            Line = line; Column = column;
        }
        public override string ToString()
        {
            if (Line != 0 || Column != 0)
                return $"Runtime error: {Message} at {Line}:{Column}";
            return $"Runtime error: {Message}";
        }
    }

    public class BreakException : Exception { }
    public class ContinueException : Exception { }
}
