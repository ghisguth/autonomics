# Local models in the batch loop: Swift vs unsloth, `high` vs `xhigh`

Written by the architect on 2026-12-14. Sources:
- Every Oh My Pi session of the local-model batches: B009, B010, B011, the B011 fixups and B012 so far. That is
  7 parent sessions and 144 subagent sessions; each request's `usage`, `duration` and `ttft` were read.
- The model server's own request log for today, 546 requests.
- The Oh My Pi source (`openai-shared.ts`, `catalog/src/compat/resolve.ts`) and the Splash source
  (`chat_templates.py`, `diagnostics.py`).
- The two coding-large replay states of 2026-12-12 in agent-replay-benchmark.
- The registry, the batch reviews and the falsifier verdict files.

This report replaces the effort claims in `B010-B011-model-comparison.md` (see its correction note).

## 1. The finding that changes the question: `xhigh` never reached the model

Each agent in `.omp/agents/` says `thinking-level: xhigh`. The sessions record it (`thinking_level_change xhigh`).
It did not reach the model:

- **The server log:** all 545 thinking requests today (the B011 fixups and B012, both run with every agent at
  `xhigh`) read `effort absent → high · enable_thinking true · thinking on`. When a request sets the effort through
  the template, the line reads `effort xhigh (chat_template_kwargs)` (`diagnostics.py` `_reasoning_parts`).
- **Oh My Pi:** for a model with `thinkingFormat: qwen-chat-template`, Oh My Pi sends only
  `chat_template_kwargs.enable_thinking: true`. It adds `reasoning_effort` only when the model's compat sets
  `qwenTemplateReasoningEffort: true` (`openai-shared.ts`, the `qwen-template-false` case). That flag defaults
  to false (`resolve.ts`), and the user-level `models.yml` does not set it for any model.
- **The server:** it runs with `--default-reasoning-effort=high --thinking-token-budget=16384`, so every request was
  rendered at `high`, with at most 16,384 thinking tokens per response.
- **The replay:** the coding-large runs sent `reasoning_effort: null`, so they ran at the same server default.

The provider entries were last changed on 2026-12-12 at 19:55, before B010 started. Every local batch therefore ran
both models at **`high`**:
- B009's implementer at "high" and B011's agents at "xhigh" were the same setting on the wire.
- The switch of `arg-implement` from `high` to `xhigh` (d46e089) changed nothing the model saw.

So of the three setups asked about, two have real data: **unsloth UD-Q8_K_XL at high** (B009 and B011) and **Swift
Q8_K_XL at high** (B010, the B011 fixups, B012). **Neither model has ever run at xhigh.** The B009 vs B011 gap
that looked like "high vs xhigh" is task mix and workflow changes, not effort.

## 2. Speed: same engine, different amounts of thinking

| | unsloth (17 units) | Swift (16 units) | ratio |
| :-- | --: | --: | --: |
| Output tokens per unit (mean) | 198 k (median 177 k) | 77 k | 2.6x |
| Wall clock per unit (mean) | 62 min (median 58) | 34 min | 1.9x |
| Model generation time per unit | 40 min | 15 min | 2.7x |
| Reasoning per implementer request (mean) | about 990 tokens | 462 tokens | 2.1x |
| Reasoning per implementer request (median / p90) | 246 / 2,783 (B011) | 100 / 1,128 | 2.5x |
| Reasoning share of implementer output | 73-78% | 62% | |
| Responses that hit the 16,384 thinking cap | 8 (all B011 implementers) | 0 | |
| Decode | 81-87 tok/s | 83 tok/s | about 1x |
| Prefill (uncached) | 695-711 tok/s | 714 tok/s | 1x |
| Mean time to first token | 1.39-1.42 s | 1.45 s | 1x |
| Cached prompt tokens per request | 121-134 k | 63 k | 2x |
| Tool-call errors | 3.3% | 3.2% | 1x |

A unit is one implementer session plus its falsifier rounds. Wall clock includes the gates (`make check`,
`make check-task`), which cost the same for both models; the generation time row is model time only.

**Is Swift faster?**
- **Per token, no.** Decode, prefill and time to first token are within a few percent.
- **Per task, yes, about 2x on the clock and 2.7x on model time,** because it writes about 2.6x fewer tokens.
  The 8 cap hits mean some unsloth answers were cut off mid-thought at 16 k reasoning tokens.

**Why the cache volume is 2x:**
- Both setups replay earlier reasoning into the prompt (`replayReasoningContent` and `qwenPreserveThinking` in
  `models.yml`), so more thinking makes every later prompt longer.
