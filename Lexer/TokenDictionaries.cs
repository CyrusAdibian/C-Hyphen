namespace C_Hyphen
{
    public static class TokenDictionaries
    {
        public static readonly Dictionary<string, string> OperatorNames = new()
        {
            [">>>="] = "UNSIGNED_RIGHT_SHIFT_ASSIGN",
            [">>="] = "RIGHT_SHIFT_ASSIGN",
            ["<<="] = "LEFT_SHIFT_ASSIGN",
            ["::"] = "DDot_Type_ASSIGN",
            ["+="] = "PLUS_ASSIGN",
            ["-="] = "MINUS_ASSIGN",
            ["*="] = "MULTIPLY_ASSIGN",
            ["/="] = "DIVIDE_ASSIGN",
            ["%="] = "MODULO_ASSIGN",
            ["&="] = "AND_ASSIGN",
            ["|="] = "OR_ASSIGN",
            ["^="] = "XOR_ASSIGN",
            [">>>"] = "UNSIGNED_RIGHT_SHIFT",
            [">>"] = "RIGHT_SHIFT",
            ["<<"] = "LEFT_SHIFT",
            ["++"] = "INCREMENT",
            ["--"] = "DECREMENT",
            ["=="] = "EQUAL",
            ["!="] = "NOT_EQUAL",
            ["<="] = "LESS_EQUAL",
            [">="] = "GREATER_EQUAL",
            ["&&"] = "LOGICAL_AND",
            ["||"] = "LOGICAL_OR",
            ["->"] = "ARROW",
            ["=>"] = "FAT_ARROW",
            ["+"] = "PLUS",
            ["-"] = "MINUS",
            ["*"] = "MULTIPLY",
            ["/"] = "DIVIDE",
            ["%"] = "MODULO",
            ["="] = "ASSIGN",
            ["!"] = "NOT",
            ["<"] = "LESS",
            [">"] = "GREATER",
            ["&"] = "BITWISE_AND",
            ["|"] = "BITWISE_OR",
            ["^"] = "BITWISE_XOR",
            ["~"] = "BITWISE_NOT"
        };

        public static readonly Dictionary<string, string> PunctuatorNames = new()
        {
            ["..."] = "ELLIPSIS",
            [";"] = "SEMICOLON",
            [","] = "COMMA",
            ["("] = "LPAREN",
            [")"] = "RPAREN",
            ["{"] = "LBRACE",
            ["}"] = "RBRACE",
            ["["] = "LBRACKET",
            ["]"] = "RBRACKET",
            ["."] = "DOT",
            [":"] = "COLON",
            ["?"] = "QUESTION",
            ["#"] = "HASH",
            ["$"] = "DOLLAR"
        };

        public static readonly HashSet<string> Keywords = new(StringComparer.OrdinalIgnoreCase)
        {
            "if","else","for","while","return","class","public","private","protected","static",
            "void","int","float","double","bool","string","new","this","null","true","false",
            "import","package","try","catch","finally","throw","switch","case","default","break",
            "continue","Inject","enum","interface","abstract","final","const","var","let","cost",
            "function","async","await","yield","extends","implements","super","debugger","mut",
            "init","Insert","func","IsAsync","Using","using","Any","endl", "Unique", "Shared", "System", "out",
            "long","short","byte","uint","ulong","ushort","sbyte","decimal","char","character",
            "text","object","dynamic","unit","boolean","&Mut"
        };
    }
}
