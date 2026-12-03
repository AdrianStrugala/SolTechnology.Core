# Migrating to SolTechnology.Core 2.0

This guide covers the move from the 1.x packages to 2.0.0. The full list of changes is in
[CHANGELOG.md](../CHANGELOG.md). Each section names its change ID (`C-nn` for a public API change,
`P-nn` for a behaviour or persisted-data change), so you can find it in the changelog.

Work in this order:

1. Upgrade every package at once ([Upgrade all packages together](#upgrade-all-packages-together)).
2. Fix the compile errors, package by package (the sections below).
3. Check configuration that is now validated at start ([Start-time validation](#start-time-validation)).
4. Act on persisted data before you deploy: Tale, Hangfire, Cache and MessageBus have sections that say what to do.

## Upgrade all packages together

All 20 `SolTechnology.Core.*` packages share one version. A graph that mixes 1.x and 2.x packages compiles but
fails at runtime with `FieldAccessException`, `MissingMethodException` or `TypeLoadException`. Upgrade every
package in the same change, and group Dependabot or Renovate updates for `SolTechnology.Core*`.

Every 2.x package carries a build check, `SOLCORE001`. It runs after `ResolveAssemblyReferences`, collects every
resolved package whose ID starts with `SolTechnology.Core`, and warns when their major versions differ:

```text
warning SOLCORE001: Upgrade every SolTechnology.Core.* package together. Resolved packages span several major
versions (...); a mixed graph compiles but fails at runtime.
```

The message lists every resolved package with its version. With `TreatWarningsAsErrors` the warning fails the
build. The check ships only in 2.x packages, so a graph without any 2.x package gets no warning.

The warning also fires when a deprecated package ID stays in the graph next to 2.x packages. These IDs have no
2.x release, so waiting for one does not help. Replace them:

| Deprecated package | Replace with | What changes |
|---|---|---|
| `SolTechnology.Core.Authentication` (1.x) | `SolTechnology.Core.Auth` | Renamed in 2.0. See [C-28](#c-28-soltechnologycoreauthentication-is-soltechnologycoreauth). |
| `SolTechnology.Core.ApiClient` | `SolTechnology.Core.HTTP` | Typed HTTP clients with Polly retry and circuit breaker. See [Clients.md](Clients.md). |
| `SolTechnology.Core.Story` | `SolTechnology.Core.Tale` | Workflow framework renamed to Tale (`StoryHandler` is `TaleHandler`). See [Tale.md](Tale.md). |
| `SolTechnology.Core.BlobStorage` | `SolTechnology.Core.Blob` | `BlobStorageConfiguration` is `BlobConfiguration`, `AddSolBlobStorage` is `AddSolBlob`. See [Blob.md](Blob.md). |
| `SolTechnology.Core.Faker` | `SolTechnology.Core.HTTP.Testing` | HTTP test helpers. See [HTTP.Testing.md](HTTP.Testing.md). |
| `SolTechnology.Core.Flow` | `SolTechnology.Core.Tale` | Workflow framework replaced by Tale. See [Tale.md](Tale.md). |

`SolTechnology.Core.Guards` and `SolTechnology.Core.Scheduler` are deprecated too, but `SOLCORE001` ignores them.
Their replacements are in [dontreadme.md](../dontreadme.md).

`SOLCORE001` cannot see every break. For example, an assembly compiled against Logging 1.x that uses
`ITimingService` must be rebuilt; `ValidateOnBuild` reports the missing service at start.

## SolTechnology.Core

### C-02: `Result` state is read-only

`IsSuccess`, `Error` and `Data` can no longer be set outside the factories, and `Result`/`Result<T>` have no public
constructor. Object initializers and `with` expressions on these properties stop compiling.

```csharp
// 1.x
var result = new Result<City> { IsSuccess = true, Data = city };
var failed = result with { IsSuccess = false, Error = error };
Task<Result> task = Result<City>.FailAsTask(error);   // the base Result overload
```

```csharp
// 2.0
Result<City> result = Result<City>.Success(city);     // or: Result<City> result = city;
Result<City> failed = Result<City>.Fail(error);
Task<Result<City>> task = Result<City>.FailAsTask(error);
```

JSON whose `IsSuccess` and `Error` disagree (`{}`, `{"IsSuccess":false}`, or a success with an error) now throws
`JsonException`. Every shape that 1.x wrote still reads.

### Error JSON (P-01)

A custom `Error` subtype that is not registered serializes as `$type: "error"` with only the base properties, and
reads back as `Error`. Nothing throws. If you persist Tale state, read [C-26](#c-26-custom-repositories-use-talejsonoptionsdefault).

### No transitive `Microsoft.Extensions.*` (P-13)

`SolTechnology.Core` declares no dependency. If your project compiled only because `SolTechnology.Core` brought a
`Microsoft.Extensions.*` package, add that package reference yourself.

## SolTechnology.Core.Logging

### C-20: `ILoggerExtensions` is `LoggerExtensions`

The operation lifecycle methods live in `LoggerExtensions` with an `extension(ILogger logger)` block.
`CoreLoggingActivitySources.Operations` is internal; `OperationsName` stays public.

```csharp
// 1.x
using SolTechnology.Core.Logging;
using SolTechnology.Core.Logging.Operations;

ILoggerExtensions.OperationStarted(logger, "ImportCities");
ActivitySource source = CoreLoggingActivitySources.Operations;
```

```csharp
// 2.0
using SolTechnology.Core.Logging;
using SolTechnology.Core.Logging.Operations;

logger.OperationStarted("ImportCities");                       // or LoggerExtensions.OperationStarted(logger, ...)
tracing.AddSource(CoreLoggingActivitySources.OperationsName);   // subscribe by name
```

Calls written as `logger.OperationStarted(...)` compile unchanged.

### `ITimingService` is removed (Chronicle)

Chronicle replaces `ITimingService`. `AddSolLogging` registers `IChronicle`.

```csharp
// 1.x
public sealed class CityImporter(ITimingService timingService, ICityRepository repository)
{
    public async Task Import(IReadOnlyList<City> cities, CancellationToken cancellationToken)
    {
        using (timingService.StartContext("SaveCities"))
        {
            await repository.Save(cities, cancellationToken);
        }
        var timings = timingService.GetTimings();
    }
}
```

```csharp
// 2.0
using SolTechnology.Core.Logging.Chronicles;

public sealed class CityImporter(IChronicle chronicle, ICityRepository repository)
{
    public async Task Import(IReadOnlyList<City> cities, CancellationToken cancellationToken)
    {
        using (chronicle.Step("SaveCities"))
        {
            await repository.Save(cities, cancellationToken);
        }
    }
}
```

- Delete `GetTimings()` and `Reset()` calls; the report is written once per root.
- Use `chronicle.BeginRoot("name")` for work that outlives its caller (`Task.Run`, timers).
- `LoggingMiddleware.InvokeAsync` takes `IChronicle chronicle` instead of `ITimingService` as its last parameter.
- Log queries on `{@Timings}` move to EventId 2155 and its `Chronicle` property; EventId 2147 is retired.

[Log.md](Log.md#chronicle) describes Chronicle and the 2.0 log contract.

### P-27: custom `ICorrelationIdService` adds `Clear()`

`ICorrelationIdService` has a new member. A custom implementation no longer compiles without it, and one compiled
against 1.x fails to load with `TypeLoadException`.

```csharp
using SolTechnology.Core.Logging.Correlations;

public sealed class TenantCorrelationIdService : ICorrelationIdService
{
    public void Set(CorrelationId correlationId) { /* ... */ }
    public CorrelationId? Get() { /* ... */ }
    public CorrelationId GetOrGenerate() { /* ... */ }

    // New in 2.0: remove the ambient correlation id. Hangfire calls it after each job.
    public void Clear() { /* ... */ }
}
```

## SolTechnology.Core.CQRS

### `LoggingPipelineBehavior` takes an `IChronicle`

The constructor is `(ILogger<LoggingPipelineBehavior<TRequest, TResponse>> logger, IChronicle chronicle)`.
`AddSolCQRS` registers it for you; only code that builds the behavior by hand (for example a test) changes.

```csharp
// 1.x
var behavior = new LoggingPipelineBehavior<GetCity, Result<City>>(logger);
```

```csharp
// 2.0
var behavior = new LoggingPipelineBehavior<GetCity, Result<City>>(logger, chronicle);
```

### Event cancellation (P-26)

When the dispatch's token is cancelled and an event handler throws `OperationCanceledException`, the dispatcher
stops and `IEventDispatcher.Dispatch` rethrows. A custom `IEventPublisher` that dispatches with a cancellable token
must expect `OperationCanceledException`. The in-memory publisher passes `CancellationToken.None` and is not
affected.

## SolTechnology.Core.AUID

### C-08: `Auid` moves to `SolTechnology.Core.AUID`

`Auid`, `AuidTypeConverter` and `AuidJsonConverter` were in the global namespace. Both converters are `sealed`.
Stored JSON is unchanged.

```csharp
// 1.x
var options = new JsonSerializerOptions { Converters = { new AuidJsonConverter() } };
```

```csharp
// 2.0
using SolTechnology.Core.AUID;

var options = new JsonSerializerOptions { Converters = { new AuidJsonConverter() } };
```

### C-09: no static `Auid.TimeProvider`

```csharp
// 1.x
Auid.TimeProvider = fakeTimeProvider;
var orderId = Auid.New("ORD");
var cityId = Auid.New<City>();
```

```csharp
// 2.0
var orderId = Auid.New("ORD", fakeTimeProvider);
var cityId = Auid.New<City>(fakeTimeProvider);
```

`Auid.New(null, timeProvider)` uses the code `XXX`. The overloads without a `TimeProvider` use the system clock.

### Stored AUID strings

`AuidJsonConverter` throws `JsonException` for an invalid or empty string (P-08); an empty string no longer
becomes `Auid.Empty`. Hosts that ran 1.x under a non-Gregorian current culture (for example th-TH or ar-SA) wrote
AUID strings with a shifted year. 2.0 rejects them in `TryParse` and in JSON, so records that store such strings
cannot be loaded until you migrate the IDs.

## SolTechnology.Core.Tale

Cut Tale hosts over in one step. Stop every 1.x host before a 2.x host serves tale traffic. Do not roll back to
1.x after a 2.x host has written tale state: 2.x writes Tale error discriminators, `StepIndex`, `Version` and
`LeaseExpiresAt`, which 1.x cannot read or keep.

### C-03: chapters take a `CancellationToken`

`IChapter<TContext>.Read` and `Chapter<TContext>.Read` take the run's token.

```csharp
// 1.x
public sealed class ValidateOrder : Chapter<OrderContext>
{
    public override Task<Result> Read(OrderContext context) { /* ... */ }
}
```

```csharp
// 2.0
public sealed class ValidateOrder : Chapter<OrderContext>
{
    public override Task<Result> Read(OrderContext context, CancellationToken cancellationToken) { /* ... */ }
}
```

The token is the run's token. It is also cancelled when the run loses its tale to another host, so pass it on to
I/O calls.

### C-04: interactive chapters take a `CancellationToken`

`IInteractiveChapter<TContext, TChapterInput>.ReadWithInput` and `InteractiveChapter<,>.ReadWithInput` take the same
token.

```csharp
// 1.x
public sealed class ApproveOrder : InteractiveChapter<OrderContext, Approval>
{
    public override Task<Result> ReadWithInput(OrderContext context, Approval userInput) { /* ... */ }
}
```

```csharp
// 2.0
public sealed class ApproveOrder : InteractiveChapter<OrderContext, Approval>
{
    public override Task<Result> ReadWithInput(
        OrderContext context, Approval userInput, CancellationToken cancellationToken) { /* ... */ }
}
```

### C-05: `ITaleRepository` 2.0 signatures

```csharp
// 1.x
Task<TaleInstance?> FindById(Auid taleId);
Task<TaleInstance?> FindByIdempotencyKey(string idempotencyKey);
Task<IReadOnlyList<TaleInstance>> ListAsync(TaleStatus? status = null, string? handlerTypeName = null, int skip = 0, int take = 100);
Task SaveAsync(TaleInstance taleInstance);
Task DeleteAsync(Auid taleId);
```

```csharp
// 2.0
Task<TaleInstance?> FindById(Auid taleId, CancellationToken cancellationToken);
Task<TaleInstance?> FindByIdempotencyKey(string idempotencyKey, CancellationToken cancellationToken);
Task<IReadOnlyList<TaleInstance>> List(TaleStatus? status = null, string? handlerTypeName = null, int skip = 0, int take = 100,
    CancellationToken cancellationToken = default);
Task<Result> Save(TaleInstance taleInstance, CancellationToken cancellationToken);
Task Delete(Auid taleId, CancellationToken cancellationToken);
```

`Save` is a conditional write; see [P-04](#p-04-version-column-and-conditional-save). `TaleManager.CancelStory`
and `TaleManager.GetStoryState` take an optional `CancellationToken cancellationToken = default`; recompile callers.

### C-06: expose handlers over HTTP explicitly

`TaleOptions.RestrictControllerToRegisteredHandlers` is removed and `TaleHandlerRegistry.Register` is internal.
`TaleController` serves only the handlers you expose (P-12); any other handler returns 404.

```csharp
// 1.x
builder.Services.AddSolTale(
    options => options.RestrictControllerToRegisteredHandlers = true,
    typeof(OrderProcessingTale).Assembly);
```

```csharp
// 2.0
using SolTechnology.Core.Tale.Builder;

builder.Services.AddSolTale(assemblies: typeof(OrderProcessingTale).Assembly)
    .ExposeOverHttp<OrderProcessingTale>();
```

`ExposeOverHttp<THandler>()` throws `ArgumentException` for a type that is not a Tale handler.

### C-07: `SchemaBuilder` is internal

`InteractiveChapter<,>.GetRequiredInputSchema()` still builds the schema from `TChapterInput`. Code that called
the extension directly stops compiling.

```csharp
// 1.x
using SolTechnology.Core.Tale.Models;

IReadOnlyList<DataField> schema = typeof(Approval).ToDataFields();
```

```csharp
// 2.0: read it from the chapter, or override GetRequiredInputSchema() to describe the input yourself
IReadOnlyList<DataField> schema = approveOrderChapter.GetRequiredInputSchema();
```

### C-26: custom repositories use `TaleJsonOptions.Default`

`SolTechnology.Core.Tale.Persistence.TaleJsonOptions.Default` is public and read-only. Serialize `History` and
`CurrentChapter` with it, so `TalePausedError` and `TaleCancelledError` keep their types (P-01). With default
options they read back as `Error`.

```csharp
using SolTechnology.Core.Tale.Persistence;

var history = JsonSerializer.Serialize(taleInstance.History, TaleJsonOptions.Default);
var restored = JsonSerializer.Deserialize<List<ChapterInfo>>(historyJson, TaleJsonOptions.Default);
```

### P-03: restart 1.x tales

Chapter history is keyed by step index and the version-free full type name, stored in the new
`ChapterInfo.StepIndex` and `ChapterInfo.ChapterTypeName`. `ChapterId` is display only.

**Action:** a tale persisted by 1.x cannot resume. `ResumeStory` returns an error that says the tale was created by
1.x and must be restarted; the stored tale is left unchanged. Finish the paused 1.x tales you still need before the
cutover, or start them again on 2.x.

### P-04: `Version` column and conditional save

**Action for custom repositories:** add a `Version` column (existing rows default to `0`) and make `Save`
conditional:

- Write only when the stored version equals `TaleInstance.Version`. A missing tale counts as `0`.
- After the write, store `Version + 1` and set it on the passed instance.
- On a mismatch, or when a new tale reuses another tale's idempotency key, return `ConflictError` without writing.
- Never report a conflict for your own write. A save whose outcome is unknown (it may have committed) must throw.

```sql
ALTER TABLE TaleInstances ADD Version BIGINT NOT NULL DEFAULT 0;
```

```csharp
using SolTechnology.Core.Errors;

// UPDATE TaleInstances SET ..., Version = @Version + 1 WHERE TaleId = @TaleId AND Version = @Version
var written = updatedRows == 1 || (taleInstance.Version == 0 && await TryInsert(taleInstance, cancellationToken));
if (!written)
{
    return Result.Fail(new ConflictError { Message = $"Tale {taleInstance.TaleId} was changed by another writer." });
}

taleInstance.Version++;
return Result.Success();
```

The DreamTravel sample's `SQLiteTaleRepository` is a full implementation; it adds the column to existing files on
start. [Tale.md](Tale.md) lists the whole repository contract.

### P-18: nullable `LeaseExpiresAt` column

A `Running` tale holds a lease in `TaleInstance.LeaseExpiresAt` (`DateTimeOffset?`, UTC, `C-29`). Every `Running`
save stores the writer's clock plus `TaleOptions.RunningLeaseTimeout` (default 5 minutes); every other status stores
`null`. `ResumeStory` takes over a `Running` tale only after the lease has expired.

**Action for custom repositories:**

- Add a nullable `LeaseExpiresAt` column. Prefer `datetimeoffset` or `timestamptz`.
- Store and return the same instant on every `Save`, inserts and updates alike, lease renewals included. No database
  default, no local-time conversion.
- With a `DateTime` column, write `UtcDateTime` and read it back with `DateTime.SpecifyKind(value, DateTimeKind.Utc)`.

```sql
ALTER TABLE TaleInstances ADD LeaseExpiresAt DATETIMEOFFSET NULL;
```

Existing `Running` rows without the column value are held until their `LastUpdatedAt` plus the reader's
`RunningLeaseTimeout`, then they can be resumed. Once per host the run reads a claimed or renewed tale back and logs
an error when the stored `LeaseExpiresAt` differs from the written one; treat that error as a repository bug.
Lease renewals call `Save` through a repository resolved from a fresh DI scope. Chapters with side effects must be
idempotent, because a takeover runs the interrupted chapter again.

## SolTechnology.Core.HTTP

### C-10: `HttpClientExtensions` moves to `SolTechnology.Core.HTTP`

`CreateRequest` was in `System.Net.Http`. Add the namespace where you call it.

```csharp
// 1.x
using System.Net.Http;

var request = httpClient.CreateRequest("/cities/krakow");
```

```csharp
// 2.0
using SolTechnology.Core.HTTP;

var request = httpClient.CreateRequest("/cities/krakow");
```

### C-11: upstream health check takes `IHttpClientFactory`

The check creates its named client per probe instead of holding an `HttpClient`.
`AddSolUpstreamHttpHealthCheck<TCheck>` keeps its signature.

```csharp
// 1.x
public sealed class PartnerHealthCheck(HttpClient httpClient, ILogger<PartnerHealthCheck> logger)
    : BaseUpstreamServiceHealthCheck<PartnerHealth>(
        httpClient, "/health", new UpstreamHealthCheckOptions(), logger)
```

```csharp
// 2.0
public sealed class PartnerHealthCheck(IHttpClientFactory httpClientFactory, ILogger<PartnerHealthCheck> logger)
    : BaseUpstreamServiceHealthCheck<PartnerHealth>(
        httpClientFactory, "partner", "/health", new UpstreamHealthCheckOptions(), logger)
```

`"partner"` is the client name used in `AddSolHTTPClient<IPartnerClient, PartnerClient>("partner")`.

### C-12: `RequestBuilder` verbs drop `Async`

```csharp
// 1.x
var city = await httpClient.CreateRequest("/cities/krakow").GetAsync<City>(cancellationToken);
var response = await httpClient.CreateRequest("/cities").WithBody(city).PostAsync(cancellationToken);
Result<City> result = await httpClient.CreateRequest("/cities/krakow").TryGetAsync<City>(cancellationToken);
```

```csharp
// 2.0
var city = await httpClient.CreateRequest("/cities/krakow").Get<City>(cancellationToken);
var response = await httpClient.CreateRequest("/cities").WithBody(city).Post(cancellationToken);
Result<City> result = await httpClient.CreateRequest("/cities/krakow").TryGet<City>(cancellationToken);
```

The same applies to `Put`, `Patch`, `Delete`, `TryPost`, `TryPut`, `TryPatch` and `TryDelete`.

### Resilience handlers added by the host (P-30)

When `UsePolly` is on, `AddSolHTTPClient` removes every `ResilienceHandler` added to the client before its own,
including the standard handler that Aspire ServiceDefaults adds through `ConfigureHttpClientDefaults`. Keep the
ServiceDefaults template unchanged. To use the default handler on a Sol client instead, set `UsePolly = false`; to
use both, add the handler on the named client after `AddSolHTTPClient`.

## SolTechnology.Core.Api

### C-22: `ConfigureSwaggerOptions` is internal

`AddSolVersioning` registers it. Code that created it directly passes the title to `AddSolVersioning` instead.

```csharp
// 1.x
services.AddTransient<IConfigureOptions<SwaggerGenOptions>>(sp =>
    new ConfigureSwaggerOptions(sp.GetRequiredService<IApiVersionDescriptionProvider>(), "Orders API"));
```

```csharp
// 2.0
services.AddSolVersioning(apiTitle: "Orders API");
```

## SolTechnology.Core.Auth

### C-28: `SolTechnology.Core.Authentication` is `SolTechnology.Core.Auth`

The package ID, assembly and namespace changed. Behaviour, the `X-API-KEY` header and the `ApiKey` scheme are the
same. `ApiKeyAuthenticationHandler` and `ApiKeyAuthenticationSchemeOptions` keep their names.

```xml
<!-- 1.x -->
<PackageReference Include="SolTechnology.Core.Authentication" Version="1.0.0" />
<!-- 2.0 -->
<PackageReference Include="SolTechnology.Core.Auth" Version="2.0.0" />
```

```csharp
// 1.x
using SolTechnology.Core.Authentication;

var authConfiguration = builder.Configuration.GetRequiredSection("Authentication").Get<AuthenticationConfiguration>()!;
builder.Services.AddSolAuthentication(authConfiguration);
```

```csharp
// 2.0
using SolTechnology.Core.Auth;

var authConfiguration = builder.Configuration.GetRequiredSection("Authentication").Get<AuthConfiguration>()!;
builder.Services.AddSolAuth(authConfiguration);
```

Replace `IOptions<AuthenticationConfiguration>` with `IOptions<AuthConfiguration>`. `AddSolAuth` throws
`ArgumentException` for a null, empty or whitespace `ApiKey` (P-16). Keeping `SolTechnology.Core.Authentication`
next to 2.x packages warns with `SOLCORE001`.

### C-21: `ApiKey` is a property; the handler has no logger parameter

`ApiKeyAuthenticationSchemeOptions.ApiKey` is a `{ get; set; }` property. Assignments compile unchanged; recompile.
A class derived from `ApiKeyAuthenticationHandler` drops the logger argument and uses the inherited `Logger`.

```csharp
// 1.x
public sealed class AuditedApiKeyHandler(
    IOptionsMonitor<ApiKeyAuthenticationSchemeOptions> optionsMonitor,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder,
    ILogger<ApiKeyAuthenticationHandler> logger)
    : ApiKeyAuthenticationHandler(optionsMonitor, loggerFactory, encoder, logger);
```

```csharp
// 2.0
public sealed class AuditedApiKeyHandler(
    IOptionsMonitor<ApiKeyAuthenticationSchemeOptions> optionsMonitor,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder)
    : ApiKeyAuthenticationHandler(optionsMonitor, loggerFactory, encoder);
```

## SolTechnology.Core.Cache

### C-13: lock and idempotency methods drop `Async`

```csharp
// 1.x
await using var handle = await lockService.TryAcquireLockAsync("import", TimeSpan.FromMinutes(1), ct);
if (await idempotencyStore.TryAddAsync(key, ct))
{
    await idempotencyStore.SetResponseAsync(key, response, ct);
}
var stored = await idempotencyStore.GetAsync(key, ct);
await idempotencyStore.RemoveAsync(key, ct);
```

```csharp
// 2.0
await using var handle = await lockService.TryAcquireLock("import", TimeSpan.FromMinutes(1), ct);
if (await idempotencyStore.TryAdd(key, ct))
{
    await idempotencyStore.SetResponse(key, response, ct);
}
var stored = await idempotencyStore.Get(key, ct);
await idempotencyStore.Remove(key, ct);
```

`TryAcquireLock` throws `ArgumentOutOfRangeException` for an expiry that is zero, negative or longer than 365 days.

### P-07: cold cache; set `InstanceName`

`ISingletonCache` and `IRedisCache` keys are `{TKey type}:{TItem type}:{JSON key}` with version-free type names, and
Redis prepends `InstanceName`. `DistributedCacheConfiguration.InstanceName` has no default (1.x used
`"SolTechnology:"`) and must be non-empty at start.

**Action:**

- Expect a cold cache after the upgrade: existing entries are orphaned and expire on their own.
- Set `InstanceName`. It also prefixes the Redis lock (`{InstanceName}lock:{name}`) and idempotency
  (`{InstanceName}idempotency:{key}`) keys.
- During a rolling deploy, keep `InstanceName = "SolTechnology:"`. Any other value makes 1.x and 2.x instances miss
  each other's locks and idempotency records.

```csharp
builder.Services.AddSolDistributedCache(new DistributedCacheConfiguration
{
    ConnectionString = redisConnectionString,
    InstanceName = "SolTechnology:"   // the 1.x default keeps lock and idempotency keys
});
```

## SolTechnology.Core.SQL

### C-15: `IUnitOfWork` has `Begin`

In 1.x `Begin` existed only on the concrete `UnitOfWork`. `IUnitOfWork` now has
`IUnitOfWork Begin(IsolationLevel isolationLevel = IsolationLevel.ReadCommitted)` (`System.Transactions`) and extends
`IDisposable`.

```csharp
// 1.x
using var scope = ((UnitOfWork)unitOfWork).Begin();
// ... work ...
scope.Complete();
```

```csharp
// 2.0
using var scope = unitOfWork.Begin();
// ... work on connections from ISQLConnectionFactory ...
scope.Complete();
```

Disposing without `Complete` rolls back. A second `Begin` on an open scope throws `InvalidOperationException`.

### C-16: `SQLConnectionFactory` and `UnitOfWork` are internal

Code that named the concrete types (a cast, a `new`, a test double) uses `ISQLConnectionFactory` and `IUnitOfWork`.
`AddSolSQL` registers both, as in 1.x.

```csharp
// 1.x
var unitOfWork = (UnitOfWork)serviceProvider.GetRequiredService<IUnitOfWork>();
```

```csharp
// 2.0
var unitOfWork = serviceProvider.GetRequiredService<IUnitOfWork>();
```

### C-17: `DeployDacpac` takes a logger and is safe by default

```csharp
// 1.x
await SQLProjectDeployer.DeployDacpacAsync(dacpacPath, connectionString, "Orders", ct);
```

```csharp
// 2.0
await SQLProjectDeployer.DeployDacpac(dacpacPath, connectionString, "Orders", logger, ct: ct);

// allow data loss on purpose
await SQLProjectDeployer.DeployDacpac(dacpacPath, connectionString, "Orders", logger,
    new DacDeployOptions { BlockOnPossibleDataLoss = false }, ct);
```

Without `deployOptions`, the deployment fails with `DacServicesException` when a change could lose data, never drops
the database or objects missing from the package, and upgrades an existing database in place. 1.x dropped and
recreated the database on every deploy. Entra ID authentication needs `Microsoft.Data.SqlClient.Extensions.Azure`
in your project.

## SolTechnology.Core.Blob

### C-18: extensions in `SolTechnology.Core.Blob`, with cancellation

`BlobContainerClientExtensions` moved from `Azure.Storage.Blobs` to `SolTechnology.Core.Blob`, and
`BlobConnectionFactory` is internal; inject `IBlobConnectionFactory`.

```csharp
// 1.x
using Azure.Storage.Blobs;
using SolTechnology.Core.Blob;
using SolTechnology.Core.Blob.Connection;

var container = blobConnectionFactory.GetConnection("cities");
var city = await container.ReadFromBlob<City>("krakow");
await container.WriteToBlob("krakow", city, SerializationFormat.Avro);
```

```csharp
// 2.0
using SolTechnology.Core.Blob;
using SolTechnology.Core.Blob.Connection;

var container = blobConnectionFactory.GetConnection("cities");   // IBlobConnectionFactory
var city = await container.ReadFromBlob<City>("krakow", ct);
await container.WriteToBlob("krakow", city, SerializationFormat.Avro, ct);
```

Blobs written by 1.x still read.

## SolTechnology.Core.MessageBus

### C-14: broker, publisher and receiver are internal

`MessageBusBroker`, `IMessageBusBroker` (with `EnsureInitializedAsync`), `MessagePublisher` and `MessageBusReceiver`
are internal. `AddSolMessageBus` registers them, as in 1.x; remove code that names them. Publish through
`IMessagePublisher`. The module initialises the broker on the first publish and when the receiver starts.

```csharp
// 1.x: code that named the implementation types
services.AddSingleton<IMessagePublisher, MessagePublisher>();
```

```csharp
// 2.0: AddSolMessageBus registers IMessagePublisher; inject it
using SolTechnology.Core.MessageBus.Publish;

public sealed class PlaceOrderService(IMessagePublisher messagePublisher)
{
    public Task Place(OrderPlaced message, CancellationToken ct) => messagePublisher.Publish(message, ct);
}
```

### P-17: set `MaxDeliveryCount` to the entity's value

The receiver dead-letters a failing message when `DeliveryCount >= MessageBusConfiguration.MaxDeliveryCount`
(default 10), instead of always abandoning it and leaving the broker to dead-letter it. The dead-letter reason is
`HandlerFailedMaxDelivery` and the description is the handler exception's message.

**Action:**

- Set `MaxDeliveryCount` to the max delivery count of your queues and subscriptions. A lower value dead-letters
  earlier than the broker would.
- Dead-letter tooling that filters on `MaxDeliveryCountExceeded` must also accept `HandlerFailedMaxDelivery`.
- With `CreateResources = true`, new queues and subscriptions get `MaxDeliveryCount`; existing entities are not
  changed.

```csharp
builder.Services.AddSolMessageBus(new MessageBusConfiguration
{
    ConnectionString = serviceBusConnectionString,
    MaxDeliveryCount = 10   // the entity's max delivery count
});
```

## SolTechnology.Core.Hangfire

### C-19: `IJob.Execute` returns `Task<Result>`

```csharp
// 1.x
public sealed class FetchTrafficJob(ITrafficClient client) : IJob
{
    public async Task Execute(CancellationToken cancellationToken)
    {
        await client.Fetch(cancellationToken);
    }
}
```

```csharp
// 2.0
public sealed class FetchTrafficJob(ITrafficClient client) : IJob
{
    public async Task<Result> Execute(CancellationToken cancellationToken)
    {
        await client.Fetch(cancellationToken);
        return Result.Success();
    }
}
```

A failed `Result` with `Error.Recoverable = true` is retried up to 3 times when `UseSolFilters` is called; any other
failed `Result` ends the run as `Succeeded`. A job that throws is still not retried. `AddSolRecurringJob<TJob>`
gains `string? jobId = null, TimeZoneInfo? timeZone = null`; source calls compile unchanged, but assemblies built
against 1.x must be rebuilt.

```csharp
services.AddSolRecurringJob<FetchTrafficJob>("*/5 * * * *", jobId: "traffic-fetch", timeZone: TimeZoneInfo.Utc);
```

### P-05: 1.x event jobs keep running

New event jobs target `DispatchInScope(IEvent, CancellationToken)`. The 1.x `DispatchInScope(IEvent)` overload stays
for 2.x and is removed in 3.0.

**Action:** none. Event jobs that 1.x enqueued still run on 2.x servers. No queue drain is needed before the upgrade.

### P-06: recurring job ids move to the full type name

A recurring job's id is the version-free full type name (namespace, name and generic arguments). When that is longer
than 86 characters (Hangfire.SqlServer keeps `recurring-job:<id>` in an `nvarchar(100)` key), the id is the type name,
`-`, and the first 12 hex characters of the full name's SHA-256, for example `GenericJob`1-ac9290f02c71`. Pass
`jobId:` to choose the id; one longer than 86 characters throws `ArgumentException`. The cron time zone is
`timeZone ?? UTC`.

**Action:**

- None for 1.x entries: at start the module removes each legacy `Type.Name` entry that runs the same job, and
  registers the job under its new id. A legacy entry of another job type with the same name is kept.
- A job you stop registering, rename or move stays in storage. Delete it in the dashboard, or turn on the opt-in
  cleanup. With it on, every instance of the application must register the same jobs:

```csharp
services.Configure<RecurringJobsOptions>(o => o.RemoveStaleRecurringJobs = true);
```

- If you remove the last `AddSolRecurringJob` call, nothing cleans up at start; delete the old entries in the
  dashboard.

### Deploy order and rollback

- **Deploy order:** deploy Hangfire servers (workers) before processes that only enqueue. A 1.x server cannot run
  event jobs enqueued by 2.x; they fail and are retried by Hangfire's global retry filter (10 attempts over several
  hours by default) until a 2.x server takes them. A job that runs out of attempts can be requeued from the dashboard.
- **Rollback:** drain event jobs first. Stop the processes that publish and let the 2.x servers empty the event queues
  and scheduled retries. After the rollback, delete the 2.x recurring ids (full type names) from the dashboard, or
  both the old and the new entry fire.

[Hangfire.md](Hangfire.md) has the same rules in its "Upgrading from 1.x" table.

## Testing kits

### C-23: fixture methods drop `Async`

| Type | 1.x | 2.0 |
|---|---|---|
| `AzuriteFixture` | `InitializeAsync`, `ClearAsync`, `CreateBlobContainerAsync` | `Initialize`, `Clear`, `CreateBlobContainer` |
| `RedisFixture` | `InitializeAsync`, `FlushAsync` | `Initialize`, `Flush` |
| `SQLFixture` | `InitializeAsync`, `ResetAsync` | `Initialize`, `Reset` |
| `ServiceBusFixture` | `InitializeAsync()` | `Initialize(CancellationToken ct = default)` |
| `ContainerLifecycleHelper` | `EnsureRunningAsync`, `WaitForAmqpReadyAsync`, `WaitForHealthyAsync` | `EnsureRunning`, `WaitForAmqpReady`, `WaitForHealthy` |

```csharp
// 1.x
await sqlFixture.InitializeAsync();
await sqlFixture.ResetAsync();
```

```csharp
// 2.0
await sqlFixture.Initialize();
await sqlFixture.Reset();
```

### C-24: `WireMockServer` is read-only; `FakeApiBase.BaseUrl` is gone

`WireMockStartup.WireMockServer` is a get-only property; `Run` sets it. Remove `BaseUrl` overrides from your fakes.

```csharp
// 1.x
public sealed class PartnerFakeApi : FakeApiBase, IPartnerFakeApi
{
    protected override string BaseUrl => "/partner";
    // ...
}
```

```csharp
// 2.0
public sealed class PartnerFakeApi : FakeApiBase, IPartnerFakeApi
{
    // ...
}
```

### Strict WireMock matching (P-11)

`WireMockStartup` and `WireMockFixture` match strictly, so a request that misses any matcher of a stub gets 404
instead of the closest stub's response. To go back, use the new overload (`C-33`):

```csharp
var settings = WireMockStartup.DefaultSettings();
settings.AllowPartialMapping = true;
wireMockFixture.Initialize(settings);
```

WireMock splits query values on commas, so a `WithParam` value that contains a comma never matches strictly; pass
the comma-split values instead.

### Ryuk is on (P-28)

The kits no longer switch Ryuk off, so disposed containers are removed. Under Docker Desktop Enhanced Container
Isolation, which blocks the Ryuk image, set `TESTCONTAINERS_RYUK_DISABLED=true`. `AzuriteFixture` starts Azurite
3.37.0 by default; a custom `image` needs 3.37.0 or later for the 2.0 packages.

## Start-time validation

These settings were accepted by 1.x and failed later, or never. In 2.0 they stop the host at start with
`OptionsValidationException`. Check your configuration before you deploy.

| Package | Setting | 2.0 rule | ID |
|---|---|---|---|
| HTTP | Custom options of `AddSolHTTPClient<TIClient, TClient, TOptions>` (`HTTPClients:{name}:Options`) | Validated with their data annotations (`[Range]`, `[Required]`, ...) | P-19 |
| HTTP | `HttpPolicyConfiguration` | Polly 8 ranges: `RequestTimeout` and `OverallRequestBudget` 10 ms to one day; `CircuitBreakerDelayDuration` and `CircuitBreakerSamplingDuration` 500 ms to one day; `RetryInitialDelay` 0 ms to one day; `RetryTimeout` 1 ms to one day | |
| Cache | `CacheConfiguration.ExpirationSeconds`, `DistributedCacheConfiguration.ExpirationSeconds` | Greater than zero. A `CacheConfiguration` passed to `AddSolLocalCache(config)` without `ExpirationSeconds` fails; `AddSolLocalCache()` without a configuration keeps the 20-minute default | P-20 |
| Cache | `DistributedCacheConfiguration.InstanceName`, `ConnectionString` | Non-empty | P-07 |
| SQL | `SQLConfiguration.ConnectionString` | Non-empty and parsable by `SqlConnectionStringBuilder` (an unknown keyword fails). `AddSolSQL(null)` throws `ArgumentNullException` | P-23 |
| MessageBus | `MessageBusConfiguration.ConnectionString`, `MaxDeliveryCount` | Non-empty; greater than zero | P-24 |
| Blob | `BlobConfiguration.ConnectionString` | Non-empty and parsable by `Azure.Storage.Blobs` | |
| Auth | `AuthConfiguration.ApiKey` | Not null, empty or whitespace (`ArgumentException` at registration) | P-16 |
| Logging | `ChronicleOptions` (`Logging:Core:Chronicle`) | The ranges in [Log.md](Log.md#chronicle) | |

`MaxRequestRetries = 0` now sends each request once; in 1.x it failed every request.

P-23 also changes runtime behaviour: `CreateConnection` retries only transient `SqlException`s, so a wrong password
fails at once instead of after about 39 seconds. `SqlErrorTranslator.Execute` translates only `2627`, `2601`, `1205`
and `-2`; any other `SqlException` (for example `208`, `229` or `547`) propagates instead of becoming a failed
`Result`. Callers that branched on that plain `Error` catch the exception instead.