- unsloth also runs more requests per unit (1.4x).
- It is not the shell minimizer. Swift with the minimizer on (B010) used 947 new input tokens per request; Swift
  with it off (B011 fixups, B012) used 671.

### Like-for-like tasks (whole unit: output / wall clock)

| Kind | unsloth at high | Swift at high |
| :-- | :-- | :-- |
| One small T1 fix | M6.16 103 k / 28 min | M6.14 41 k / 23; M5.23 49 k / 24; M6.15 70 k / 30 |
| T1 fix group, 3-4 tasks | M6.18+M6.9+M6.8 220 k / 72; B011 group (second try) 99 k / 34 | 42-114 k / 25-43 (5 groups) |
| T2 SPA feature | M6.12 176 k / 58; M6.23 196 k / 58 | M6.17 112 k / 37; M4.39 41 k / 17 |
| T2 server change | M6.24 269 k / 80; M4.13 173 k / 64 | M5.20 92 k / 36; M5.22 115 k / 46 |
| Hard test or investigation | M3.38 289 k / 104; M3.34 227 k / 66 | M6.32 131 k / 53 |

B009 also ran unsloth at the same `high`, and its tasks cost much the same as B011's. So "set unsloth to high and it
lands near Swift" is already disproved: unsloth was at high the whole time.

### The coding-large replay agrees, at a smaller gap

Same Splash build, 58 requests each, server default `high`, 2026-12-12:

| | unsloth UD-Q8_K_XL | Swift Q8_K_XL |
| :-- | --: | --: |
| Result | 56 pass / 2 warn | 57 pass / 1 warn |
| Output tokens | 81.7 k | 65.1 k (-20%) |
| Reasoning tokens (share) | 52.8 k (64.7%) | 41.8 k (64.3%) |
| Wall | 20.8 min | 16.7 min (-19%) |
| Decode / prefill | 80.5 / 849 tok/s | 80.2 / 849 tok/s |

The equal reasoning share hides a 20% gap in absolute tokens. The replay feeds recorded history, so a model's own
earlier reasoning never builds up in the prompt. In live loops it does, and the gap grows from 1.2x to about 2.6x.

## 3. Quality

| | unsloth (B009 + B011, 20 tasks) | Swift (B010 + fixups + B012, 29 tasks so far) |
| :-- | :-- | :-- |
| Falsifier NO-GO | 3 (M6.12, M6.13, M4.38) + M6.39 (the architect's false premise) | 1 (M5.22, a real test gap) |
| Defects after landing | 9 (M6.31, M6.30, M3.42, M6.40-M6.45) | 5 from B010 (M6.34-M6.38), none yet after the fixups or M4.39 |
| Kind of defect | Behaviour: a status read that waits on the refresh gate, a reprocess skipped on cancel, a Suspense flash of the whole shell, a missed SPA path (M6.31) | Tests and docs: unpinned guards, a missing unit test, a newline, a day rollover the report itself flagged |

This does not prove Swift is the better coder:
- B011 got a line-by-line code review from the architect; B010 did not, so B010's count is likely too low.
- B011's tasks were harder.

What the data does show: unsloth's 2.6x thinking bought no measurable quality.

### Swift's real weakness: once it skips thinking, it stops thinking for the whole session

Turn by turn, Swift sessions split into two kinds:
- **Sessions that think early** keep thinking (for example M6.10: thinking on almost every turn).
- **Sessions that skip thinking on the first few turns** never think again. They act on tool calls alone.

| Role | Swift sessions that never thought | unsloth |
| :-- | :-- | :-- |
| Brief writers | **6 of 11** (M3.34, M4.40, M6.21, M6.22, M6.23, M6.24) | 0 of 1 |
| Falsifiers | 4 of 20 (M6.7 round 1, M6.10, M6.32 recheck, the M6.34-M6.37 group) | 0 of 20 |
| Implementers | 0 of 16 | 0 of 15 |

The likely cause is the reasoning replay. The model sees that its own earlier turns had no thinking, and the
template leaves the choice to think to the model.

Where it hurt:
- **M6.21:** the no-thinking brief applied the sRGB step twice; the architect rewrote its diagnosis.
- **B011's defects:** 5 of the 8 came from tasks whose briefs Swift wrote without thinking (M6.21: M6.40; M6.22:
  M6.45; M6.23: M3.42; M6.24: M6.42 and M6.43). Tasks with briefs that did think had 2 defects in 6 tasks.
