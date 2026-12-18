// Oh My Pi extension: a verdict command is never piped (DECISIONS 71).
//
// AGENTS.md said "never pipe a command whose exit status is the verdict"; B014's agents ran `dotnet test … | tail`
// 561 times and `make check | tail` 87 times anyway. For every bash call of every agent this asks
// tools/pipe_guard.py (stdlib Python, the tested decision) and blocks on its answer, which names the unpiped form.
// It is advice, not a boundary: no Python, a guard that does not run, or any exit other than 1 allows the call.
import { spawnSync } from "node:child_process";
import { existsSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const REPO = join(dirname(fileURLToPath(import.meta.url)), "..", "..");
const GUARD = join(REPO, "tools", "pipe_guard.py");
const VENV_PYTHON = join(REPO, ".venv", "bin", "python");

export default function pipeGuard(pi: any) {
  pi.on("tool_call", (event: any, ctx: any) => {
    if (String(event?.toolName ?? "") !== "bash") return undefined;
    const python = existsSync(VENV_PYTHON) ? VENV_PYTHON : "python3";
    const run = spawnSync(python, [GUARD], {
      cwd: REPO,
      input: JSON.stringify({ tool: "bash", input: event?.input ?? {}, cwd: ctx?.cwd ?? "" }),
      encoding: "utf8",
      timeout: 15000,
    });
    if (run.error || run.status !== 1 || !run.stdout) return undefined;
    return { block: true, reason: run.stdout.trim() };
  });
}
