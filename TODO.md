# Project Polishing TODO

These tasks capture the cleanup items identified before open-sourcing the Assignr importer.

## Documentation & Repo Hygiene

- [ ] Document packaging/distribution guidance (`dotnet publish`, optional tool manifest, etc.).

## Pipeline & API Calls

- [ ] Fix the "Veague" typo in the Assignr API log message.
- [ ] Consider making the pipeline asynchronous instead of blocking `Async.RunSynchronously` calls.

## Quality Gates

- [ ] Add unit tests for low-level helpers (`Util.parseCsvLine`, Arbiter/GameOfficials parsers, dedupe logic).
- [ ] Add transform-specific tests (Arbiter pattern logic, Soccer Planet bucketing, etc.).
- [ ] Add a GitHub Actions workflow that runs `dotnet build`, formatting, and tests on push.