- **Caveats:** a small sample, the no-thinking briefs were among the harder tasks, and the architect amended all of
  them before they ran.
- **Falsifiers held up:** M6.7's round 1 found the unpinned guards that became M6.37.

So the risk is in work that needs calculation or diagnosis, where Swift sometimes answers without reasoning.

## 4. Checking the pasted analysis

| Claim | Verdict |
| :-- | :-- |
| Live batches ran at `xhigh`, unsloth thought 78% at `xhigh` | **Wrong.** Every batch ran at `high` (section 1). The 78% is unsloth at high. |
| On coding-large at high the two looked almost identical (64.3% vs 64.7%) | Only the share. Swift wrote 20% fewer tokens, took 19% less time, and had 1 warn fewer. |
| unsloth at high (64.7%) already sits above Swift at xhigh (62%) | Mixes a replay figure with a batch figure. Both batches were at high anyway. |
| Decode, prefill and time to first token are at parity | **Right** (81-87 vs 83 tok/s; decode rises as the context gets shallower). |
| Quality is a dead tie (0.53 defects per task each) | Counts match; severity and review depth do not. Swift's no-thinking briefs are a risk the count misses. |
| The shell minimizer explains the input bloat | **Wrong.** New input per request is the same; the bloat is 1.4x more requests and replayed reasoning. |
| Lock Swift as the primary, archive unsloth | **Right**, for the reasons in sections 2 and 3, not because of xhigh. |
| Commit the telemetry script | **Right.** It found what the replay could not: the lock-in and the effort wiring. |
| KLD-test Swift's lower-bit quants next | Reasonable, but add two live-loop measures (section 5, item 5). The claim that UkisAI's lower-bit quants use a base imatrix is unverified. |

## 5. Recommendations

