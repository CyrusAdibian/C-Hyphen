namespace C_Hyphen;

public class Token
{
    public static readonly List<Token> tokens = new();

    public TokenType Type { get; }
    public string Value { get; }
    // start position
    public int Line { get; }
    public int Column { get; }
    // end position (inclusive). When unavailable, mirrors start position.
    public int EndLine { get; }
    public int EndColumn { get; }

    public Token(TokenType type, string value, int line = 0, int column = 0, int endLine = -1, int endColumn = -1)
    {
        Type = type;
        Value = value ?? throw new ArgumentNullException(nameof(value));
        Line = line;
        Column = column;
        EndLine = endLine >= 0 ? endLine : line;
        EndColumn = endColumn >= 0 ? endColumn : column;
    }

    public override string ToString() => $"[{Type}, {Value} @ {Line}:{Column}-{EndLine}:{EndColumn}]";
}