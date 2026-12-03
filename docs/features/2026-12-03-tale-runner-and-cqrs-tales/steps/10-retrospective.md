---
spec: 2026-12-03-tale-runner-and-cqrs-tales
step: 10
status: to-do
---

# Step 10: Retrospective

## Summary
Close the feature once steps 01–09 are `done`. Verify the delivered behaviour, move the shipped
design and its rationale into `docs/architecture/`, complete the dated feature record, and delete
this working folder. Marking the feature `completed` and deleting the folder need explicit owner
confirmation (CLAUDE.md §2).

## Affected components
- `docs/architecture/tale-framework.md` — EDIT:
  - intro (line 4): `TaleHandler<…>`, `Tale` becomes the tale class `Tale<TInput, TContext, TOutput>`, the plan types `Tale<TContext, TOutput>` / `Tale<TOutput>` and `ITaleRunner` (D14 wording); add one sentence on the shared name and the arity-based binding;
  - Registration (lines 12-20): the runner (transient, decision D3, and the scope rule for singletons from premortem M4), the query/command adapters, the mismatch exception (D7), and from premortem M1/M5 the one-tale-per-request exception, hand-written-handler precedence and the mixed-version guard;
  - "Direct and managed runs" (lines 22-32): `ITaleRunner.Run` replaces `Handle`; a mediator run goes through the adapter (plan review: lines 24-27 are stale);
  - Logging (lines 183-202): the runner wraps the `Tale {Handler}` step instead of `TaleHandler.Run`, the logger category comes from `ILoggerFactory` (D5), and line 200, "`IChronicle` comes from the run's service provider, so no public constructor changed", is rewritten (plan review);
  - a short rationale for R: the tale only describes, so it needs no framework constructor and is reusable, and the alternatives `TaleServices` and a bridge package were rejected.
- `docs/architecture/cqrs.md` — EDIT — one paragraph: the request and handler contracts live in `SolTechnology.Core` (namespace `SolTechnology.Core.CQRS`, forwarded from CQRS), so Tale serves the mediator without referencing CQRS; the cost is the `CS0433` hazard of a partial upgrade.
- `docs/architecture/core-result-and-errors.md` — EDIT — intro (lines 3-5) says `SolTechnology.Core` "contains only the `Result` / `Result<T>` outcome types and the `Error` hierarchy"; add the CQRS request and handler contracts and link `cqrs.md` for the reason. "No package dependencies" stays true.
- `docs/architecture/package-release.md` — EDIT — lines 3-4: the version becomes `2.1.0`, and the sentence "2.0.0 is not published yet; the first `v2.0.0` tag publishes it" in the same paragraph is replaced by the current state (2.0.0 and 2.1.0 are published from `v` tags). Record the separate stale statement on the `NUGET_API_KEY` secret (line 56), while the workflow uses Trusted Publishing, as a follow-up; do not fix it.
- `docs/diagrams/tale-handle-sequence-v2.md` — NEW — through the [`diagram`](../../../../.github/agents/diagram.agent.md) agent (CLAUDE.md §3): one `ITaleRunner.Run` call, `TaleRunner` → `Tale<TInput, TContext, TOutput>.Plan()` → `TaleEngine`. The v1 file is immutable.
- `docs/diagrams/tale-framework-components-v2.md` — NEW — through the `diagram` agent: `Tale<TInput, TContext, TOutput>`, `ITaleRunner` / `TaleRunner`, the plan types and the mediator adapters replace `TaleHandler`.
- `docs/diagrams/README.md` — EDIT — the index rows point at the `-v2` files; the v1 rows stay, marked as describing 2.0.
- `docs/features/2026-12-03-tale-runner-and-cqrs-tales.md` — EDIT — completion.
- `docs/features/2026-12-03-tale-runner-and-cqrs-tales/` — DELETE — the entire working folder.

## Changes
1. Review the delivered feature against the brief's Acceptance criteria and run the final validation:
   - `dotnet build SolTechnology.Core.slnx --no-incremental`;
   - `pwsh ./.github/runTests.ps1`;
   - the six DreamTravel test projects of `publishPackages.yml` (`dreamtravel-tests`);
   - package validation against baseline `2.0.0` for `SolTechnology.Core`, `.CQRS` and `.Tale`;
   - the step 01 binary-compatibility record.
2. Update the `docs/architecture/*.md` pages above to the current behaviour and rationale, and
   create the two `-v2` diagrams through the `diagram` agent. Keep delivery history, including the
   SemVer deviation, out of them; it stays in this brief.
3. Complete the brief:
   - `## Completion summary`: outcome, final API, names chosen in Q3;
   - `## Deviations`: gathered from every step's Deviations, plus the owner's SemVer deviation (breaking in a MINOR);
   - `## Follow-ups`, at least:
     - the public container-free test helper (Q5, T2);
     - renaming the `TaleHandler`-named survivors (`TaleHandlerRegistry`, `ExposeOverHttp<THandler>`, `TaleManager` type parameters, log key `TaleHandler`), which needs §2 confirmation;
     - duplicate-handler detection beyond step 03's registration-time rule: two tales are rejected and a hand-written handler wins, but two hand-written handlers for one request (a `SolTechnology.Core.CQRS` concern) are still last-registered-wins (premortem M1);
     - `SOLCORE001` comparing minor versions (deferred by the premortem; CS0433, the step 03 mixed-version guard and the migration guide cover 2.1). Give the minor-aware check a **new target name**: every package ships its copy of `SolTechnology.Core.Lockstep.targets` under the same target name, MSBuild keeps the last definition imported, so an older package's major-only body can replace a changed body;
     - the stale `NUGET_API_KEY` statement in `package-release.md`;
     - `docs/Tale.md` over 300 lines;
     - the inline Mermaid in `docs/theDesign.md` (lines 637-668: node `TaleHandler`, edge "MediatR Send");
     - the immutable v1 diagrams still link the deleted `TaleHandler.cs`;
     - the dead `PerformanceTests` in the DreamTravel component tests (no `[Test]`, `_sut` never assigned);
     - the `SaveCityNarration.cs` file name.
4. Set the brief frontmatter to `status: completed` (or `abandoned`) and `completed: YYYY-MM-DD`.
5. In `## Steps`, convert each step link to its plain file name (for example `01-move-cqrs-contracts-to-core.md`) and keep the final statuses.
6. Verify that no durable link points into the working folder: `grep -rn "2026-12-03-tale-runner-and-cqrs-tales/" docs README.md CHANGELOG.md .github` returns nothing.
7. Delete `docs/features/2026-12-03-tale-runner-and-cqrs-tales/`.

## Acceptance criteria
- [ ] Every brief acceptance criterion is checked, with evidence in the Completion summary.
- [ ] `docs/architecture/tale-framework.md`, `cqrs.md`, `core-result-and-errors.md` and `package-release.md` describe 2.1.0 behaviour, and `grep -n "TaleHandler<\|Handle\` call" docs/architecture/tale-framework.md` returns nothing.
- [ ] `docs/diagrams/tale-handle-sequence-v2.md` and `tale-framework-components-v2.md` exist, pass the `diagram` agent's self-check, and `docs/diagrams/README.md` indexes them.
- [ ] The brief frontmatter is `completed` with a date, and the `## Steps` table has plain file names and final statuses.
- [ ] The grep in item 6 returns nothing, and the working folder no longer exists.

## Open questions
- none

## Deviations
