---
name: client-testing
description: Use when writing or fixing Vitest tests for the React SPA (src/Autonomics/ClientApp) — component and hook tests, jsdom mocks, fetch mocking, wire-contract tests, Radix interaction testing. Adapted from LetUsCook.
---

# Client Unit Testing (Vitest + Testing Library)

## Basics

- Tests are **co-located** with the source file, in the **same directory**: `StatusCard.tsx` → `StatusCard.test.tsx`,
  `api/client.ts` → `api/client.test.ts`. **Never** use a `__tests__/` subfolder.
- Run: `make test-client` (or `cd src/Autonomics/ClientApp && npm test`).
- **Rule:** after any change to a component/hook/utility that has tests, run the full suite before committing. Never
  commit with known failures or skipped tests.

## Environment (`src/test/setup.ts` registers the jsdom mocks)

- `localStorage` — in-memory, keyed on the **real key names** the app uses.
- `window.matchMedia` — `matches: false` by default.
- `ResizeObserver` / `IntersectionObserver` — class mocks with `vi.fn()` methods (charts need `ResizeObserver`).

## API and data

- Mock `fetch` per test with `vi.spyOn(globalThis, "fetch")` returning `new Response(JSON.stringify(body))`; assert the
  requested URL includes the `/autonomics/` base. Never hit a real server from a unit test.
- Fixtures are typed with the generated wire types and match `wireContract.json`; a fixture that drifts from the C#
  DTO shape is caught by the wire-contract test, not by luck.
- Dates: freeze time with `vi.useFakeTimers()` + `vi.setSystemTime(...)` for anything that says "today" or picks a
  default range; restore with `vi.useRealTimers()`.

## Component conventions

- Wrap renders in the app's providers (theme, query/data provider) through one `renderWithProviders` helper.
- Radix dropdowns/popovers/dialogs: `userEvent.setup()` + `await user.click()` — `fireEvent.click` does **not** open
  Radix portals.
- Text split across child elements needs a custom matcher:
  ```typescript
  screen.getByText((_, el) => el?.tagName === "SPAN" && (el.textContent?.replace(/\s+/g, "") ?? "") === "42bpm")
  ```
- Ambiguous `getByRole("heading", { name: /X/i })` → use exact `{ name: "X" }`.
- Isolate components from heavy hooks with module-level mocks:
  ```typescript
  vi.mock("../hooks/useWeeklySummary", () => ({ useWeeklySummary: () => mockWeeks }))
  ```
