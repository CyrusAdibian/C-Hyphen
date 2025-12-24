namespace C_Hyphen;

public class TokenStream
{
    private readonly List<Token> _tokens;
    private int _position;

    public TokenStream(List<Token> tokens)
    {
        _tokens = tokens;
        _position = 0;
    }

    public Token? Peek(int offset = 0)
    {
        int index = _position + offset;
        return index < _tokens.Count ? _tokens[index] : null;
    }

    public Token? Next()
    {
        return _position < _tokens.Count ? _tokens[_position++] : null;
    }

    public bool Match(TokenType type, string? value = null)
    {
        var token = Peek();
        if (token == null || token.Type != type || (value != null && token.Value != value))
            return false;
        _position++;
        return true;
    }

    public bool IsAtEnd() => _position >= _tokens.Count;

    // Return the most recently consumed token (or null if at start)
    public Token? Previous()
    {
        int idx = _position - 1;
        return (idx >= 0 && idx < _tokens.Count) ? _tokens[idx] : null;
    }
}