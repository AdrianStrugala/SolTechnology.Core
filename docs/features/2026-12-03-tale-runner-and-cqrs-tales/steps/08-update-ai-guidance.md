---
spec: 2026-12-03-tale-runner-and-cqrs-tales
step: 08
status: to-do
---

# Step 08: Update AI guidance

## Summary
Update the Coding Guide and the `command-query-event-tale` skill so that agents write story-only
`Tale<,,>` tales, never write a handler interface on a tale, and run tales through `ITaleRunner`.
These are AI-only docs under `docs/AIDocsGuide.md`; section numbers stay stable.

## Affected components
- `docs/ClaudeCodingGuide.md` — EDIT — §3 file layout comment (line 140), §4 template pointer (line 213), §4 rules (lines 217 and 225) and the DomainServices bullet (line 232).
- `.github/skills/command-query-event-tale/SKILL.md` — EDIT — contracts list (line 14), decision table row (line 84), DomainServices hint (line 95), layout comment (line 117) and step 6 (lines 146-149).

## Changes
- Guide §3, line 140: `CalculateBestPathTale.cs ← TaleHandler implementation` becomes `← Tale<TInput, TContext, TOutput> (story only; AddSolTale registers the handler)`.
- Guide §4, line 213: "Full `TaleHandler` template: §17." becomes "Full `Tale<TInput, TContext, TOutput>` template: §17." Without it the acceptance grep below fails.
- Guide §4, line 225: replace "The `TaleHandler` may also implement `IQueryHandler<,>` / `ICommandHandler<>`…" with:
  - "A Tale derives from `Tale<TInput, TContext, TOutput>` and takes only its own dependencies — NEVER `IServiceProvider`. When `TInput` is an `IQuery<TOutput>` / `ICommand<TOutput>` / `ICommand`, `AddSolTale` registers the mediator handler; NEVER hand-write `IQueryHandler<,>` / `ICommandHandler<>` on a Tale."
  - "One Tale per query or command: `AddSolTale` throws at start when two Tales read the same input. Keep the Tale's assembly in `AddSolCQRS(o => o.Register…FromAssembly(…))` so its validators run." (premortem M1, M3)
  - "Run a Tale directly with `ITaleRunner.Run(tale, input, ct)`; start interactive Tales through `TaleManager`. In a singleton or hosted service, resolve the runner and the Tale from a new scope." (premortem M4)
- Guide §4, line 217 (D14 wording): "`Tell()` is the table of contents — it returns a `Tale`" becomes "…it returns the plan, a `Tale<TOutput>`"; the class it lives in is "the tale class, `Tale<TInput, TContext, TOutput>`".
- Guide §4, line 232 (DomainServices): "…exposes a plain interface (`ICityDomainService.Save(...)`) and internally inherits `TaleHandler`" becomes "…and runs its Tale (`SaveCityTale`) through `ITaleRunner`".
- Skill line 14: in the contracts list, `TaleHandler<,,>` becomes `Tale<,,>`; add `ITaleRunner`; note that `IQuery`, `ICommand` and the handler interfaces ship in `SolTechnology.Core`.
- Skill line 84: the Tale row's interface cell becomes `` `Tale<TInput, TContext, TOutput>` (handler registered by `AddSolTale`) ``.
- Skill line 95: "inherit `TaleHandler` internally" becomes "run a `Tale<,,>` Tale through `ITaleRunner`".
- Skill line 117: `<UseCase>Tale.cs ← TaleHandler implementation` follows Guide line 140.
- Skill step 6 becomes: the Tale derives from `Tale<…>`, has no framework constructor parameters, and gets a mediator handler from `AddSolTale` when its input is a query or command; see `CalculateBestPathTale`.

## Acceptance criteria
- [ ] `grep -rn "TaleHandler\|serviceProvider, logger\|may also implement" docs/ClaudeCodingGuide.md .github/skills/command-query-event-tale/SKILL.md` returns nothing.
- [ ] `grep -n "^## " docs/ClaudeCodingGuide.md` lists the same §0–§21 headings as before the step.
- [ ] The skill's example `CalculateBestPathTale` matches the step 05 shape.

## Open questions
- none

## Deviations
