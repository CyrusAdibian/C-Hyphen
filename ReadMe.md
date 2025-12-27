# C-Hyphen CLI Tool

This repo already includes the metadata to build an installable CLI as a .NET global tool (`PackAsTool`, `ToolCommandName` in `C Hyphen.csproj`). Build and install it without needing the repo at runtime:

1) Pack the tool  
```bash
./scripts/build_tool.sh
```
This produces `artifacts/c-hyphen.*.nupkg`.

2) Install locally (global tool)  
```bash
dotnet tool install --global c-hyphen --add-source ./artifacts
```

3) Use it anywhere  
```bash
c-hyphen --run "run-f println(\"hi from tool\");"
```

To update, rerun the pack step (bump version in `C Hyphen.csproj` if needed) and then:  
```bash
dotnet tool update --global c-hyphen --add-source ./artifacts
```
