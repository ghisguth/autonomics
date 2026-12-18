#!/usr/bin/env python3
"""Block a verdict command whose exit status a pipe throws away (DECISIONS 71).

AGENTS.md said "never pipe a command whose exit status is the verdict", and every role on Oh My Pi did it anyway:
B014 ran `dotnet test … | tail` 561 times, `make check | tail` 87 times, unittest 75 times; B013 909 and 167. A pipe
reports the last command's status, so `make check 2>&1 | tail -5` exits 0 on a red gate. This hook makes the rule a
check: a verdict command anywhere but last in a pipeline is blocked, unless `set -o pipefail` came first.

Two callers, one decision:
- Oh My Pi, `.omp/extensions/pipe-guard.ts`, every agent: stdin {"tool", "input", "cwd"}; exit 1 blocks with the
  reason on stdout.
- Claude Code, a PreToolUse hook in `.claude/settings.json` (`--hook claude`): stdin {"tool_name", "tool_input"};
  exit 2 blocks with the reason on stderr.
Antigravity has no tool-call hook: there the AGENTS.md line stays prose. The guard is advice, not a boundary: input it
cannot read or a command it cannot parse is allowed. Standard library only.
"""
import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import falsifier_guard as shell  # the sibling module's quote-aware tokenizer, after the path insert

PIPES = {"|", "|&"}
SEPARATORS = {";", "&&", "||", "&", "\n", ";;", "(", ")"}
WRAPPERS = {"timeout", "nice", "nohup", "time", "command", "exec", "env", "gtimeout"}
MAKE_VERDICTS = re.compile(r"(?:check|check-task|check-batch|land|end-task|e2e|e2e-prod|visual|test(?:-[\w-]+)?)")
PYTHONS = re.compile(r"python(?:3(?:\.\d+)?)?")
ADVICE = ("Its exit status is the verdict and a pipe reports only the last command's. Run it unpiped: "
          "`<command> >\"$R/<name>.log\" 2>&1; echo \"exit $?\"` (or a file in your worktree), then read or grep the "
          "log; or put `set -o pipefail;` first. Long output is cut by the harness anyway (OMP keeps the whole of it "
          "as a local:// artifact).")


def words_of(segment):
    """The command words of one pipeline stage: redirections, assignments and wrappers like timeout left out."""
    words, i = [], 0
    while i < len(segment):
        word = segment[i]
        if word in shell.WRITE_REDIRECTS or word in shell.OTHER_REDIRECTS:
            if words and words[-1].isdigit():
                words.pop()
            i += 2
            continue
        words.append(word)
        i += 1
    while words and (re.fullmatch(r"[A-Za-z_][A-Za-z0-9_]*=.*", words[0]) or os.path.basename(words[0]) in WRAPPERS):
        head = os.path.basename(words.pop(0))
        while head in WRAPPERS and words and (words[0].startswith("-") or re.fullmatch(r"[\d.]+[smhd]?", words[0])):
            words.pop(0)
    return words


def verdict(words):
    """A short name for the verdict command these words run, or None."""
    if not words:
        return None
    name, args = os.path.basename(words[0]), words[1:]
    plain = [a for a in args if not a.startswith("-") and "=" not in a]
    if name in ("make", "gmake"):
        hit = next((t for t in plain if MAKE_VERDICTS.fullmatch(t)), None)
        return "make %s" % hit if hit else None
    if name == "dotnet" and plain[:1] == ["test"]:
        return "dotnet test"
    if name == "dotnet" and plain[:1] == ["format"] and "--verify-no-changes" in args:
        return "dotnet format --verify-no-changes"
    if PYTHONS.fullmatch(name):
        if any(args[i] == "-m" and args[i + 1] in ("unittest", "pytest") for i in range(len(args) - 1)):
            return "python -m unittest"
        if any(os.path.basename(a) == "check.py" for a in plain[:1]):
            return "tools/check.py"
        return None
    if name == "check.py":
        return "tools/check.py"
    if name == "npx" and plain[:1] == ["vitest"]:
        return "vitest"
    if name == "npm" and (plain[:1] == ["test"] or (plain[:1] == ["run"] and plain[1:2] and
                                                     plain[1].startswith("test"))):
        return "npm test"
    if name == "vitest":
        return "vitest"
    return None


def sets_pipefail(words):
    """True for `set -o pipefail` and its bundled forms (`set -euo pipefail`)."""
    return bool(words) and words[0] == "set" and any(re.fullmatch(r"-[a-zA-Z]*o", a) and b == "pipefail"
                                                     for a, b in zip(words[1:], words[2:], strict=False))


def pipelines(text):
    """[(stages, pipefail on)]: every pipeline of the command line as its stages' words, in order."""
    found, current, stage, pipefail = [], [], [], False

    def close():
        nonlocal current, pipefail
        stages_ = [s for s in current if s]
        if stages_:
            found.append((stages_, pipefail))
            pipefail = pipefail or (len(stages_) == 1 and sets_pipefail(stages_[0]))
        current = []

    for word in shell.tokens(text):
        if word in PIPES:
            current.append(stage)
            stage = []
        elif word in SEPARATORS or (word and set(word) <= set(";&|\n()")):
            current.append(stage)
            stage = []
            close()
        else:
            stage.append(word)
    current.append(stage)
    close()
    return found


def decide(command):
    """None when the command is allowed, else the reason it is blocked."""
    if not isinstance(command, str):
        return None
    try:
        found = pipelines(shell.strip_heredocs(command))
    except shell.BlockedError:
        return None
    for stages_, pipefail in found:
        for i, stage in enumerate(stages_):
            words = words_of(stage)
            name = verdict(words)
            if name and i < len(stages_) - 1 and not pipefail:
                return "pipe-guard: `%s` is piped. %s" % (name, ADVICE)
            if words and os.path.basename(words[0]) in shell.SHELLS and "-c" in words[:-1]:
                reason = decide(words[words.index("-c") + 1])
                if reason:
                    return reason
    return None


def main(argv=None):
    """Read one tool call on stdin and answer in the caller's convention; unreadable input is allowed."""
    argv = sys.argv[1:] if argv is None else argv
    claude = argv[:2] == ["--hook", "claude"]
    try:
        call = json.load(sys.stdin)
    except ValueError:
        return 0
    if not isinstance(call, dict):
        return 0
    tool = call.get("tool_name" if claude else "tool")
    tool_input = call.get("tool_input" if claude else "input")
    if str(tool).lower() != "bash" or not isinstance(tool_input, dict):
        return 0
    reason = decide(tool_input.get("command"))
    if reason is None:
        return 0
    if claude:
        sys.stderr.write(reason + "\n")
        return 2
    sys.stdout.write(reason + "\n")
    return 1


if __name__ == "__main__":
    sys.exit(main())
