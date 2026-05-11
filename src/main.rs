use std::env;
use std::fs::File;
use std::io::{self, Read, Write, BufWriter};

const MAGIC: &[u8;4] = b"CHBC";
const VERSION: u8 = 1;

#[derive(Clone, Copy)]
enum SectionType {
    Tokens = 1,
    AstJson = 2,
}

#[derive(Clone, Copy, Debug)]
enum TokenType {
    Keyword = 0,
    Identifier = 1,
    Operator = 2,
    Punctuator = 3,
    Literal = 4,
    Comment = 5,
    Unknown = 6,
}

#[derive(Debug)]
struct Token {
    ttype: TokenType,
    value: String,
    line: i32,
    column: i32,
    end_line: i32,
    end_column: i32,
}

fn main() {
    let args: Vec<String> = env::args().collect();
    if args.len() < 5 {
        eprintln!("Usage: {} emit (--src <file>|--input <text or ->|--ast-json <file>) --out <file>", args.get(0).map(|s| s.as_str()).unwrap_or("c-hyphen"));
        std::process::exit(1);
    }

    let mut src_path: Option<String> = None;
    let mut input_text: Option<String> = None;
    let mut ast_path: Option<String> = None;
    let mut out_path: Option<String> = None;

    let mut i = 1;
    while i < args.len() {
        match args[i].as_str() {
            "--src" => { if i+1 < args.len() { src_path = Some(args[i+1].clone()); i+=1; } },
            "--input" => { if i+1 < args.len() { input_text = Some(args[i+1].clone()); i+=1; } },
            "--ast-json" => { if i+1 < args.len() { ast_path = Some(args[i+1].clone()); i+=1; } },
            "--out" => { if i+1 < args.len() { out_path = Some(args[i+1].clone()); i+=1; } },
            _ => {}
        }
        i+=1;
    }

    let out = out_path.unwrap_or_else(|| { eprintln!("--out is required"); std::process::exit(1) });

    if let Some(ast) = ast_path {
        if src_path.is_some() || input_text.is_some() {
            eprintln!("Specify only one of --src, --input, or --ast-json");
            std::process::exit(1);
        }
        let data = read_to_vec(&ast).unwrap_or_else(|e| { eprintln!("Failed to read ast json: {}", e); std::process::exit(1)});
        write_ast_binary(&out, &data).unwrap_or_else(|e| { eprintln!("Failed to write output: {}", e); std::process::exit(1)});
        return;
    }

    if src_path.is_some() && input_text.is_some() {
        eprintln!("Specify only one of --src, --input, or --ast-json");
        std::process::exit(1);
    }

    let text = if let Some(raw) = input_text {
        if raw == "-" {
            let mut buf = String::new();
            io::stdin().read_to_string(&mut buf).unwrap_or_else(|e| { eprintln!("Failed to read stdin: {}", e); std::process::exit(1)});
            buf
        } else {
            raw
        }
    } else {
        let src = src_path.unwrap_or_else(|| { eprintln!("--src, --input, or --ast-json is required"); std::process::exit(1) });
        read_to_string(&src).unwrap_or_else(|e| { eprintln!("Failed to read source: {}", e); std::process::exit(1)})
    };
    let tokens = lex(&text);
    write_tokens_binary(&out, &tokens).unwrap_or_else(|e| { eprintln!("Failed to write output: {}", e); std::process::exit(1)});
}

fn read_to_string(path: &str) -> io::Result<String> {
    let mut f = File::open(path)?;
    let mut s = String::new();
    f.read_to_string(&mut s)?;
    Ok(s)
}

fn read_to_vec(path: &str) -> io::Result<Vec<u8>> {
    let mut f = File::open(path)?;
    let mut buf = Vec::new();
    f.read_to_end(&mut buf)?;
    Ok(buf)
}

fn write_tokens_binary(path: &str, tokens: &[Token]) -> io::Result<()> {
    let f = File::create(path)?;
    let mut w = BufWriter::new(f);
    w.write_all(MAGIC)?;
    w.write_all(&[VERSION])?;
    w.write_all(&[SectionType::Tokens as u8])?;
    w.write_all(&(tokens.len() as u32).to_le_bytes())?;
    for t in tokens {
        w.write_all(&[t.ttype as u8])?;
        w.write_all(&t.line.to_le_bytes())?;
        w.write_all(&t.column.to_le_bytes())?;
        w.write_all(&t.end_line.to_le_bytes())?;
        w.write_all(&t.end_column.to_le_bytes())?;
        let bytes = t.value.as_bytes();
        w.write_all(&(bytes.len() as u32).to_le_bytes())?;
        w.write_all(bytes)?;
    }
    Ok(())
}

fn write_ast_binary(path: &str, data: &[u8]) -> io::Result<()> {
    let f = File::create(path)?;
    let mut w = BufWriter::new(f);
    w.write_all(MAGIC)?;
    w.write_all(&[VERSION])?;
    w.write_all(&[SectionType::AstJson as u8])?;
    w.write_all(&(data.len() as u32).to_le_bytes())?;
    w.write_all(data)?;
    Ok(())
}

