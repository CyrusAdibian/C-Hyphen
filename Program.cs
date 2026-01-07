using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Runtime.InteropServices;

namespace C_Hyphen
{
    public partial class Program
    {
        private static readonly string ProjectRoot = ResolveProjectRoot();
        private static readonly string LogsDir = Path.Combine(ProjectRoot, "logs");
        private static readonly string MainLogPath = Path.Combine(LogsDir, "Main.log");
        private static Interpreter? _sharedInterpreter;
        private static bool _adiInitialized;
        public static void Main(string[] args)
        {
            EnsureAdoptIntelligenceInitialized();
            EnsureLogDirectory();
            Log($"=== Start {DateTime.Now:O} args=[{string.Join(" ", args ?? Array.Empty<string>())}] ===");

            
            if (args != null && args.Length >= 2 && (args[0] == "--run" || args[0] == "-r"))
            {
                var input = string.Join(" ", args, 1, args.Length - 1).Trim();
                if (input == "-") input = "run-f -";
                if (!string.IsNullOrEmpty(input))
                {
                    try
                    {
                        HandleCommand(input, useSharedInterpreter: input.TrimStart().StartsWith("run-f", StringComparison.OrdinalIgnoreCase));
                    }
                    catch (ParseException pe)
                    {
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine($"\n\n{pe.ToString()}\n");
                        Console.ResetColor();
                    }
                    catch (RuntimeException re)
                    {
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine($"\n\n{re.ToString()}\n");
                        Console.ResetColor();
                    }
                    catch (Exception ex)
                    {
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine($"\n\nUnexpected error: {ex.Message}\n");
                        Console.ResetColor();
                    }
                }
                return; 
            }
            if (args != null && args.Length >= 1 && string.Equals(args[0], "--run-stdin", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var stdin = Console.In.ReadToEnd();
                    if (!string.IsNullOrWhiteSpace(stdin))
                    {
                        HandleCommand("run-f " + stdin);
                    }
                }
                catch (Exception ex)
                {
                    PrintError(ex);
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
                Log($"cmd: {input}");

                string upperInput = input.ToUpperInvariant();
                if (upperInput == "EXIT" || upperInput == "QUIT") break;
                if (upperInput == "HELP" || upperInput == "-H" || upperInput == "--HELP" || upperInput == "C-HELP")
                {
                    PrintHelp();
                    continue;
                }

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
                    var parts = SplitArgsPreserveQuotes(tail);
                    string? remaining = null;
                    for (int i=0;i<parts.Count;i++)
                    {
                        var p = parts[i];
                        if (string.Equals(p, "-fi", StringComparison.OrdinalIgnoreCase) && i+1<parts.Count) { flags["fi"] = parts[i+1]; i++; }
                        else if (string.Equals(p, "-out", StringComparison.OrdinalIgnoreCase) && i+1<parts.Count) { flags["out"] = parts[i+1]; i++; }
                        else { remaining = remaining == null ? p : remaining + " " + p; }
                    }
                    string? inPath = null;
                    if (flags.ContainsKey("fi")) inPath = flags["fi"];
                    else if (!string.IsNullOrEmpty(remaining)) inPath = remaining.Trim();
                    string? outFile = flags.ContainsKey("out") ? flags["out"] : outPath;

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
                else if (upperInput.StartsWith("RUN-F ") || upperInput.StartsWith("UN-F "))
                {
                    int spaceIdx = input.IndexOf(' ');
                    var tail = spaceIdx >= 0 ? input.Substring(spaceIdx + 1).Trim() : string.Empty;
                    
                var parts = SplitArgsPreserveQuotes(tail);
                string? remaining = null; var flags = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                for (int i=0;i<parts.Count;i++) { var p = parts[i]; if (string.Equals(p, "-fi", StringComparison.OrdinalIgnoreCase) && i+1<parts.Count) { flags["fi"] = parts[i+1]; i++; } else { remaining = remaining == null ? p : remaining + " " + p; } }
                string src;
                string? includeBase = null;
                if (flags.ContainsKey("fi"))
                {
                    var fpRaw = Unquote(flags["fi"]!);
                    if (fpRaw == "-") src = Console.In.ReadToEnd();
                    else
                    {
                        var fp = ExpandPath(fpRaw);
                        if (!File.Exists(fp))
                        {
                            Console.WriteLine($"run-f: file not found: {flags["fi"]}");
                            Log($"run-f: file not found: {flags["fi"]}");
                            continue;
                        }
                        src = File.ReadAllText(fp);
                        includeBase = Path.GetDirectoryName(Path.GetFullPath(fp));
                    }
                }
                else
                {
                    
                    if (IsInputFunction(remaining)) src = ReadInputFromConsole();
                    else if (remaining == "-") src = Console.In.ReadToEnd();
                    else if (!string.IsNullOrEmpty(remaining) && File.Exists(remaining)) { src = File.ReadAllText(remaining); includeBase = Path.GetDirectoryName(Path.GetFullPath(remaining)); }
                    else if (!string.IsNullOrEmpty(remaining) && File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), remaining))) { var full = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), remaining); src = File.ReadAllText(full); includeBase = Path.GetDirectoryName(Path.GetFullPath(full)); }
                        else src = remaining ?? string.Empty;
                    }
                src = PreprocessIncludes(src, includeBase);

