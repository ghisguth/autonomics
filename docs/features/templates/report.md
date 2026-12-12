# <ID>: <title> — GO
Commit(s): <sha subject> (HEAD <sha>)

## What changed
<3–6 lines, user-visible behaviour first>

## Proof
- Red before: `<command>` → <failing output line>
- Green after: `<command>` → <output line>
- Done when: each item → the command and its real output
- make check-task: GREEN (<n> tests, 0 failures)

## Behaviour changes
<none | each one>

## Falsifier (T1/T2)
> **Verdict:** <CODE: GO,> TASK: GO (round <n>)
> **Experiment:** *"<the newest round's whole Experiment paragraph from falsifier.md, verbatim, wrapped over `>`
> lines at 120 columns>"*

## Visual baselines
<optional: only when a PNG under ClientApp/visual/baselines/ was added, changed or deleted; one line per PNG with the
reason, e.g. `runs-mobile-light.png`: nav wraps under the tabs at 375 px (M1.28). `make visual` runtime: <n> s>

## Found, not fixed
<none | one line each>
