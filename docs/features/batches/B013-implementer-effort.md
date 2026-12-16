# B013 implementer effort stats (measured by the orchestrator)

Method: the implementer's own session transcript (`~/.omp/agent/sessions/-Code-Autonomics/<session>/<Agent>.jsonl`,
assistant messages; a turn "thought" when its content carries a `thinking` block). Falsifier sub-sessions are
excluded. Model: Swift-Qwen4-35B-A3B-GGUF; arg-implement locked at `high` (user commits 153b610, f0a9992); writers,
falsifiers and the reviewer run at `xhigh`.

| Session | Task(s) | Assistant turns | Share that thought | Longest run without thinking |
| :-- | :-- | :-- | :-- | :-- |
| M651impl | M6.51 (+ image round 4) | 111 | 100% | 0 |
| M652impl | M6.52 | 63 | 100% | 0 |
| M653impl | M6.53 | 59 | 100% | 0 |
| ThrottleGroupImpl | M6.54, M6.55, M6.83, M6.86 | 128 | 98% | 1 |
| M656impl | M6.56 | 83 | 100% | 0 |
| M657impl | M6.57 | 64 | 100% | 0 |
| M658impl | M6.58 | 40 | 100% | 0 |
| M659impl | M6.59 | 23 | 100% | 0 |
| M660impl | M6.60 | 55 | 87% | 1 |
| M661impl | M6.61 | 51 | 100% | 0 |
| M662impl | M6.62 | 75 | 100% | 0 |
| SyncGroupImpl | M6.63, M6.64, M6.65, M6.66 | 135 | 100% | 0 |
| M667impl | M6.67 | 71 | 100% | 0 |
| M668impl | M6.68 | 79 | 96% | 1 |
| M669impl | M6.69 | 97 | 100% | 0 |
| G7071impl | M6.70, M6.71 | 81 | 100% | 0 |
| G7273impl | M6.72, M6.73 | 61 | 100% | 0 |
| G7475impl | M6.74, M6.75 | 65 | 100% | 0 |
| M676impl | M6.76 | 63 | 100% | 0 |
| G7779impl | M6.77, M6.78, M6.79 | 149 | 100% | 0 |
| M680impl | M6.80 | 97 | 100% | 0 |

(continues per implementer session)