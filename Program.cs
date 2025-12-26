using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text;

namespace C_Hyphen
{
    public partial class Program
    {
        public static void Main(string[] args)
        {
            
            if (args != null && args.Length >= 2 && (args[0] == "--run" || args[0] == "-r"))
            {
                var input = string.Join(" ", args, 1, args.Length - 1).Trim();
                if (!string.IsNullOrEmpty(input))
                {
                    try
                    {
                        HandleCommand(input);
                    }
                    catch (ParseException pe)
                    {
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine(pe.ToString());
                        Console.ResetColor();
                    }
                    catch (RuntimeException re)
                    {
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine(re.ToString());
                        Console.ResetColor();
                    }
                    catch (Exception ex)
                    {
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine($"Unexpected error: {ex.Message}");
                        Console.ResetColor();
                    }
                }
                return; 
            }

            var allTokens = new List<Token>();

            while (true)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.Write($"C_Hyphen [{Environment.UserName}]$ ");
                Console.ResetColor();

                string? raw = Console.ReadLine();
                if (raw == null) break; 
                string? input = raw.Trim();
                if (string.IsNullOrEmpty(input)) continue;

                string upperInput = input.ToUpperInvariant();
                if (upperInput == "EXIT" || upperInput == "QUIT") break;

                if (upperInput.StartsWith("LXR-F ") || upperInput == "INSECT-F" || upperInput.StartsWith("INDEX-F "))
                {
                    string? outPath = null;
                    string cmdArg = input;
                    
                    var outMarker = " --out ";
                    int idx = input.IndexOf(outMarker, StringComparison.OrdinalIgnoreCase);
                    if (idx >= 0)
                    {
                        cmdArg = input.Substring(0, idx);
                        outPath = input.Substring(idx + outMarker.Length).Trim();
                    }

                    
                    string tail = upperInput.StartsWith("LXR-F ") || upperInput.StartsWith("INDEX-F ") ? cmdArg.Substring(cmdArg.IndexOf(' ') + 1).Trim() : cmdArg;
                    var flags = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                    var parts = new List<string>();
                    var sb = new StringBuilder(); bool inQ = false;
                    for (int i=0;i<tail.Length;i++)
                    {
                        var c = tail[i];
                        if (c == '"') { inQ = !inQ; continue; }
                        if (char.IsWhiteSpace(c) && !inQ) { if (sb.Length>0) { parts.Add(sb.ToString()); sb.Clear(); } }
                        else sb.Append(c);
                    }
                    if (sb.Length>0) parts.Add(sb.ToString());
                    string remaining = null;
                    for (int i=0;i<parts.Count;i++)
                    {
                        var p = parts[i];
                        if (string.Equals(p, "-fi", StringComparison.OrdinalIgnoreCase) && i+1<parts.Count) { flags["fi"] = parts[i+1]; i++; }
                        else if (string.Equals(p, "-out", StringComparison.OrdinalIgnoreCase) && i+1<parts.Count) { flags["out"] = parts[i+1]; i++; }
                        else { remaining = remaining == null ? p : remaining + " " + p; }
                    }
                    string inPath = null;
                    if (flags.ContainsKey("fi")) inPath = flags["fi"];
                    else if (!string.IsNullOrEmpty(remaining)) inPath = remaining.Trim();
                    string outFile = flags.ContainsKey("out") ? flags["out"] : outPath;

                    if (!string.IsNullOrEmpty(inPath) && File.Exists(inPath))
                    {
                        
                        var fileContents = File.ReadAllText(inPath);
                        Lexer.AddTokens(fileContents, allTokens);
                    }
                    else if (!string.IsNullOrEmpty(inPath) && File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), inPath)))
                    {
                        var fileContents = File.ReadAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), inPath));
                        Lexer.AddTokens(fileContents, allTokens);
                    }
                    else
                    {
                        
                        if (upperInput.StartsWith("LXR-F ")) Lexer.ProcessLxrInsect(remaining ?? string.Empty, upperInput, allTokens);
                    }
                    Parser.ParseTokens(allTokens, outFile);
                    allTokens.Clear();
                }
                else if (upperInput == "DIAG" || upperInput.StartsWith("DIAG "))
                {
                    string diagArgs = input.Length > 5 ? input.Substring(5).Trim() : string.Empty;
                    RunDiagnostics(diagArgs);
                    continue;
                }
                else if (upperInput.StartsWith("RUN-F "))
                {
                    var tail = input.Substring(6).Trim();
                    
                    var parts = new List<string>(); var sb = new System.Text.StringBuilder(); bool inQ = false;
                    for (int i=0;i<tail.Length;i++) { char c = tail[i]; if (c=='"') { inQ=!inQ; continue; } if (char.IsWhiteSpace(c) && !inQ) { if (sb.Length>0) { parts.Add(sb.ToString()); sb.Clear(); } } else sb.Append(c); }
                    if (sb.Length>0) parts.Add(sb.ToString());
                    string remaining = null; var flags = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                    for (int i=0;i<parts.Count;i++) { var p = parts[i]; if (string.Equals(p, "-fi", StringComparison.OrdinalIgnoreCase) && i+1<parts.Count) { flags["fi"] = parts[i+1]; i++; } else { remaining = remaining == null ? p : remaining + " " + p; } }
                    string src;
                    if (flags.ContainsKey("fi"))
                    {
                        var fp = flags["fi"]!;
                        if (!File.Exists(fp)) fp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), fp);
                        if (File.Exists(fp)) src = File.ReadAllText(fp);
                        else src = remaining ?? string.Empty;
                    }
                    else
                    {
                        
                        if (!string.IsNullOrEmpty(remaining) && File.Exists(remaining)) src = File.ReadAllText(remaining);
                        else if (!string.IsNullOrEmpty(remaining) && File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), remaining))) src = File.ReadAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), remaining));
                        else src = remaining ?? string.Empty;
                    }

                    var toks = new List<Token>();
                    Lexer.AddTokens(src, toks);
                    var prog = Parser.ParseProgramFromTokens(toks, src);
                    if (prog != null)
                    {
                        var interp = new Interpreter();
                        interp.Run(prog);
                        Console.WriteLine("Interpreter variables:");
                        foreach (var kv in interp.Vars) Console.WriteLine($"{kv.Key} = {kv.Value}");
                    }
                }
                else
                {
                    string result = Lexer.RunCommand(input);
                    Console.WriteLine(result);
                }
            }
        }

        static void RunDiagnostics(string args)
        {
            try
            {
                var rel = "scripts/debug_project.sh";

                
                string? scriptPath = null;
                var probes = new List<string?> {
                    Directory.GetCurrentDirectory(),
                    AppContext.BaseDirectory,
                    Path.GetDirectoryName(System.Reflection.Assembly.GetEntryAssembly()?.Location ?? string.Empty)
                };

                foreach (var start in probes)
                {
                    var cur = start;
                    while (!string.IsNullOrEmpty(cur))
                    {
                        var cand = Path.Combine(cur, rel);
                        if (File.Exists(cand))
                        {
                            scriptPath = Path.GetFullPath(cand);
                            break;
                        }
                        var parent = Directory.GetParent(cur);
                        cur = parent?.FullName;
                    }
                    if (scriptPath != null) break;
                }

                if (scriptPath == null)
                {
                    Console.WriteLine($"Could not find {rel} from current locations.");
                    return;
                }

                var psi = new ProcessStartInfo
                {
                    FileName = "/bin/bash",
                    Arguments = '"' + scriptPath + '"' + (string.IsNullOrWhiteSpace(args) ? string.Empty : " " + args),
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(scriptPath) ?? Directory.GetCurrentDirectory()
                };

                using var proc = Process.Start(psi)!;
                if (proc == null)
                {
                    Console.WriteLine("Failed to start diagnostics script.");
                    return;
                }

                string outText = proc.StandardOutput.ReadToEnd();
                string errText = proc.StandardError.ReadToEnd();
                proc.WaitForExit();

                if (!string.IsNullOrEmpty(outText)) Console.WriteLine(outText);
                if (!string.IsNullOrEmpty(errText)) Console.WriteLine(errText);
                if (proc.ExitCode != 0) {
                    Console.WriteLine($"Diagnostics exit code: {proc.ExitCode}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error running diagnostics: {ex.Message}");
            }
        }

        static void HandleCommand(string input)
        {
            var trimmed = input.Trim();
            if (string.IsNullOrEmpty(trimmed)) return;

            string upperInput = trimmed.ToUpperInvariant();
            var allTokens = new List<Token>();

            
            if (upperInput == "DIAG" || upperInput.StartsWith("DIAG "))
            {
                string args = trimmed.Length > 4 ? trimmed.Substring(5).Trim() : string.Empty;
                RunDiagnostics(args);
                return;
            }

            if (upperInput.StartsWith("LXR-F ") || upperInput == "INSECT-F" || upperInput.StartsWith("INDEX-F "))
            {
                string? outPath = null;
                string cmdArg = trimmed;
                var outMarker = " --out ";
                int idx = trimmed.IndexOf(outMarker, StringComparison.OrdinalIgnoreCase);
                if (idx >= 0)
                {
                    cmdArg = trimmed.Substring(0, idx);
                    outPath = trimmed.Substring(idx + outMarker.Length).Trim();
                }

                
                string tail = cmdArg.Contains(' ') ? cmdArg.Substring(cmdArg.IndexOf(' ') + 1).Trim() : string.Empty;
                var parts = new List<string>(); var sb = new StringBuilder(); bool inQ = false;
                for (int i=0;i<tail.Length;i++) { char c = tail[i]; if (c=='"') { inQ=!inQ; continue; } if (char.IsWhiteSpace(c) && !inQ) { if (sb.Length>0) { parts.Add(sb.ToString()); sb.Clear(); } } else sb.Append(c); }
                if (sb.Length>0) parts.Add(sb.ToString());
                string remaining = null; var flags = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                for (int i=0;i<parts.Count;i++) { var p = parts[i]; if (string.Equals(p, "-fi", StringComparison.OrdinalIgnoreCase) && i+1<parts.Count) { flags["fi"] = parts[i+1]; i++; } else if (string.Equals(p, "-out", StringComparison.OrdinalIgnoreCase) && i+1<parts.Count) { flags["out"] = parts[i+1]; i++; } else { remaining = remaining == null ? p : remaining + " " + p; } }
                string inPath = flags.ContainsKey("fi") ? flags["fi"] : remaining;
                string outFile = flags.ContainsKey("out") ? flags["out"] : outPath;
                if (!string.IsNullOrEmpty(inPath) && File.Exists(inPath)) { var fileContents = File.ReadAllText(inPath); Lexer.AddTokens(fileContents, allTokens); }
                else if (!string.IsNullOrEmpty(inPath) && File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), inPath))) { var fileContents = File.ReadAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), inPath)); Lexer.AddTokens(fileContents, allTokens); }
                else { if (upperInput.StartsWith("LXR-F ")) Lexer.ProcessLxrInsect(remaining ?? string.Empty, upperInput, allTokens); }
                Parser.ParseTokens(allTokens, outFile);
                allTokens.Clear();
            }
            else if (upperInput.StartsWith("RUN-F "))
            {
                var tail = trimmed.Substring(6).Trim();
                
                var parts = new List<string>(); var sb = new System.Text.StringBuilder(); bool inQ = false;
                for (int i=0;i<tail.Length;i++) { char c = tail[i]; if (c=='"') { inQ=!inQ; continue; } if (char.IsWhiteSpace(c) && !inQ) { if (sb.Length>0) { parts.Add(sb.ToString()); sb.Clear(); } } else sb.Append(c); }
                if (sb.Length>0) parts.Add(sb.ToString());
                string remaining = null; var flags = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                for (int i=0;i<parts.Count;i++) { var p = parts[i]; if (string.Equals(p, "-fi", StringComparison.OrdinalIgnoreCase) && i+1<parts.Count) { flags["fi"] = parts[i+1]; i++; } else { remaining = remaining == null ? p : remaining + " " + p; } }
                string src;
                if (flags.ContainsKey("fi"))
                {
                    var fp = flags["fi"]!;
                    if (!File.Exists(fp)) fp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), fp);
                    if (File.Exists(fp)) src = File.ReadAllText(fp);
                    else src = remaining ?? string.Empty;
                }
                else
                {
                    
                    if (!string.IsNullOrEmpty(remaining) && File.Exists(remaining)) src = File.ReadAllText(remaining);
                    else if (!string.IsNullOrEmpty(remaining) && File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), remaining))) src = File.ReadAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), remaining));
                    else src = remaining ?? string.Empty;
                }

                var toks = new List<Token>();
                Lexer.AddTokens(src, toks);
                var prog = Parser.ParseProgramFromTokens(toks, src);
                if (prog != null)
                {
                    var interp = new Interpreter();
                    interp.Run(prog);
                    Console.WriteLine("Interpreter variables:");
                    foreach (var kv in interp.Vars) Console.WriteLine($"{kv.Key} = {kv.Value}");
                }
            }
            else
            {
                string result = Lexer.RunCommand(trimmed);
                Console.WriteLine(result);
            }
        }
    }
}