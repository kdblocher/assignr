# Project Polishing TODO

These tasks capture the cleanup items identified before open-sourcing the Assignr importer.

## Documentation & Repo Hygiene

- [ ] Flesh out a README that explains the import → transform → export pipeline and expected inputs.
- [ ] Replace the personal `run.*.sh` helpers with generic templates or documented sample commands.
- [ ] Provide a `.env.example` that highlights required secrets (`ASSIGNR_CLIENT_ID/SECRET`).
- [ ] Remove tracked machine artifacts (e.g., `.DS_Store`) and ensure `bin/` + `obj/` remain ignored.
- [ ] Document packaging/distribution guidance (`dotnet publish`, optional tool manifest, etc.).

## Import / Transform Improvements

- [ ] Optimize `Import.GameOfficials.read` to avoid O(n²) list appends.
- [ ] Consolidate CSV parsing so GotSport reuses `Util.parseCsvLine` instead of its own splitter.
- [ ] Revisit GameOfficials transforms so `--include-unassigned=false` does not drop every match.
- [ ] Decide whether to wire the venue canonicalization resolver back into the pipeline or remove it.

## Pipeline & API Calls

- [ ] Skip OAuth + Assignr fetches when the exporter does not need them (e.g., CSV + `--dedup=false`).
- [ ] Fix the "Veague" typo in the Assignr API log message.
- [ ] Consider making the pipeline asynchronous instead of blocking `Async.RunSynchronously` calls.

## Quality Gates

- [ ] Add unit tests for low-level helpers (`Util.parseCsvLine`, Arbiter/GameOfficials parsers, dedupe logic).
- [ ] Add transform-specific tests (Arbiter pattern logic, Soccer Planet bucketing, etc.).
- [ ] Add a GitHub Actions workflow that runs `dotnet build`, formatting, and tests on push.
