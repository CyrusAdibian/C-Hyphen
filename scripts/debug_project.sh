
#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT_DIR"

mkdir -p logs
ts=$(date -u +"%Y%m%dT%H%M%SZ")
log="logs/Diagnostics.log"

echo "Diagnostics run: $ts" > "$log"

GREEN="\033[32m"
RED="\033[31m"
YELLOW="\033[33m"
RESET="\033[0m"

status_build=1
status_tests=1
status_sample1=1
status_sample2=1
status_sample3=1

run_step() {
  local name="$1"; shift
  echo "== $name ==" | tee -a "$log"
  if "$@" 2>&1 | tee -a "$log"; then
    printf "%b %s %bpassed!%b\n" "\xF0\x9F\x9F\xB2" "$name" "$GREEN" "$RESET"
    return 0
  else
    printf "%b %s %bfailed% b\n" "\xF0\x9F\x94\xB4" "$name" "$RED" "$RESET"
    return 1
  fi
}

echo "== Steps ==" | tee -a "$log"

if run_step "Build" dotnet build C-Hyphen.sln -clp:Summary; then status_build=0; else status_build=1; fi

if run_step "Tests" dotnet test C-Hyphen.sln -v minimal; then status_tests=0; else status_tests=1; fi

BIN="./bin/Debug/net9.0/C Hyphen"
if [ ! -x "$BIN" ]; then
  echo "Binary not found or not executable: $BIN" | tee -a "$log"
  printf "%b %s %bfailed%b\n" "\xF0\x9F\x94\xB4" "Binary" "$RED" "$RESET"
  exit 1
fi

run_and_log_repl() {
  local label="$1"; shift
  echo "== REPL Sample: $label ==" | tee -a "$log"
  if printf '%s' "$1" | "$BIN" 2>&1 | tee -a "$log"; then
    printf "🟢 %s passed!\n" "$label"
    return 0
  else
    printf "🔴 %s failed\n" "$label"
    return 1
  fi
}

if run_and_log_repl "assignment" $'RUN-F int x = 5; x = x + 1;\nEXIT\n'; then status_sample1=0; else status_sample1=1; fi
if run_and_log_repl "function call" $'RUN-F int add(int a,int b) { return a + b; } int r = add(2,3);\nEXIT\n'; then status_sample2=0; else status_sample2=1; fi
if run_and_log_repl "parser/function smoke" $'RUN-F int foo() { return 1; } int v = foo();\nEXIT\n'; then status_sample3=0; else status_sample3=1; fi

echo "" | tee -a "$log"
echo "Summary:" | tee -a "$log"
printf "  🟢 Build: %s\n" $( [ $status_build -eq 0 ] && echo passed || echo failed ) | tee -a "$log"
printf "  🟢 Tests: %s\n" $( [ $status_tests -eq 0 ] && echo passed || echo failed ) | tee -a "$log"
printf "  🟢 REPL assignment: %s\n" $( [ $status_sample1 -eq 0 ] && echo passed || echo failed ) | tee -a "$log"
printf "  🟢 REPL function call: %s\n" $( [ $status_sample2 -eq 0 ] && echo passed || echo failed ) | tee -a "$log"
printf "  🟢 REPL function smoke: %s\n" $( [ $status_sample3 -eq 0 ] && echo passed || echo failed ) | tee -a "$log"

echo "\nDiagnostics finished. Log: $log"

exit 0
