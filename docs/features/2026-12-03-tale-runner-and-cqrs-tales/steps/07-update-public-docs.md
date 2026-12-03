---
spec: 2026-12-03-tale-runner-and-cqrs-tales
step: 07
status: to-do
---

# Step 07: Update public documentation, README and migration guide

## Summary
Bring every consumer-facing page in line with 2.1:
- tales are story-only `Tale<TInput, TContext, TOutput>` classes;
- `ITaleRunner` runs them directly;
- a tale whose input is a query or command serves `IMediator` without a handler class;
- the README "Tale Code" section shows the full, final class header instead of only `Tell()`;
- the migration guide gets the 2.0 → 2.1 section that the changelog links.

All edits follow `docs/PublicDocumentationGuide.md`: one-sentence lead-ins, runnable snippets, no
`> Note:` blocks, and no HTML in package READMEs.

## Affected components
- `docs/Tale.md` — EDIT — Features, examples, new "Run a tale directly", "Upgrading from 2.0", DI table.
- `docs/CQRS.md` — EDIT — the Tale pointer (line 131) and one Features bullet.
- `docs/Core.md` — EDIT — one Features bullet for the moved contracts.
- `README.md` — EDIT — "Tale Code" section (lines 111-125).
- `docs/theDesign.md` — EDIT — tale snippets at lines 155-159 and 581, the direct-run sentence at line 597, and the pattern table at lines 758-764.
- `docs/migration-2.0.md` — EDIT — intro (lines 3-4) and a new last section, `## Upgrading from 2.0 to 2.1`.

## Changes
- `docs/Tale.md`:
  - Wording (brief D14): line 3, "as a `Tale`", becomes "as a tale, a class deriving from `Tale<TInput, TContext, TOutput>`"; line 11, "`Tell()` returns a fluent plan", becomes "`Tell()` returns the plan, a `Tale<TOutput>`, built fluently". Wherever the page says "Tale" for the plan, write "plan".
  - Features, line 17: "Every handler is also a plain CQRS handler…" becomes ``A tale whose input is an `IQuery<T>` or `ICommand` serves `IMediator` as it is: `AddSolTale` registers its handler.``
  - "Write a tale", lines 60 and 78-80:
    - keep `OrderInput : IQuery<OrderOutput>` and add `using SolTechnology.Core.CQRS;`. The contract now ships in `SolTechnology.Core`, so the snippet compiles with the Tale package alone (plan review: rule 4);
    - the header becomes `public class ProcessOrderTale : Tale<OrderInput, OrderContext, OrderOutput>` with no constructor and no `IQueryHandler`.
  - "Run a tale through `IMediator`", lines 92-108:
    - lead: ```AddSolTale` registers the handler of a tale whose input is a query or command; add `AddSolCQRS` for the mediator and its validators.``
    - premortem M3 (step 00, scenario 3): show the registration in a snippet, `AddSolCQRS(o => o.RegisterQueriesFromAssembly(typeof(ProcessOrderTale).Assembly))` next to `AddSolTale(assemblies: typeof(ProcessOrderTale).Assembly)`, and say in one sentence that validators are found only through the `AddSolCQRS` assembly registration, so the tale's assembly must stay registered there;
    - one more sentence: a query whose result is not the tale's output fails at start in `AddSolTale`;
    - the duplicate-request sentence, as decided by the premortem (M1, step 00): ``One tale serves each query or command: `AddSolTale` throws at start when two tales read the same input, and a hand-written handler for the same request takes precedence over the tale.``
    - the page's own `ProcessOrderTale` and `OrderProcessingTale` both read `OrderInput : IQuery<OrderOutput>`, so registering both now throws at start. Add one sentence before the `OrderProcessingTale` snippet in "Pause for input": ``This interactive version replaces `ProcessOrderTale`; an app that needs both gives each tale its own input.``
    - keep the controller snippet and the paragraph on non-persisted direct runs and `TalePausedError`.
  - New `#### Run a tale directly`, after the `IMediator` section. Lead: ``Inject `ITaleRunner` and the tale, and run it.``
    The snippet is a domain service calling `await taleRunner.Run(saveOrderTale, input, cancellationToken)`, shaped like `CityDomainService.Save` after step 05.
    Premortem M4 (step 00, scenario 5), one sentence after the snippet: ``In a singleton or a hosted service, create a scope and resolve the runner and the tale from it, so chapters get scoped services such as a `DbContext`.``
  - "Pause for input", lines 135-136: `public class OrderProcessingTale : Tale<OrderInput, OrderContext, OrderOutput>`.
  - New `#### Upgrading from 2.0` after "Upgrading from 1.x": one sentence linking `migration-2.0.md#upgrading-from-20-to-21`.
  - "What ships in DI":
    - row "Chapters and handlers…" (line 373): `TaleHandler<,,>` becomes `Tale<,,>`;
    - add `` | `ITaleRunner` | Transient | Runs a tale with chapters from the caller's scope. | ``;
    - add `` | `IQueryHandler<,>`, `ICommandHandler<>`, `ICommandHandler<,>` | Transient | One per tale whose input is a query or command. | ``.
  - The page is already 389 lines, over the guide's 300-line limit (rule 7). Add nothing beyond the above, and note the final length in Deviations.
