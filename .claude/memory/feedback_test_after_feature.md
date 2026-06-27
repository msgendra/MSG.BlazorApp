# Test After Every Feature

After creating or updating any feature, always complete these three steps before considering the task done:

1. Add or update unit tests covering the new or changed behaviour
2. Build the solution: `dotnet build MSG.BlazorApp.slnx`
3. Run all tests: `dotnet test MSG.BlazorApp.slnx`

Report the build and test results to the user.

**Why:** User expectation — incomplete work means no tests and no verified build. This rule exists to catch regressions and keep the test suite current with every change.

**How to apply:** Applies to every feature, bug fix, or refactor — no exceptions. If tests can't be written (e.g. pure UI Razor markup with no logic), state that explicitly rather than skipping silently.
