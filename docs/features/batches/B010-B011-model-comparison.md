# Model comparison: Swift-Qwen4-35B-A3B (B010) vs unsloth Qwen4-35B-A3B (B011)

Written by the architect on 2026-12-14 from the Oh My Pi session logs of both batches (every model request's
`usage`, `duration` and `ttft`). Same machine and model server, every agent at `xhigh`. B010 ran on
`ukisai/Swift-Qwen4-35B-A3B-GGUF:Q8_K_XL`, B011 on `unsloth/Qwen4-35B-A3B-GGUF:UD-Q8_K_XL`. A unit is one
implementer session plus its falsifier sessions; brief and review sessions are left out.

## Headline
Swift is not faster per token: decode 84 vs 81 tok/s, prefill 689 vs 684 tok/s, mean time to first token 1.37 vs
1.42 s. It finishes a task about 2.2x faster because it reasons about 3.4x less.

## Per unit (mean)

| | Swift (B010, 13 units) | unsloth (B011, 14 units) | unsloth / Swift |
| :-- | --: | --: | --: |
| Model requests | 114 | 163 | 1.4x |
| Output tokens | 78,544 | 214,717 | 2.7x |
| of which reasoning | 48,774 (62%) | 168,226 (78%) | 3.4x |
| of which answers and tool calls | about 29,800 | about 46,500 | 1.6x |
| New input tokens (prefill) | 107,646 | 158,244 | 1.5x |
| Tokens served from cache | 7.4 M | 24.2 M | 3.3x |
| Wall clock | 27 min (median 26) | 60 min (median 54) | 2.2x |

## Batch totals

| | Swift | unsloth |
| :-- | --: | --: |
| Requests | 1,486 | 2,280 |
| Output tokens | 1.02 M | 3.01 M |
| Reasoning tokens | 0.63 M | 2.36 M |
| Time generating | 3.4 h | 10.3 h |

## Comparable tasks (output tokens / wall clock)

| Kind | Swift | unsloth |
| :-- | :-- | :-- |
| T0/T1 fix group (3-4 tasks) | 42-68 k / 18-25 min | 100-146 k / 27-31 min |
| T2 SPA feature | M6.17 113 k / 30 min; M6.15 71 k / 23 min | M6.12 178 k / 50 min; M6.23 197 k / 51 min |
| T2 server change | M5.20 92 k / 28 min; M5.22 115 k / 38 min | M6.24 270 k / 72 min; M4.13 174 k / 57 min |
| Hard test or investigation | M6.32 131 k / 46 min | M3.38 290 k / 97 min; M3.34 228 k / 59 min |
| Largest feature | - | M4.38 394 k / 104 min; M6.13 369 k / 109 min |

## Quality
- Swift (B010): 17 tasks done, 1 NO-GO (a real test gap), 9 defects found after landing (5 review, 4 fixups).
- unsloth (B011): 15 tasks done, 1 NO-GO (the architect's false premise), 8 defects found after landing (5 review,
  3 architect code review).
- Both falsifiers were thorough and honest. Quality is about equal; unsloth's extra reasoning bought no measurable
  quality.

## What skews the comparison
1. Different tasks: B011 was harder (M6.13's 11 test migrations, M3.38's investigation, M4.38's analytics feature).
   That explains part of the gap, not the reasoning ratio: like-for-like T1 groups still show about 2x.
2. The workflow changed between them (decisions 46-59): B011 ran with the shell minimizer off and plain git scratch
   worktrees, so tool outputs were larger. That inflates unsloth's input and cache numbers, not its reasoning.
3. Swift is a fine-tune that appears trained for shorter reasoning chains, consistent with 62% vs 78% reasoning
   share.

## Verdict
Swift as the default: same quality, about 2.2x faster per task, about 3x less generation time per batch. For unsloth
on hard investigations, an implementer at `high` would likely cut its reasoning; untested.

## Correction (architect, 2026-12-14)
"Every agent at `xhigh`" is wrong. Oh My Pi never sent the effort: the server log shows `effort absent → high` on
every request, and the effort is only sent when a model's compat sets `qwenTemplateReasoningEffort: true`. Both
batches ran both models at `high`. The token, time and quality numbers above stand. The closing advice to put the
unsloth implementer at `high` is moot, because it was already there. See `2026-12-14-model-effort-report.md`.
