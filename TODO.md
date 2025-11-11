# Project Polishing TODO

These tasks capture the cleanup items identified before open-sourcing the Assignr importer.

## Quality Gates

- [IN PROGRESS] Add unit tests for low-level helpers (`Util.parseCsvLine`, Arbiter/GameOfficials parsers, dedupe logic).
- [ ] Add transform-specific tests (Arbiter pattern logic, Soccer Planet bucketing, etc.).
- [ ] Add a GitHub Actions workflow that runs `dotnet build`, formatting, and tests on push.