- `docs/CQRS.md`:
  - line 131 becomes ``For multi-step orchestration, make the handler a Tale: a tale whose input is the query or command needs no handler class; see [Tale.md](Tale.md).``
  - one Features bullet: ``The request and handler contracts (`IQuery<T>`, `ICommand`, `IQueryHandler<,>`, `ICommandHandler<>`) ship in `SolTechnology.Core` under the same namespace; referencing this package brings them.``
- `docs/Core.md` Features: ``The CQRS request and handler contracts, namespace `SolTechnology.Core.CQRS`, so a package can serve `IMediator` without referencing `SolTechnology.Core.CQRS`.``
- `README.md` "Tale Code":
  - the lead "The handler tells the story…" stays;
  - the code block becomes the full class:

    ```csharp
    public class CalculateBestPathTale(ILogger<CalculateBestPathTale> logger)
        : Tale<CalculateBestPathQuery, CalculateBestPathContext, CalculateBestPathResult>
    {
        protected override Tale<CalculateBestPathResult> Tell() =>
            Open<InitiateContext>()
                .Expect(ctx => ctx.NoOfCities > 1,
                        new NotFoundError { Message = "A route needs at least two cities." })
                .Read<DownloadRoadData>()
                .Read<FindProfitablePath>()
                .Otherwise<JustOrderCities>()      // no profitable route → just order by distance
                .Read<SolveTsp>()
                .WhenLost(error => logger.LogWarning("Best path calculation failed: {Error}", error.Message))
                .Read<FormCalculateBestPathResult>()
                .Finale(ctx => ctx.Output);
    }
    ```

  - after it, one sentence: ``No handler to write: `AddSolTale` makes the tale the `IQueryHandler` of `CalculateBestPathQuery`.``
  - the plain-handler comparison stays unchanged;
  - the block must match `CalculateBestPathTale.cs` after step 05, apart from the `Otherwise` comment.
- `docs/theDesign.md`:
  - lines 155-159: the same header as the README;
  - line 581: `public class SampleOrderWorkflowTale : Tale<SampleOrderInput, SampleOrderContext, SampleOrderResult>`;
  - line 597, second sentence: "For fully automated workflows, the Tale can be invoked directly via MediatR like a regular handler" becomes ``For fully automated workflows, run the tale directly with `ITaleRunner`, or through `IMediator` when its input is a query or command.`` 2.1 changes this behaviour: `SampleOrderInput` is not a query, so no mediator handler exists;
  - lines 758-764: "TaleHandler + Chapters" / "TaleHandler + Interactive Chapters" become "Tale + Chapters" / "Tale + Interactive Chapters", and "Don't reach for TaleHandler" becomes "Don't reach for a Tale";
  - the inline Mermaid at lines 637-668 (node `TaleHandler`, edge "MediatR Send") predates this change: report it, do not change it.