                var toks = new List<Token>();
                Lexer.AddTokens(src, toks);
                try
                {
                    RunFromBinaryTokens(toks, src, useSharedInterpreter: true);
                }
                catch (ParseException pe) { PrintError(pe, src); return; }
                catch (RuntimeException re) { PrintError(re, src); return; }
                catch (Exception ex) { PrintError(ex, src); return; }
                }
                else if (upperInput.StartsWith("RUN-BC "))
                {
                    var path = input.Substring(7).Trim();
                    if (string.IsNullOrEmpty(path))
                    {
                        Console.WriteLine("RUN-BC requires a path to a bytecode file.");
                        continue;
                    }

                    var fullPath = path;
                    if (!File.Exists(fullPath))
                    {
                        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                        var candidate = Path.Combine(home, path);
                        if (File.Exists(candidate)) fullPath = candidate;
                    }
                    if (!File.Exists(fullPath))
                    {
                        Console.WriteLine($"Bytecode file not found: {path}");
                        continue;
                    }

                    try
                    {
                        var toks = BinaryCodec.LoadTokens(fullPath);
                        var prog = Parser.ParseProgramFromTokens(toks);
                        if (prog != null)
                        {
                            var interp = new Interpreter();
                            interp.Run(prog);
                            var hasVars = interp.Vars.Any(kv => !string.IsNullOrEmpty(kv.Key));
                            if (hasVars)
                            {
                                Console.ForegroundColor = ConsoleColor.DarkMagenta;
                                Console.WriteLine("\n*** Interpreter variables ***");
                                foreach (var kv in interp.Vars)
                                {
                                    if (!string.IsNullOrEmpty(kv.Key)) Console.WriteLine($"{kv.Key} = {kv.Value}");
                                }
                                Console.WriteLine();
                            }
                        }
                    }
                    catch (ParseException pe) { PrintError(pe); }
                    catch (RuntimeException re) { PrintError(re); }
                    catch (Exception ex)
                    {
                        PrintError(ex);
                    }
                }
                else if (upperInput.StartsWith("RUN-ASM "))
                {
                    var tail = input.Substring(8).Trim();
                    RunArmAssembly(tail);
                }
                else if (upperInput.StartsWith("ASM-F "))
                {
                    var tail = input.Substring(6).Trim();
                    EmitArmAssembly(tail);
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

        static void HandleCommand(string input, bool useSharedInterpreter = false)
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
                var parts = SplitArgsPreserveQuotes(tail);
                string? remaining = null; var flags = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                for (int i=0;i<parts.Count;i++) { var p = parts[i]; if (string.Equals(p, "-fi", StringComparison.OrdinalIgnoreCase) && i+1<parts.Count) { flags["fi"] = parts[i+1]; i++; } else if (string.Equals(p, "-out", StringComparison.OrdinalIgnoreCase) && i+1<parts.Count) { flags["out"] = parts[i+1]; i++; } else { remaining = remaining == null ? p : remaining + " " + p; } }
                string? inPath = flags.ContainsKey("fi") ? flags["fi"] : remaining;
                string? outFile = flags.ContainsKey("out") ? flags["out"] : outPath;
                if (!string.IsNullOrEmpty(inPath) && File.Exists(inPath)) { var fileContents = File.ReadAllText(inPath); Lexer.AddTokens(fileContents, allTokens); }
                else if (!string.IsNullOrEmpty(inPath) && File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), inPath))) { var fileContents = File.ReadAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), inPath)); Lexer.AddTokens(fileContents, allTokens); }
                else { if (upperInput.StartsWith("LXR-F ")) Lexer.ProcessLxrInsect(remaining ?? string.Empty, upperInput, allTokens); }
                Parser.ParseTokens(allTokens, outFile);
                allTokens.Clear();
            }
            else if (upperInput.StartsWith("RUN-F ") || upperInput.StartsWith("UN-F "))
            {
                int spaceIdx = trimmed.IndexOf(' ');
                var tail = spaceIdx >= 0 ? trimmed.Substring(spaceIdx + 1).Trim() : string.Empty;
                
                var parts = SplitArgsPreserveQuotes(tail);
                string? remaining = null; var flags = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                for (int i=0;i<parts.Count;i++) { var p = parts[i]; if (string.Equals(p, "-fi", StringComparison.OrdinalIgnoreCase) && i+1<parts.Count) { flags["fi"] = parts[i+1]; i++; } else { remaining = remaining == null ? p : remaining + " " + p; } }
                string src;
                string? includeBase = null;
                if (flags.ContainsKey("fi"))
                {
                    var fpRaw = Unquote(flags["fi"]!);
                    if (fpRaw == "-")
                    {
                        src = Console.In.ReadToEnd();
                    }
                    else
                    {
                        var fp = ExpandPath(fpRaw);
                        if (!File.Exists(fp))
                        {
                            Console.WriteLine($"run-f: file not found: {flags["fi"]}");
                            Log($"run-f: file not found: {flags["fi"]}");
                            return;
                        }
                        src = File.ReadAllText(fp);
                        includeBase = Path.GetDirectoryName(Path.GetFullPath(fp));
                    }
                }
                else
                {
                    
                    if (IsInputFunction(remaining)) src = ReadInputFromConsole();
                    else if (remaining == "-") src = Console.In.ReadToEnd();
                    else if (!string.IsNullOrEmpty(remaining) && File.Exists(remaining)) { src = File.ReadAllText(remaining); includeBase = Path.GetDirectoryName(Path.GetFullPath(remaining)); }
                    else if (!string.IsNullOrEmpty(remaining) && File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), remaining))) 
                    { var full = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), remaining); src = File.ReadAllText(full); includeBase = Path.GetDirectoryName(Path.GetFullPath(full)); }
                    else src = remaining ?? string.Empty;
                }
                src = PreprocessIncludes(src, includeBase);

                var toks = new List<Token>();
                Lexer.AddTokens(src, toks);
                try
                {
                    RunFromBinaryTokens(toks, src, useSharedInterpreter: true);
                }
                catch (ParseException pe) { PrintError(pe, src); }
                catch (RuntimeException re) { PrintError(re, src); }
                catch (Exception ex) { PrintError(ex, src); }
                }
                else if (upperInput.StartsWith("RUN-BC "))
                {
                    var path = trimmed.Substring(7).Trim();
                    if (string.IsNullOrEmpty(path))
                {
                    Console.WriteLine("RUN-BC requires a path to a bytecode file.");
                    return;
                }

                var fullPath = path;
                if (!File.Exists(fullPath))
                {
                    var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    var candidate = Path.Combine(home, path);
                    if (File.Exists(candidate)) fullPath = candidate;
                }
                if (!File.Exists(fullPath))
                {
                    Console.WriteLine($"Bytecode file not found: {path}");
                    return;
                }

                try
                {
                    var toks = BinaryCodec.LoadTokens(fullPath);
                    var prog = Parser.ParseProgramFromTokens(toks);
                    if (prog != null)
                    {
                        var interp = new Interpreter();

                        interp.Run(prog);
                        var hasVars = interp.Vars.Any(kv => !string.IsNullOrEmpty(kv.Key));
                        if (hasVars)
                        {
                            Console.ForegroundColor = ConsoleColor.DarkMagenta;
                            Console.WriteLine("\n\n*** Interpreter variables ***");
                            foreach (var kv in interp.Vars)
                            {
                                if (!string.IsNullOrEmpty(kv.Key)) Console.WriteLine($"{kv.Key} = {kv.Value}");
                            }
                            Console.WriteLine();
                        }
                    }
                }
                catch (ParseException pe) { PrintError(pe); return; }
                catch (RuntimeException re) { PrintError(re); return; }
                catch (Exception ex)
                {
                    PrintError(ex);
                }
            }
            else if (upperInput.StartsWith("RUN-ASM "))
            {
                var tail = trimmed.Substring(8).Trim();
                RunArmAssembly(tail);
            }
            else if (upperInput.StartsWith("ASM-F "))
            {
                var tail = trimmed.Substring(6).Trim();
                EmitArmAssembly(tail);
            }
            else if (upperInput.StartsWith("IR-F "))
            {
                var tail = trimmed.Substring(5).Trim();
                var src = tail;
                if (!string.IsNullOrEmpty(tail) && File.Exists(tail)) src = File.ReadAllText(tail);
                var toks = new List<Token>();
                Lexer.AddTokens(src, toks);
                var prog = Parser.ParseProgramFromTokens(toks, src);
                if (prog != null)
                {
                    var lowerer = new C_Hyphen.Codegen.IRLowerer("main");
                    var ir = lowerer.Lower(prog);
                    var alloc = new C_Hyphen.Codegen.LinearScanAllocator().Allocate(ir);
                    var asm = C_Hyphen.Codegen.CodegenArm64.Emit(ir, alloc);
                    Console.WriteLine(asm);
                }
            }
            else if (upperInput.StartsWith("CS-F "))
            {
                var tail = trimmed.Substring(5).Trim();
                EmitCSharp(tail);
            }
            else if (upperInput == "HELP" || upperInput == "--HELP" || upperInput == "-H")
            {
                PrintHelp();
            }
            else
            {
                string result = Lexer.RunCommand(trimmed);
                Console.WriteLine(result);
            }
            if (upperInput == "RUN-STDIN")
            {
                try
                {
                    var stdin = Console.In.ReadToEnd();
                    if (!string.IsNullOrWhiteSpace(stdin))
                    {
                        HandleCommand("run-f " + stdin);
                    }
                }
                catch (Exception ex)
                {
                    PrintError(ex);
                }
            }
        }

        static void EmitArmAssembly(string tail)
        {
            var parts = SplitArgsPreserveQuotes(tail);
            string? remaining = null;
            string? fileArg = null;
            string? outArg = null;
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                if (string.Equals(p, "-fi", StringComparison.OrdinalIgnoreCase) && i + 1 < parts.Count)
                {
                    fileArg = parts[++i];
                }
                else if (string.Equals(p, "-out", StringComparison.OrdinalIgnoreCase) && i + 1 < parts.Count)
                {
                    outArg = parts[++i];
                }
                else
                {
                    remaining = remaining == null ? p : remaining + " " + p;
                }
            }

            string src;
            if (!string.IsNullOrEmpty(fileArg))
            {
                var fp = ExpandPath(Unquote(fileArg));
                if (!File.Exists(fp))
                {
                    Console.WriteLine($"asm-f: file not found: {fileArg}");
                    Log($"asm-f: file not found: {fileArg}");
                    return;
                }
                src = File.ReadAllText(fp);
            }
            else
            {
                if (!string.IsNullOrEmpty(remaining) && File.Exists(remaining)) src = File.ReadAllText(remaining);
                else if (!string.IsNullOrEmpty(remaining) && File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), remaining))) src = File.ReadAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), remaining));
                else src = remaining ?? string.Empty;
            }

            try
            {
                var toks = new List<Token>();
                Lexer.AddTokens(src, toks);
                var prog = Parser.ParseProgramFromTokens(toks, src);
                if (prog == null) return;

                var lowerer = new C_Hyphen.Codegen.IRLowerer("main");
                var ir = lowerer.Lower(prog);
                var alloc = new C_Hyphen.Codegen.LinearScanAllocator().Allocate(ir);
                var asm = C_Hyphen.Codegen.CodegenArm64.Emit(ir, alloc);

                if (!string.IsNullOrEmpty(outArg))
                {
                    var outPath = ExpandPath(Unquote(outArg));
                    File.WriteAllText(outPath, asm);
                    Console.WriteLine($"asm-f: wrote ARM64 assembly to {outPath}");
                }
                else
                {
                    Console.WriteLine(asm);
                }
            }
            catch (ParseException pe) { PrintError(pe, src); }
            catch (RuntimeException re) { PrintError(re, src); }
            catch (Exception ex) { PrintError(ex, src); }
        }

        static void EmitCSharp(string tail)
        {
            var parts = SplitArgsPreserveQuotes(tail);
            string? remaining = null;
            string? fileArg = null;
            string? outArg = null;
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                if (string.Equals(p, "-fi", StringComparison.OrdinalIgnoreCase) && i + 1 < parts.Count)
                {
                    fileArg = parts[++i];
                }
                else if (string.Equals(p, "-out", StringComparison.OrdinalIgnoreCase) && i + 1 < parts.Count)
                {
                    outArg = parts[++i];
                }
                else
                {
                    remaining = remaining == null ? p : remaining + " " + p;
                }
            }

            string src;
            if (!string.IsNullOrEmpty(fileArg))
            {
                var fp = ExpandPath(Unquote(fileArg));
                if (!File.Exists(fp))
                {
                    Console.WriteLine($"cs-f: file not found: {fileArg}");
                    Log($"cs-f: file not found: {fileArg}");
                    return;
                }
                src = File.ReadAllText(fp);
            }
            else
            {
                if (!string.IsNullOrEmpty(remaining) && File.Exists(remaining)) src = File.ReadAllText(remaining);
                else if (!string.IsNullOrEmpty(remaining) && File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), remaining))) src = File.ReadAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), remaining));
                else src = remaining ?? string.Empty;
            }

            try
            {
                var toks = new List<Token>();
                Lexer.AddTokens(src, toks);
                var prog = Parser.ParseProgramFromTokens(toks, src);
                if (prog == null) return;

                var transpiler = new C_Hyphen.Codegen.CSharpTranspiler();
                var cs = transpiler.Emit(prog);

                if (!string.IsNullOrEmpty(outArg))
                {
                    var outPath = ExpandPath(Unquote(outArg));
                    File.WriteAllText(outPath, cs);
                    Console.WriteLine($"cs-f: wrote C# to {outPath}");
                }
                else
                {
                    Console.WriteLine(cs);
                }
            }
            catch (ParseException pe) { PrintError(pe, src); }
            catch (RuntimeException re) { PrintError(re, src); }
            catch (Exception ex) { PrintError(ex, src); }
        }

        static (int ExitCode, string StdOut, string StdErr) RunProcess(string fileName, string arguments, string? workingDirectory = null)
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            if (!string.IsNullOrEmpty(workingDirectory)) psi.WorkingDirectory = workingDirectory;

            using var proc = Process.Start(psi);
            if (proc == null) return (-1, string.Empty, "failed to start process");

            string stdout = proc.StandardOutput.ReadToEnd();
            string stderr = proc.StandardError.ReadToEnd();
            proc.WaitForExit();
            return (proc.ExitCode, stdout, stderr);
        }

        static string NormalizeAsmInput(string text)
        {
            var s = Unquote(text.Trim());
            s = s.Replace("\\n", "\n").Replace("\\t", "\t");
            return s;
        }

        static void RunArmAssembly(string tail)
        {
            var parts = SplitArgsPreserveQuotes(tail);
            string? remaining = null;
            string? fileArg = null;
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                if (string.Equals(p, "-fi", StringComparison.OrdinalIgnoreCase) && i + 1 < parts.Count)
                {
                    fileArg = parts[++i];
                }
                else
                {
                    remaining = remaining == null ? p : remaining + " " + p;
                }
            }

            string src;
            if (!string.IsNullOrEmpty(fileArg))
            {
                var fp = ExpandPath(Unquote(fileArg));
                if (!File.Exists(fp))
                {
                    Console.WriteLine($"run-asm: file not found: {fileArg}");
                    Log($"run-asm: file not found: {fileArg}");
                    return;
                }
                src = File.ReadAllText(fp);
            }
            else
            {
                if (!string.IsNullOrEmpty(remaining) && File.Exists(remaining)) src = File.ReadAllText(remaining);
                else if (!string.IsNullOrEmpty(remaining) && File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), remaining))) src = File.ReadAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), remaining));
                else src = remaining ?? string.Empty;
            }

            src = NormalizeAsmInput(src);

            if (string.IsNullOrWhiteSpace(src))
            {
                Console.WriteLine("run-asm: no assembly input provided");
                return;
            }

            var tempDir = Path.Combine(Path.GetTempPath(), "c_hyphen_asm");
            try { Directory.CreateDirectory(tempDir); } catch { }

            var asmPath = Path.Combine(tempDir, $"snippet_{Guid.NewGuid():N}.s");
            var exePath = Path.Combine(tempDir, $"snippet_{Guid.NewGuid():N}" + (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? ".exe" : string.Empty));

            try
            {
                File.WriteAllText(asmPath, src);
                var compile = RunProcess("clang", $"-o \"{exePath}\" \"{asmPath}\"");
                if (compile.ExitCode != 0)
                {
                    Console.WriteLine("run-asm: assembly failed");
                    if (!string.IsNullOrEmpty(compile.StdOut)) Console.WriteLine(compile.StdOut);
                    if (!string.IsNullOrEmpty(compile.StdErr)) Console.WriteLine(compile.StdErr);
                    return;
                }

                var run = RunProcess(exePath, string.Empty);
                if (run.ExitCode != 0)
                {
                    Console.WriteLine($"run-asm: program exited with code {run.ExitCode}");
                    if (!string.IsNullOrEmpty(run.StdOut)) Console.WriteLine(run.StdOut);
                    if (!string.IsNullOrEmpty(run.StdErr)) Console.WriteLine(run.StdErr);
                    return;
                }

                if (!string.IsNullOrEmpty(run.StdOut)) Console.WriteLine(run.StdOut);
                if (!string.IsNullOrEmpty(run.StdErr)) Console.WriteLine(run.StdErr);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"run-asm: {ex.Message}");
                Log($"run-asm: {ex}");
            }
            finally
            {
                try { if (File.Exists(asmPath)) File.Delete(asmPath); } catch { }
                try { if (File.Exists(exePath)) File.Delete(exePath); } catch { }
            }
        }

        static void PrintError(Exception ex, string? source = null)
        {
            Log($"error: {ex.GetType().Name} {ex.Message}");
            Console.ForegroundColor = ConsoleColor.Red;
            switch (ex)
            {
                case ParseException pe:
                    Console.WriteLine(pe.ToString());
                    PrintSourceLine(source, pe.Line, pe.Column);
                    break;
                case RuntimeException re:
                    Console.WriteLine(re.ToString());
                    PrintSourceLine(source, re.Line, re.Column);
                    break;
                default:
                    Console.WriteLine($"Unexpected error: {ex.Message}");
                    break;
            }
            MvJsonError(ex, source);
            TryRunAdoptIntelligence();
            Console.ResetColor();
        }

        static void MvJsonError(Exception ex, string? source)
        {
            int line = 0, column = 0, endLine = 0, endColumn = 0;
            string kind = "error";
            string message = ex.Message;
            string type = ex.GetType().Name;
            if (ex is ParseException pe)
            {
                line = pe.Line;
                column = pe.Column;
                endLine = pe.EndLine;
                endColumn = pe.EndColumn;
                kind = "parse";
            }
            else if (ex is RuntimeException re)
            {
                line = re.Line;
                column = re.Column;
                endLine = re.EndLine;
                endColumn = re.EndColumn;
                kind = "runtime";
            }

            string? snippet = null;
            if (!string.IsNullOrEmpty(source) && line > 0)
            {
                var lines = source.Replace("\r", "").Split('\n');
                var idx = line - 1;
                if (idx >= 0 && idx < lines.Length) snippet = lines[idx];
            }

            var payload = new
            {
                type,
                kind,
                message,
                line,
                column,
                endLine,
                endColumn,
                snippet,
                source
            };
            var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = false });

            try
            {
                var errPath = Path.Combine(ProjectRoot, "src", "ExeptErr.json");
                var dir = Path.GetDirectoryName(errPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(errPath, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }

        static void TryRunAdoptIntelligence()
        {
            try
            {
                EnsureAdoptIntelligenceInitialized();
                Core_AdI.RunAsync().GetAwaiter().GetResult();
            }
            catch(Exception ex)
            {
                System.Console.WriteLine(ex.Message.ToString());
            }
        }
        static void EnsureAdoptIntelligenceInitialized()
        {
            if (_adiInitialized) return;
            Core_AdI.InitDefaults();
            _adiInitialized = true;
        }

        static void PrintSourceLine(string? source, int line, int column)
        {
            if (string.IsNullOrEmpty(source) || line <= 0) return;
            var lines = source.Replace("\r", "").Split('\n');
            var idx = line - 1;
            if (idx < 0 || idx >= lines.Length) return;
            var text = lines[idx];
            Console.WriteLine(text);
            int caret = Math.Max(0, Math.Min(column - 1, text.Length));
            Console.WriteLine(new string(' ', caret) + "^");
        }

        static void PrintHelp()
        {
            Console.WriteLine("\nC-HYPHEN COMMANDS:\n");
            Console.WriteLine("  run-f <code>               - Run inline C_Hyphen code");
            Console.WriteLine("  un-f <code>               - Alias for run-f");
            Console.WriteLine("  run-f -fi <file>           - Run code from file");
            Console.WriteLine("  run-f Input()              - Prompt for code via console until Ctrl+D/Z");
            Console.WriteLine("  run-bc <file>              - Run precompiled bytecode (.bc)");
            Console.WriteLine("  run-asm <asm|file>         - Assemble + run raw ARM64 assembly");
            Console.WriteLine("  asm-f <code|file> [-out p] - Emit ARM64 assembly (optionally write to file)");
            Console.WriteLine("  ir-f <code|file>           - Emit ARM64 assembly for code");
            Console.WriteLine("  cs-f <code|file> [-out p]  - Emit C# source (transpiler preview)");
            Console.WriteLine("  lxr-f/index-f/insect-f     - Lexer/parse commands with optional --out");
            Console.WriteLine("  using/import \"file\"        - Import and execute another file");
            Console.WriteLine("  diag [args]                - Run diagnostics script");
            Console.WriteLine("  help/-h/--help             - Show this help");
            Console.WriteLine("  exit/quit                  - Leave REPL\n");
        }

        static List<string> SplitArgsPreserveQuotes(string input)
        {
            var parts = new List<string>();
            var sb = new StringBuilder();
            bool inQuotes = false;
            char quoteChar = '\0';

            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (c == '"' || c == '\'')
                {
                    if (!inQuotes)
                    {
                        inQuotes = true;
                        quoteChar = c;
                        sb.Append(c);
                        continue;
                    }
                    if (quoteChar == c)
                    {
                        inQuotes = false;
                        quoteChar = '\0';
                        sb.Append(c);
                        continue;
                    }
                }

                if (char.IsWhiteSpace(c) && !inQuotes)
                {
                    if (sb.Length > 0)
                    {
                        parts.Add(sb.ToString());
                        sb.Clear();
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }

            if (sb.Length > 0) parts.Add(sb.ToString());
            return parts;
        }

        static string ExpandPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            if (path == "~") return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (path.StartsWith("~/") || path.StartsWith("~\\"))
            {
                var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                return Path.Combine(home, path.Substring(2));
            }
            return path;
        }

        public static string ResolveProjectRoot()
        {
            bool LooksLikeRoot(string dir)
            {
                var csproj = Path.Combine(dir, "C Hyphen.csproj");
                var sln = Path.Combine(dir, "C-Hyphen.sln");
                return File.Exists(csproj) || File.Exists(sln);
            }

            string? ProbeUp(string start)
            {
                var dir = start;
                while (!string.IsNullOrEmpty(dir))
                {
                    if (LooksLikeRoot(dir)) return dir;
                    var parent = Directory.GetParent(dir);
                    if (parent == null) break;
                    dir = parent.FullName;
                }
                return null;
            }

            var cwd = Directory.GetCurrentDirectory();
            var baseDir = AppContext.BaseDirectory ?? cwd;
            return ProbeUp(cwd) ?? ProbeUp(baseDir) ?? cwd;
        }

        static string Unquote(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            if ((s.StartsWith("\"") && s.EndsWith("\"")) || (s.StartsWith("'") && s.EndsWith("'")))
                return s.Substring(1, s.Length - 2);
            return s;
        }

        static bool IsInputFunction(string? text)
        {
            return !string.IsNullOrEmpty(text) && text.Trim().Equals("INPUT()", StringComparison.OrdinalIgnoreCase);
        }

        static string ReadInputFromConsole()
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Input(): enter code, then press Ctrl+D (Ctrl+Z on Windows) when done.");
            Console.ResetColor();
            return Console.In.ReadToEnd();
        }

        static string PreprocessIncludes(string src, string? baseDir = null, HashSet<string>? seen = null)
        {
            if (string.IsNullOrEmpty(src)) return src;
            baseDir ??= Directory.GetCurrentDirectory();
            seen ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var sb = new StringBuilder();
            var lines = src.Replace("\r", "").Split('\n');
            foreach (var line in lines)
            {
                var trimmed = line.TrimStart();
                if (trimmed.StartsWith("#Include", StringComparison.OrdinalIgnoreCase))
                {
                    var arg = trimmed.Substring(8).Trim();
                    if (arg.Length == 0) continue;
                    var pathToken = arg;
                    if (pathToken.StartsWith("<") && pathToken.EndsWith(">") && pathToken.Length > 2)
                    {
                        pathToken = pathToken.Substring(1, pathToken.Length - 2);
                    }
                    else
                    {
                        pathToken = Unquote(pathToken);
                    }
                    var candidate = ExpandPath(pathToken);
                    if (!Path.IsPathRooted(candidate)) candidate = Path.Combine(baseDir, candidate);
                    candidate = Path.GetFullPath(candidate);
                    if (seen.Contains(candidate))
                    {
                        Log($"#Include skipped (circular): {candidate}");
                        continue;
                    }
                    if (!File.Exists(candidate))
                    {
                        Log($"#Include not found: {candidate}");
                        sb.AppendLine(line);
                        continue;
                    }
                    seen.Add(candidate);
                    var included = File.ReadAllText(candidate);
                    var processed = PreprocessIncludes(included, Path.GetDirectoryName(candidate) ?? baseDir, seen);
                    sb.AppendLine(processed);
                    continue;
                }
                sb.AppendLine(line);
            }
            return sb.ToString();
        }

        static void EnsureLogDirectory()
        {
            try
            {
                if (!Directory.Exists(LogsDir)) Directory.CreateDirectory(LogsDir);
            }
            catch { }
        }

        static void Log(string message)
        {
            try
            {
                EnsureLogDirectory();
                File.AppendAllText(MainLogPath, $"[{DateTime.Now:O}] {message}{Environment.NewLine}");
            }
            catch { }
        }

        static void RunFromBinaryTokens(List<Token> toks, string? source = null, bool useSharedInterpreter = false)
        {
            var tempPath = Path.Combine(Path.GetTempPath(), $"c_hyphen_{Guid.NewGuid():N}.bc");
            try
            {
                try
                {
                    BinaryCodec.WriteTokens(tempPath, toks);
                    var loaded = BinaryCodec.LoadTokens(tempPath);
                    RunProgramFromTokens(loaded, source, useSharedInterpreter);
                }
                catch (IOException)
                {
                    
                    RunProgramFromTokens(toks, source, useSharedInterpreter);
                }
            }
            finally
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            }
        }

        static void RunProgramFromTokens(List<Token> toks, string? source, bool useSharedInterpreter)
        {
            var prog = Parser.ParseProgramFromTokens(toks, source);
            if (prog != null)
            {
                Interpreter interp;
                if (useSharedInterpreter)
                {
                    _sharedInterpreter ??= new Interpreter();
                    interp = _sharedInterpreter;
                }
                else
                {
                    interp = new Interpreter(source);
                }

                interp.Run(prog);
                var hasVars = interp.Vars.Any(kv => !string.IsNullOrEmpty(kv.Key));
                if (hasVars)
                {
                    Console.ForegroundColor = ConsoleColor.DarkMagenta;
                    Console.WriteLine("\n\n*** Interpreter variables ***");
                    foreach (var kv in interp.Vars)
                    {
                        if (!string.IsNullOrEmpty(kv.Key)) Console.WriteLine($"{kv.Key} = {kv.Value}");
                    }
                    Console.WriteLine();
                }
            }
        }
    }
}