1. **Make the thinking level real, or stop claiming it.** Add `qwenTemplateReasoningEffort: true` to the `compat`
   of each Qwen4 model in the user-level `models.yml` (unsloth, Swift, MLX, and the Air's entry). Then check that
   the server log reads `effort xhigh (chat_template_kwargs)`. Until then, every `thinking-level` line in
   `.omp/agents/` is only decoration, and the comment in `.omp/config.yml` that it "is final" is misleading.
2. **Keep Swift at high as the default.** That is the measured setting: about 2x faster per task than unsloth, with
   no measured loss in quality. Do not move everything to a real xhigh before measuring it: it will cost more
   tokens, and so far nothing shows a quality gap that xhigh would close.
3. **Measure xhigh where it can help: brief writers and diagnosis.** Once item 1 works:
   - In a throwaway clone, run the Swift brief writer at xhigh for 3-4 already-briefed T2 tasks, then the same
     tasks at high.
   - Count the sessions that never think, the tokens, and whether the diagnosis matches the committed brief.
   - Do the same for 2 falsifier rounds.
   - Add `--reasoning-effort xhigh` runs of coding-large for both models, the cheap controlled half of the test.
4. **Guard against the lock-in now.**
   - The orchestrator checks a brief writer's reasoning share before committing a brief. Under 5% means re-run it
     once, or hand the brief to the architect.
   - T2 briefs that need calculation stay with the architect, as M6.21 showed.
   - The batch review states each session's reasoning share.
   - These are workflow changes for `/arg-process`.
5. **Retire unsloth UD-Q8_K_XL from batch use; keep it on the NAS.** No task shows unsloth succeeding where Swift
   failed. For lower-bit Swift quants, add two live-loop acceptance measures besides KLD: the rate of sessions that
   never think, and output per unit on one real T1 group.
6. **Commit the telemetry script** to local-ai-bench. It should compute, per session: model, thinking level,
   requests, output, reasoning, cap hits, cache, decode speed, wall clock and the turn-by-turn thinking map.

## 6. Addendum 2026-12-15: the first real `xhigh` batch (Swift, B013, partial)

Written by the architect from B013 at 22 of 28 tasks done. Sources:
- The model server's log from 16:10 on 2026-12-14 to 10:18 on 2026-12-15: 3,852 requests, of which 3,850 read
  `effort xhigh (chat_template_kwargs)`.
- B013's Oh My Pi session (1 parent and 72 subagent sessions).
- The falsifier verdict files and the rows filed during the batch.
- For comparison, Swift at `high`: B010, the B011 fixups and B012.

B012 ran at `high` until request 705 (15:37). B013 is therefore the only batch run at a real `xhigh`.

### Thinking: the lock-in is gone

| Role | Swift at high | Swift at xhigh (B013) |
| :-- | :-- | :-- |
| Brief writers that never thought | 6 of 11 | **0 of 8** (every turn thought, 67-93% of output) |
| Falsifiers that never thought | 4 of 17 (B010) | **0 of 30** |
| Falsifier turns with thinking | 62% (B010) | 100% |
| Implementer turns with thinking | 97% | 100% |
| Reasoning per implementer request, mean / median / p90 | 551 / 121 / 1,298 (B010) | 702 / 152 / 1,590 |
| Reasoning per falsifier request, mean / p90 | 271 / 824 | 642 / 2,121 |
| Responses past 16,384 reasoning tokens | 0 | 12 (10 implementer, 2 brief); all ended in a tool call |

The weakness from section 3, sessions that stop thinking for good, did not occur once at `xhigh`.

### Cost

| Unit | Swift at high | Swift at xhigh |
| :-- | :-- | :-- |
| T1 task (output / wall clock / model time) | 71 k / 32 min / 14 min (5 tasks) | 75 k / 31 min / 13 min (4 tasks) |
| T2 task | 81 k / 35 min / 15 min (7 tasks) | 166 k / 54 min / 29 min (18 tasks) |
| Brief writer | 11-81 k / 9-29 min | 47-151 k / 18-40 min |
| Decode | 83 tok/s | 92 tok/s (87 under 50 k context, 95 above 100 k) |
| Mean / median time to first token | 1.45 s | 1.23 s / 0.5 s |
| Tool-call errors, implementer / falsifier | 1.5% / 5.3% | 2.1% / 6.6% |

B013's T2 tasks were larger: about 320 changed lines (production plus tests) on average, against about 250 for the
T2 tasks at high. Tasks of similar size:

| At xhigh | At high |
| :-- | :-- |
| M6.27, 128 lines: 92 k / 38 min | M6.7, 142 lines: 84 k / 40 min; M6.10, 206 lines: 69 k / 33 min |
| M4.44, 257 lines: 175 k / 56 min (3 rounds) | M6.17, 200 lines: 112 k / 37 min |
| M4.47, 655 lines: 164 k / 50 min | M4.41, 435 lines: 54 k / 28 min |

So `xhigh` costs nothing extra on T1 work, and about 1.5-2x tokens and 1.3-1.6x wall clock on T2 work of the same
size. Decode is not slower. The batch scorecard's mean is 0.7 h per task.

### Quality

- **Falsifiers caught more.** 6 of 22 tasks got a NO-GO (8 verdict lines), all class `tests`. Swift at high had 1
  in 29 tasks. Each one was a real gap, found by a mutant the falsifier made up beyond the brief's list:
  - M4.44: a test whose URL filter can never match, so a Done-when clause was unpinned.
  - M4.37: the explicit-date path of the Throttle was untested.
  - M5.27: a field that no test reads, and a load race in the new tests that can fail correct code.
  - M4.3, M4.4: boundary mutants (N=14 fitting, a zero week difference, the ETA cap, the 14-day span).
  - M4.42: two wiring lines that the 1,091-test suite never pinned.
- **Brief writers found pre-existing defects** and filed them as rows: M4.45 (settings validator), M6.48 (request
  count), M6.49 (GARMIN.md outage reset).
- **Defects still escaped.** Two so far, both outside the falsifier's tests class:
  - M4.52: M4.42's error alert stays under another day (found by the external review).
  - M5.29: M5.27 checks the cool-down and the session before the pause instead of after it (found by the architect).
  B013 has had no full code review yet, so this count is a floor.
- **Caveats:**
  - Decision 61 (every round has an Experiments table) applied to B012 too, but B012 had only 2 falsified tasks.
  - B013's tasks were larger and newer (features, not fixes).

### Verdict

- **Brief writers and falsifiers: `xhigh` is clearly worth it.** It removes the lock-in that caused 5 of B011's 8
  defects. The falsifiers' extra mutants are where B013's NO-GOs came from. Both roles are a small share of tokens
  (brief writers 67 k each, falsifiers 33 k a round).
- **Implementers: probably worth it, not proven.**
  - The implementer thought on 97% of turns at high already.
  - The extra cost lands here: 100 k per implementer session against 56 k.
  - The falsifier NO-GOs were the implementers' test gaps, so implementer `xhigh` did not prevent them.
- **T1 and T0 work:** no cost difference, so there is no reason to lower it.

### Recommendations

1. Keep `xhigh` for every agent for now. It is the first configuration with no thinking lock-in, and its cost is
   acceptable for overnight runs.
2. To settle the implementer question, run one batch with `arg-implement` at `high` and the brief writers and
   falsifiers at `xhigh`. Compare T2 output per unit, the NO-GO rate and the defects found by the batch review.
3. Keep the server's `--thinking-token-budget=16384`. Twelve responses went past it in reasoning tokens and all
   ended normally. Raising it buys nothing measured.
4. Finish B013's review with a full code review of M4.3, M4.4, M4.47, M4.49, M4.50 and M5.27 (the largest
   changes) before counting B013's defects into this comparison.