- `docs/migration-2.0.md`:
  - intro: add "The last section covers 2.0 → 2.1.";
  - new `## Upgrading from 2.0 to 2.1`, with one-sentence leads and before/after code:
    1. Upgrade every `SolTechnology.Core.*` package to 2.1.0 together. A 2.0 `SolTechnology.Core.CQRS` next to 2.1 `SolTechnology.Core` fails with `CS0433`, and a 2.0 direct reference under a 2.1 dependent fails with `NU1605`; where neither fires (the query is declared in another project), `AddSolTale` throws at start and names the old assembly (premortem M5). Premortem M6: one more sentence, "Group `SolTechnology.Core.*` in Dependabot or Renovate, so one pull request moves every package; `SOLCORE001` compares major versions only and does not flag a 2.0/2.1 mix."
    2. `TaleHandler<…>` is removed: derive from `Tale<…>`, and delete the `IServiceProvider` / `ILogger` base call and any constructor that only fed it.
    3. Delete `IQueryHandler<…>` / `ICommandHandler<…>` from tales; `AddSolTale` registers them. Keep the tale's assembly in `AddSolCQRS(o => o.Register…FromAssembly(…))`: validators are found only there (premortem M3). A result-type mismatch now throws at start, and so do two tales reading the same request (premortem M1). Premortem M6: a hand-written handler that wraps a tale for the same request keeps serving `IMediator`; a wrapped tale whose output differs from the request's result must read its own plain input instead of the query.
    4. Replace `tale.Handle(input, ct)` with `ITaleRunner.Run(tale, input, ct)`. A class that was both a service and a tale (like `CityDomainService`) splits into the service and a tale.
    5. Tests that read `handler.Context` assert on the output, or run through `TaleManager` and read the stored context.
    6. No persisted-data action: the stored tale format is unchanged.
  - Premortem M6 (step 00, scenario 10): the `SolTechnology.Core.Story` row (line 38) says "`StoryHandler` is `TaleHandler`". Most Tale users come from 1.x and land directly on 2.1, so the row becomes "`StoryHandler` is `Tale<TInput, TContext, TOutput>` from 2.1 (`TaleHandler` in 2.0)" and links `#upgrading-from-20-to-21`.

## Acceptance criteria
- [ ] `grep -rn "TaleHandler<\|IServiceProvider serviceProvider" docs/Tale.md docs/CQRS.md docs/Core.md docs/theDesign.md README.md` returns nothing. `docs/migration-2.0.md` mentions `TaleHandler` only in its 2.1 section and in the existing `StoryHandler` row.
- [ ] `grep -n "IQueryHandler" docs/Tale.md` matches only the DI table row.
- [ ] `grep -n "TaleHandler +\|reach for TaleHandler\|via MediatR like" docs/theDesign.md` returns nothing.
- [ ] `docs/Tale.md` "Run a tale through `IMediator`" states the duplicate-request behaviour decided in step 00.
- [ ] D14 wording: no edited page uses a bare `` `Tale` `` in code formatting; it writes `Tale<TInput, TContext, TOutput>` (the tale class), `Tale<TOutput>` (the plan) or `Tale<TContext, TOutput>` (the plan builder).
- [ ] `grep -nE '<(p|a|img|picture|br)[ >/]' docs/Tale.md docs/CQRS.md docs/Core.md` returns nothing (package README guard).
- [ ] Every new or changed C# snippet compiles in a scratch project that references the 2.1 build of the matching package. Do not commit the scratch project.
- [ ] Premortem (ci-docs-and-samples checklist, M3): the `docs/Tale.md` "Write a tale" and "Run a tale through `IMediator`" snippets also **run** in a console app outside the repository tree (no root `Directory.*.props`, no Central Package Management) against a local pack feed of the 2.1 build: `IMediator.Send` returns the tale's output, and an input that breaks a validator in the tale's assembly returns a `ValidationError`. Record the result in Deviations; do not commit the app.
- [ ] `docs/migration-2.0.md` names `TaleHandler` only in the 2.1 section and in the `StoryHandler` row, which points to `Tale<TInput, TContext, TOutput>` (premortem M6).
- [ ] The `documentation-cleanup` skill's link and table checks pass for every edited file, including the anchor `#upgrading-from-20-to-21`.

## Open questions
- none

## Deviations
