# M2.15 — falsifier

## Round 1 — 792d1db8 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I changed the source-name filter in `SpanRedactionProcessor` to `"System.Net.HttpClient"`; I expected
the component test to go red; it did (with my throwaway display-name test, 8/8 failed). I then restricted
`GarminConnectRoutes.DisplayNameTemplates()` to the daily table (dropping `personal_records` from both the code and
the unit test's theory data); `GarminTraceRedactionComponentTests` went red on the `prs` span. Replacing the bare
segment instead of `{prefix}{segment}` turned `RedactShouldNotCorruptOtherTagsForAShortDisplayName(connect.test)`
red; ignoring `url.full` in `PathOf` turned 10/13 unit tests red. Then I added a throwaway component test that sends
all six `{u}` paths through a real `SocketsHttpHandler` with the display names `Sample Name`, `jürgen ü`, `a/b`, `x%y`,
`~tilde.name`, `q?x#y` and `O'Brien(1)`. It asserts that no span name, tag or event tag holds the raw, escaped or
space-unescaped form. 7/7 passed on HEAD, and all went red with the filter mutation above.
### Findings
none
### Done-when
- Red-first component test — met: `GarminTraceRedactionComponentTests` passes on HEAD (1/1). It asserts the span was
  captured (count 2, `server.address=connect.test`), then that the name, tags and event tags hold no sentinel, then
  logs and log state. It goes red under three independent mutations. Red at 581e89d is as claimed, not re-run.
- Unit test for every `{u}` template — met: `GarminTelemetryTests` 13/13 green. It proves the sentinel flowed first,
  and the activity-list and date (`spo2`) paths stay byte-identical.
- `dotnet format Autonomics.slnx --verify-no-changes` — met: exit 0 (unpiped, falsifier worktree at 792d1db).
- `make check` — met: `check: GREEN` in the lane; tree clean after. `make check-task` is the implementer's next step.
### Observations
- `RedactShouldNotCorruptOtherTagsForAShortDisplayName("get")` and `("com")` cannot fail. The method tag is `GET`
  (ordinal match, other case) and the host `connect.test` has no `com`. Only the `connect.test` case catches a
  bare-segment replacement. A `get`/`com` name would need a tag that contains that text, for example a host
  `get.com.test`.
- The processor order against the OTLP batch exporter is correct by construction. Both are deferred `AddProcessor`
  registrations, and the redactor's comes first. No test covers it: the test collector is always added later through
  `ConfigureTestServices`.
- `GarminConnectRoutes.cs` gains a `DisplayNameTemplates()` accessor and `GarminSpanRedactor.cs` is new, both just
  outside the brief's file list. Both are needed for the prescribed shape (private route tables, DI registration).
  Route strings are untouched.
### Not reviewed
Red at 581e89d not re-run (claimed); OTLP export path end to end (needs a deploy).