### Follow-up, same day: what changed (153b610) and the second analysis checked

The user chose implementer and orchestrator at `high`, with brief writers, falsifiers and the reviewer at `xhigh`:
- `.omp/agents/arg-implement.md` is now `thinking-level: high`. The same line produced `thinking_level_change high`
  for B009's implementers. With `qwenTemplateReasoningEffort` set, it now reaches the server as `effort high`.
- The orchestrator is the main session. A model role's `:xhigh` suffix in the user's `config.yml` outranks every
  project setting, but the `--thinking` flag outranks the role (`sdk.ts` `pickInitialThinkingLevel`). So the runbook
  (README section 5) starts it with `omp --thinking high`, which keeps working when the user changes model.
- `task.completionProbe: false` in `.omp/config.yml`. `omp config get` reads `false` in the repo and `true`
  elsewhere. B013 sent 100 probes, each a second request beside a running implementer, about 6.3 s each and
  10.5 min in all.

Claims in the second analysis, checked:

| Claim | Verdict |
| :-- | :-- |
| The probe fires during generation and makes a second lane | **Right.** It runs only while the subagent is streaming (`completion-probe.ts`). |
| Set the orchestrator in user-level `modelRoles` | Works, but it is lost on a model change. `--thinking high` does not depend on the model. |
| M4.3's brief says every `WindowEnd` is 2026-10-05, the POC gives 2026-09-21 for H1 | **Right.** The implementer followed the POC golden output and recorded the error in its report. |
| Reasoning share 60-73% on T2 tasks | **Right** (section 6: 60-83% per unit). |
| Circular deliberation on small decisions | Seen in the cited turns. It is the cost of `xhigh`, which is why the implementer moves to `high`. |

### Correction and the precedence check (third analysis)

**Correction to section 3.** "Implementers that never thought: 0 of 16" was wrong. Per session, turn by turn, Swift
implementers at `high` (B010, the B011 fixups, B012; 18 sessions):
- One locked in: the B011 fixups' `ImplG1` thought on 18% of its 167 turns, including a run of 137 turns with none.
- Two thought on only about half their turns: M6.14 (58%) and M3.43 (52%).
- At `xhigh` (B013), all 23 implementer sessions thought on every turn.

So the lock-in also reaches implementers at `high`, about 1 session in 18. Moving `arg-implement` to `high`
(153b610) brings that risk back. The falsifiers, still at `xhigh`, are the guard. The next batch must count it.

**Precedence, from the omp 19.6.1 source and B009's sessions:**
- A subagent's level does not follow the main session's. An agent with no `model` inherits the parent's active
  model string, which carries no level (`sdk.ts` `getActiveModelString`). So the agent's `thinking-level` decides
  (`executor.ts`: per-call level > caller effort > explicit suffix on the pattern > agent definition).
- The user's `default: …:xhigh` role is used only when the parent has no model, so it does not reach the agents.
- B009 shows both directions. The parent was at `high` when an agent with `xhigh` in its definition started at
  `xhigh` (00:43). The parent was at `xhigh` when the implementer, then `high` in its definition, started at
  `high` (01:19).
- So `omp --thinking high` changes only the orchestrator, and the brief writers, falsifiers and reviewer stay at
  `xhigh`.
- The completion probe drives only the progress percentage and a widget hint (`executor.ts`, `widget-inputs.ts`).
  It is not a watchdog.

**How to judge the next batch** (implementer at `high`; orchestrator at `high`; no probe; three changes at once):
1. The Splash log shows `effort high` on implementer and orchestrator requests and `effort xhigh` on brief,
   falsifier and review requests.
2. Implementer sessions that stop thinking: target 0. Any run of 20 or more turns without thinking counts.
3. Falsifier NO-GO rate, against B013's 6 of 22.
4. Whole-unit tokens and wall clock, rework rounds included, by tier against section 6.
5. Defects found by the batch review, after B013's own review sets the baseline.

The saving is not free. A NO-GO round costs about 12 minutes, and a lock-in costs more.