fn lex(input: &str) -> Vec<Token> {
    let mut tokens = Vec::new();
    let chars: Vec<char> = input.chars().collect();
    let len = chars.len();
    let mut idx = 0usize;
    let mut line: i32 = 1;
    let mut col: i32 = 1;

    while idx < len {
        let c = chars[idx];
        if c.is_whitespace() {
            if c == '\n' { line += 1; col = 1; } else { col += 1; }
            idx += 1;
            continue;
        }

        if c == '/' && idx + 1 < len {
            let c2 = chars[idx+1];
            if c2 == '/' {
                let start_col = col;
                idx += 2; col += 2;
                while idx < len && chars[idx] != '\n' { idx +=1; col +=1; }
                tokens.push(Token { ttype: TokenType::Comment, value: String::from("//"), line, column: start_col, end_line: line, end_column: col-1});
                continue;
            } else if c2 == '*' {
                let start_col = col;
                idx +=2; col +=2;
                while idx + 1 < len && !(chars[idx] == '*' && chars[idx+1] == '/') {
                    if chars[idx] == '\n' { line +=1; col =1; } else { col +=1; }
                    idx+=1;
                }
                if idx +1 < len { idx +=2; col +=2; }
                tokens.push(Token { ttype: TokenType::Comment, value: String::from("/*"), line, column: start_col, end_line: line, end_column: col-1});
                continue;
            }
        }

        if c == '"' {
            let start_col = col;
            idx +=1; col +=1;
            let mut val = String::new();
            while idx < len {
                let ch = chars[idx];
                if ch == '"' { idx +=1; col +=1; break; }
                if ch == '\\' && idx +1 < len {
                    let next = chars[idx+1];
                    match next {
                        '"' => val.push('"'),
                        '\\' => val.push('\\'),
                        'n' => val.push('\n'),
                        't' => val.push('\t'),
                        _ => val.push(next),
                    }
                    idx +=2; col +=2;
                    continue;
                }
                if ch == '\n' { line +=1; col =1; } else { col +=1; }
                val.push(ch);
                idx +=1;
            }
            tokens.push(Token { ttype: TokenType::Literal, value: format!("\"{}\"", val), line, column: start_col, end_line: line, end_column: col-1 });
            continue;
        }

        if c == '\'' {
            let start_col = col;
            idx +=1; col +=1;
            let mut val = String::new();
            while idx < len {
                let ch = chars[idx];
                if ch == '\'' { idx +=1; col +=1; break; }
                val.push(ch);
                idx +=1; col +=1;
            }
            tokens.push(Token { ttype: TokenType::Literal, value: format!("'{}'", val), line, column: start_col, end_line: line, end_column: col-1 });
            continue;
        }

        if c.is_ascii_digit() {
            let start_col = col;
            let mut val = String::new();
            let mut dot = false;
            while idx < len {
                let ch = chars[idx];
                if ch == '.' && !dot { dot = true; val.push(ch); idx +=1; col +=1; continue; }
                if ch.is_ascii_digit() { val.push(ch); idx +=1; col +=1; }
                else { break; }
            }
            tokens.push(Token { ttype: TokenType::Literal, value: val, line, column: start_col, end_line: line, end_column: col-1 });
            continue;
        }

        if let Some((matched, ttype, consumed)) = match_op_or_punct(&chars, idx) {
            let start_col = col;
            idx += consumed;
            col += consumed as i32;
            tokens.push(Token { ttype, value: matched.to_string(), line, column: start_col, end_line: line, end_column: col-1 });
            continue;
        }

        if is_ident_start(c) {
            let start_col = col;
            let mut val = String::new();
            val.push(c);
            idx +=1; col +=1;
            while idx < len && is_ident_part(chars[idx]) {
                val.push(chars[idx]);
                idx +=1; col +=1;
            }
            let ttype = if is_keyword(&val) { TokenType::Keyword } else { TokenType::Identifier };
            tokens.push(Token { ttype, value: val, line, column: start_col, end_line: line, end_column: col-1 });
            continue;
        }

        tokens.push(Token { ttype: TokenType::Unknown, value: c.to_string(), line, column: col, end_line: line, end_column: col });
        idx +=1; col +=1;
    }

    tokens
}

fn is_ident_start(c: char) -> bool { c.is_ascii_alphabetic() || c == '_' || c == '$' }
fn is_ident_part(c: char) -> bool { c.is_ascii_alphanumeric() || c == '_' || c == '$' }

fn is_keyword(s: &str) -> bool {
    const KEYWORDS: &[&str] = &[
        "if","else","for","while","return","class","public","private","protected","static",
            "void","int","float","double","bool","string","new","this","null","true","false",
            "import","package","try","catch","finally","throw","switch","case","default","break",
            "continue","Inject","enum","interface","abstract","final","const","var","let","cost",
            "function","async","await","yield","extends","implements","super","debugger","mut",
            "init","Insert","func","IsAsync","Using","using","Any","endl", "Unique", "Shared", "System", "out",
            "long","short","byte","uint","ulong","ushort","sbyte","decimal","char","character",
            "text","object","dynamic","unit","boolean","&Mut"
    ];
    KEYWORDS.contains(&s)
}

fn match_op_or_punct(chars: &[char], idx: usize) -> Option<(&'static str, TokenType, usize)> {
    const OPS: &[&str] = &[">>>=", ">>=", "<<=", "+=", "-=", "*=", "/=", "%=", "&=", "|=", "^=", ">>>", ">>", "<<", "++", "--", "==", "!=", "<=", ">=", "&&", "||", "->", "=>", "+", "-", "*", "/", "%", "=", "!", "<", ">", "&", "|", "^", "~"];
    const PUNCTS: &[&str] = &["...", ";", ",", "(", ")", "{", "}", "[", "]", ".", ":", "?", "#", "$"];

    for table in [&OPS[..], &PUNCTS[..]] {
        for pat in table.iter() {
            let plen = pat.len();
            if idx + plen <= chars.len() {
                let slice: String = chars[idx..idx+plen].iter().collect();
                if slice == *pat {
                    let ttype = if table.as_ptr() == OPS.as_ptr() { TokenType::Operator } else { TokenType::Punctuator };
                    return Some((pat, ttype, plen));
                }
            }
        }
    }
    None
}
