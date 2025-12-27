using System;

namespace C_Hyphen
{
    public class ParseException : Exception
    {
        public int Line { get; }
        public int Column { get; }
        public int EndLine { get; }
        public int EndColumn { get; }
        public string? Token { get; }
        public ParseException(string message, int line = 0, int column = 0, string? token = null, int endLine = 0, int endColumn = 0) : base(message)
        {
            Line = line; Column = column; Token = token;
            EndLine = endLine == 0 ? line : endLine;
            EndColumn = endColumn == 0 ? column : endColumn;
        }
        public override string ToString()
        {
            if (!string.IsNullOrEmpty(Token))
                return $"Parse error: {Message} at {Line}:{Column}-{EndLine}:{EndColumn} -> '{Token}'";
            if (Line != 0 || Column != 0 || EndLine != 0 || EndColumn != 0)
                return $"Parse error: {Message} at {Line}:{Column}-{EndLine}:{EndColumn}";
            return $"Parse error: {Message}";
        }
    }

    public class RuntimeException : Exception
    {
        public int Line { get; }
        public int Column { get; }
        public int EndLine { get; }
        public int EndColumn { get; }
        public RuntimeException(string message, int line = 0, int column = 0, int endLine = 0, int endColumn = 0) : base(message)
        {
            Line = line; Column = column;
            EndLine = endLine == 0 ? line : endLine;
            EndColumn = endColumn == 0 ? column : endColumn;
        }
        public override string ToString()
        {
            if (Line != 0 || Column != 0 || EndLine != 0 || EndColumn != 0)
                return $"Runtime error: {Message} at {Line}:{Column}-{EndLine}:{EndColumn}";
            return $"Runtime error: {Message}";
        }
    }

    public class BreakException : Exception { }
    public class ContinueException : Exception { }
}
