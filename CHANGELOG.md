# Changelog

Notable changes to the `SolTechnology.Core.*` packages. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the packages use
[Semantic Versioning](https://semver.org/). The supported packages share one version.

## [2.0.0] - 2026-12-03

A major release. All 20 packages move to 2.0.0 together, including `SolTechnology.Core.Logging`
(was 1.2.0) (C-01). Upgrade every `SolTechnology.Core.*` package at once: a mixed 1.x/2.x graph compiles but
fails at runtime, and 2.x packages warn with `SOLCORE001` when it happens. `SolTechnology.Core.Authentication`
is now `SolTechnology.Core.Auth`. The [migration guide](docs/migration-2.0.md) has the code changes and the
actions for persisted data. IDs in brackets point to the delivery records under `docs/features/`.

### Security

- **HTTP:** `POST`, `PATCH` and `CONNECT` are no longer retried after an exception or a timeout unless
  `HttpPolicyConfiguration.RetryOnUnsafeVerbs` is on (S3, P-10).
- **HTTP, Api:** upstream URIs and query strings no longer reach `ProblemDetails` or exception messages.
  `HttpRequestFailedException.Message` has no query string, fragment or user info, and every mapped exception
  gets a fixed `ProblemDetails.title` (S4, P-09).
- **Auth:** the API key is compared as a SHA-256 hash in constant time. A blank configured scheme key never
  authenticates, and `AddSolAuth` rejects a null, empty or whitespace `ApiKey` at registration (S5, P-16).
- **DreamTravel sample:** the developer exception page runs only in Development; other environments answer
  with a generic ProblemDetails 500 (S6). No package changes.

### Fixed

- **MessageBus:** `IMessageBusBroker` resolves from DI, and the health check gets a `ServiceBusClient` that
  the module registers itself (B1, B2). The correlation service is registered.
- **SQL:** the `IUnitOfWork` resolved from DI can open a transaction: `Begin` is on the interface (B3, C-15).
- **Logging:** `AddSolLogging(IConfiguration)` registers everything its middleware needs. In 1.x every request
  failed after it (B4).
- **Hangfire:** `AddSolRecurringJob(..., preventOverlap: true)` prevents overlapping runs (B5, P-25). The
  correlation service is registered.
- **Blob:** the container cache is thread-safe, creates each container once, and drops a failed creation.
  `WriteToBlob` recreates a container that was deleted after it was cached (B6).
- **Core:** an `Error` subtype that is not registered serializes as its nearest registered ancestor instead of
  throwing `NotSupportedException`. `AggregateError.InnerErrors` survives a JSON round trip (B7, P-01).
- **Tale:** each `Handle` call has its own context and state, and only runs started through `TaleManager` are
  persisted, so direct runs no longer pile up in the repository (B8, B9, P-02).
- **AUID:** `ToString` formats with the invariant culture, and `TryParse` rejects a time before 2001-01-01 or
  after 2137-02-07 06:28:15 UTC instead of overwriting the code bits (B10, B11).
- **CQRS:** a request without a handler throws `InvalidOperationException` that names the request type and the
  registration call, instead of `NullReferenceException`. Behaviors and event handlers that implement their
  interface explicitly are invoked. A synchronous throw in a behavior or event handler surfaces as the original
  exception, not `TargetInvocationException`. A type that implements both `IQuery<T>` and `ICommand<T>` reaches
  the handler that matches the `Send` overload.
- **Tale:** only the caller's token cancels a run. `ResumeStory` refuses a `Failed` tale with `ConflictError`.
  A chapter that throws no longer exposes the exception text: the result, the HTTP body and the stored
  `ChapterInfo.Error` read "Chapter [X] failed unexpectedly." with the trace ID as `CorrelationId`. A run cancelled
  between saves stores `Cancelled`, and an exception outside a chapter stores `Failed` (both could store
  `Completed`). A synchronous throw from `ReadWithInput` is handled like an asynchronous one. The schema walk stops
  on self-references and at depth 8. `AddSolTale()` scans the caller's assembly. The controller binds with
  `TaleJsonOptions.Default`, and bad resume input keeps the tale paused with a `ValidationError`.
  `GET` and `DELETE /api/tale/{id}` return 404 for a tale whose handler is not exposed, and `DELETE` of a missing
  tale returns 404 instead of 400.
- **HTTP:** an `HttpClient.Timeout` in a `Try*` verb maps to a recoverable `TimeoutError`; the caller's own
  cancellation still throws. Retry-predicate buffering is capped at 8 KiB. Upstream health responses are disposed.
  `MaxRequestRetries = 0` sends each request once (it used to fail every request). The caller's own cancellation no
  longer counts for the circuit breaker or logs a retry. The `Try*` verbs map an open circuit to the recoverable
  error "Upstream circuit open". The `soltechnology.core.http.retries` counter tags exception retries with the
  request method instead of `?`. An unexpected exception while reading an error body propagates instead of being
  swallowed.
- **Api:** `ResultConversionFilter` keeps 201 and 202 results with their `Location`, and the MVC filters are
  resolved from DI.
- **Cache:** `SingletonCache` and `ScopedCache` run one factory per key for concurrent misses and evict a faulted
  or cancelled result. The in-process lock honours its expiry, releases once, and cannot release a newer holder.
  Redis being down at start no longer makes the lock, the idempotency store and the health check throw; they fail
  open while the connection retries. While the connection is down, Redis calls are skipped at once instead of
  waiting 5 to 11 seconds for the client timeouts. `TryAcquireLock` throws `ArgumentOutOfRangeException` for an
  expiry that is zero, negative or longer than 365 days, in both implementations. Disposing a Redis lock handle
  twice releases once.
- **SQL:** `CreateConnection` disposes the connection when it gives up. A failed commit leaves the unit of work
  reusable. `Rollback` and `Dispose` without `Begin` do nothing, and a second `Begin` throws.
- **SQL:** `CreateConnection` retries a refused connection on Linux, where SqlClient reports it as error number 0
  with an inner `SocketException`.
- **Blob:** `WriteToBlob` throws `ArgumentOutOfRangeException` for an undefined `SerializationFormat` before it sends
  a request (1.x uploaded an empty blob). A write uploads the format key with the content in one call, merged into
  the blob's metadata, and a read takes content and metadata from one download. Blobs written by 1.x still read.
- **MessageBus:** a handler that returns after the host starts stopping now completes its message, so rolling
  deploys no longer process it twice. When completing a handled message fails, the receiver logs a Warning and the
  message is delivered again; it is no longer abandoned or dead-lettered. A broker initialisation that fails halfway
  can be retried without duplicate senders. With `CreateResources = true`, instances that start at once no longer
  fail when another instance creates the same entity.
- **Hangfire:** the correlation filter restores the worker's ambient correlation id after each job. A default
  recurring job id longer than Hangfire.SqlServer's key no longer stops the host with "String or binary data would
  be truncated".
- **HTTP:** without Polly, an `HttpClient.Timeout` is recorded as a failed Chronicle step with `TimeoutException`,
  also when the timer fires a few milliseconds early.
- **Logging:** `SkipPaths` and `LogDetail` endpoints match whole path segments (`/api/v1/Trip` no longer covers
  `/api/v1/Trips`). A client that disconnects while the body is read for scope enrichment produces the usual single
  abort Warning instead of an unlogged exception. `PiiMask.Partial` throws for a negative `keepChars` and reveals
  nothing unless the value is longer than `4 * keepChars`.
- **AUID:** `Dictionary<Auid, T>` serializes with System.Text.Json. `Auid.New` with a `TimeProvider` encodes the UTC
  instant also when the provider reports a non-zero offset, and a clock before 2001-01-01 throws
  `InvalidOperationException` instead of producing a wrong ID.
- **Testing kits:** `APIFixture.Dispose` disposes its `WebApplicationFactory`, so the in-memory host and its hosted
  services stop. `ServiceBusFixture` keeps its state per instance and removes the emulator's MSSQL sidecar and
  network on dispose.
- **All packages:** every package ships its XML documentation, and every module page that is packed as a NuGet
  README compiles against the 2.0 API.

### Breaking

Public API changes. The [migration guide](docs/migration-2.0.md) has before and after code for each.

- **Core:** `Result.IsSuccess`, `Result.Error` and `Result<T>.Data` can no longer be set outside the factories,
  and `Result`/`Result<T>` have no public constructor. `Result<T>.FailAsTask(Error)` returns `Task<Result<T>>`
  (C-02).
- **Tale:** `IChapter<TContext>.Read`, `Chapter<TContext>.Read`, `IInteractiveChapter<,>.ReadWithInput` and
  `InteractiveChapter<,>.ReadWithInput` take a `CancellationToken` (C-03, C-04).
- **Tale:** `ITaleRepository` methods take a `CancellationToken` and drop the `Async` suffix: `FindById`,
  `FindByIdempotencyKey`, `List`, `Save` (now `Task<Result>`, a conditional write on `TaleInstance.Version`) and
  `Delete`. `TaleManager.CancelStory` and `GetStoryState` take an optional `CancellationToken` (C-05).
- **Tale:** `TaleOptions.RestrictControllerToRegisteredHandlers` is removed; expose handlers with
  `ITaleBuilder.ExposeOverHttp<THandler>()`. `TaleHandlerRegistry.Register` is internal (C-06).
- **Tale:** `SchemaBuilder` is internal (C-07).
- **AUID:** `Auid`, `AuidTypeConverter` and `AuidJsonConverter` move from the global namespace to
  `SolTechnology.Core.AUID`; both converters are `sealed` (C-08).
- **AUID:** the static `Auid.TimeProvider` is removed; use `Auid.New(string? code, TimeProvider timeProvider)` or
  `Auid.New<T>(TimeProvider timeProvider)` (C-09).
- **HTTP:** `HttpClientExtensions` moves from `System.Net.Http` to `SolTechnology.Core.HTTP` (C-10).
- **HTTP:** `BaseUpstreamServiceHealthCheck<TReport>` takes `IHttpClientFactory httpClientFactory, string
  httpClientName` instead of `HttpClient` (C-11).
- **HTTP:** `RequestBuilder` verbs drop the `Async` suffix: `Get`, `Post`, `Put`, `Patch`, `Delete` (with their
  `<TResponse>` overloads) and `TryGet`, `TryPost`, `TryPut`, `TryPatch`, `TryDelete` (C-12).
- **Cache:** `IDistributedLockService.TryAcquireLockAsync` is `TryAcquireLock`; `IIdempotencyStore` methods are
  `TryAdd`, `Get`, `SetResponse` and `Remove` (C-13).
- **MessageBus:** `MessageBusBroker`, `IMessageBusBroker`, `MessagePublisher` and `MessageBusReceiver` are
  internal; publish through `IMessagePublisher` (C-14).
- **SQL:** `IUnitOfWork` gains `Begin(IsolationLevel isolationLevel = IsolationLevel.ReadCommitted)` and extends
  `IDisposable` (C-15). `SQLConnectionFactory` and `UnitOfWork` are internal (C-16).
- **SQL:** `SQLProjectDeployer.DeployDacpacAsync(string, string, string, CancellationToken)` is
  `DeployDacpac(string dacpacPath, string connectionString, string databaseName, ILogger logger,
  DacDeployOptions? deployOptions = null, CancellationToken ct = default)`. Without options it blocks on possible
  data loss and upgrades an existing database in place instead of recreating it (C-17).
- **Blob:** `BlobConnectionFactory` is internal. `BlobContainerClientExtensions` moves from `Azure.Storage.Blobs` to
  `SolTechnology.Core.Blob`, and `ReadFromBlob<T>` and both `WriteToBlob` overloads take
  `CancellationToken ct = default` (C-18).
- **Hangfire:** `IJob.Execute(CancellationToken)` returns `Task<Result>`. `AddSolRecurringJob<TJob>` gains the
  optional `string? jobId = null, TimeZoneInfo? timeZone = null` (binary break) (C-19).
- **Logging:** `ILoggerExtensions` is `LoggerExtensions` with an `extension(ILogger logger)` block.
  `CoreLoggingActivitySources.Operations` is internal; `OperationsName` stays public (C-20).
- **Logging:** `ITimingService` is removed; use `IChronicle` (see Chronicle).
- **Logging:** `ICorrelationIdService` gains `void Clear()`. A custom implementation must add it (P-27).
- **Auth:** `ApiKeyAuthenticationSchemeOptions.ApiKey` is a property instead of a field. The
  `ApiKeyAuthenticationHandler` constructor drops its `ILogger<ApiKeyAuthenticationHandler>` parameter and uses the
  inherited `Logger` (C-21).
- **Api:** `ConfigureSwaggerOptions` is `internal sealed` (C-22).
- **Testing kits:** fixture methods drop the `Async` suffix: `AzuriteFixture.Initialize`, `Clear` and
  `CreateBlobContainer`, `RedisFixture.Initialize` and `Flush`, `SQLFixture.Initialize` and `Reset`,
  `ServiceBusFixture.Initialize` (now with `CancellationToken ct = default`), and
  `ContainerLifecycleHelper.EnsureRunning`, `WaitForAmqpReady` and `WaitForHealthy` (C-23).
- **HTTP.Testing:** `WireMockStartup.WireMockServer` is a get-only property instead of a field. The unused abstract
  `FakeApiBase.BaseUrl` is removed (C-24).
- **Auth:** the package `SolTechnology.Core.Authentication` is renamed to `SolTechnology.Core.Auth` (package ID,
  assembly and namespace). `AddSolAuthentication(AuthenticationConfiguration)` is `AddSolAuth(AuthConfiguration)`,
  and `AuthenticationConfiguration` is `AuthConfiguration`. `SolTechnology.Core.Authentication` stays at 1.x and is
  deprecated on nuget.org (C-28).

### Additive

- **Tale:** public `SolTechnology.Core.Tale.Persistence.TaleJsonOptions.Default`, the read-only
  `JsonSerializerOptions` that keeps the Tale error types. Custom repositories should serialize with it (C-26).
- **MessageBus:** `MessageBusConfiguration.MaxDeliveryCount` (`int`, default 10). The receiver dead-letters a failing
  message on that delivery (C-27).
- **Tale:** `TaleInstance.LeaseExpiresAt` (`DateTimeOffset?`, UTC), the persisted lease expiry of a `Running` tale.
  `TaleOptions.RunningLeaseTimeout` (default 5 minutes) accepts 1 second to 49 days (C-29).
- **Tale:** `ChapterInfo.StepIndex` (`int?`) and `ChapterInfo.ChapterTypeName` (`string?`), the new key of the
  chapter history (P-03).
- **Hangfire:** `RecurringJobsOptions` with `RemoveStaleRecurringJobs` (default `false`), set through
  `services.Configure<RecurringJobsOptions>(...)` (C-32).
- **HTTP.Testing:** `WireMockFixture.Initialize(WireMockServerSettings settings)`; `Initialize(int port = 0)` calls it
  with `WireMockStartup.DefaultSettings(port)` (C-33).

### Behaviour

- **Core:** custom `Error` subtypes serialize as `$type: "error"` with only the base properties. Tale errors keep
  their types through `TaleJsonOptions.Default`, which `TaleInstance.Clone()` uses (P-01). Deserializing a `Result`
  whose `IsSuccess` and `Error` disagree (`{}`, `{"IsSuccess":false}`, or a success with an error) throws
  `JsonException`; every shape that 1.x and 2.0 write still reads. OpenAPI schemas mark `isSuccess` and `data` as
  `readOnly`.
- **Tale:** only `TaleManager` runs are persisted; custom repositories no longer receive direct `Handle` runs (P-02).
- **Tale:** chapter history is keyed by step index and the version-free full type name. A tale persisted by 1.x
  cannot resume: `ResumeStory` returns an error that says it must be restarted, and the stored tale is left as is
  (P-03).
- **Tale:** `TaleInstance.Version` is persisted and `Save` is a conditional write. Custom repositories add a
  `Version` column (P-04). `TaleManager` stores a new tale with its idempotency key before the first chapter runs, so
  a concurrent `StartStory` with the same key returns the first tale, and a `CancelStory` during a run is no longer
  overwritten.
- **Hangfire:** new event jobs target `DispatchInScope(IEvent, CancellationToken)`. Event jobs enqueued by 1.x still
  run; the 1.x overload is removed in 3.0 (P-05).
- **Hangfire:** recurring job ids are the version-free full type name, shortened to at most 86 characters, or the
  `jobId` you pass; an explicit id longer than 86 characters throws `ArgumentException`. The cron time zone defaults
  to UTC. At start, each 1.x `Type.Name` entry that runs the same job is removed. Removing jobs the application no
  longer registers is opt-in (P-06, C-32).
- **Cache:** `ISingletonCache` and `IRedisCache` keys are `{TKey type}:{TItem type}:{JSON key}`, and Redis prepends
  `InstanceName`. Existing entries are orphaned. `DistributedCacheConfiguration.InstanceName` has no default and is
  required at start. `InstanceName = "SolTechnology:"` keeps the 1.x lock and idempotency keys (P-07).
- **AUID:** `AuidJsonConverter` throws `JsonException` for an invalid or empty string; an empty string no longer
  becomes `Auid.Empty`. `AuidTypeConverter.ConvertFrom` still throws `FormatException` and names the value (P-08).
  AUID strings that 1.x wrote under a non-Gregorian culture (for example th-TH) are rejected.
- **Api:** the `ProblemDetails.title` of every mapped exception is a fixed text. 5xx: "Upstream dependency failed",
  "Upstream dependency timed out" or "An unexpected error occurred". 4xx: the HTTP reason phrase. The exception
  message appears only under `extensions.exception` when `IncludeExceptionDetails` is on (P-09).
- **HTTP:** `POST` and `PATCH` are not retried after an exception or a timeout (P-10).
- **HTTP.Testing:** `WireMockStartup` and `WireMockFixture` match strictly (`AllowPartialMapping = false`), so a
  request that misses any matcher gets 404 (P-11).
- **Tale:** `TaleController` serves only handlers opted in with `ExposeOverHttp<THandler>()`; others return 404
  (P-12).
- **Core:** `SolTechnology.Core` declares no dependency and no longer brings `Microsoft.Extensions.*` transitively
  (P-13).
- **Logging:** an inbound `X-Correlation-Id` with characters outside `[A-Za-z0-9._:-]`, or with several values, is
  replaced. Resolution order: inbound trace context, then a valid `X-Correlation-Id` (used and echoed), then the
  request `Activity` trace id, then a generated id (P-14).
- **Logging:** a failed request logs one Error entry, not two; a client abort logs only its Warning (P-15).
- **Auth:** a whitespace-only `ApiKey` stops the host at registration instead of answering 401 to every request
  (P-16).
- **MessageBus:** a failing message is dead-lettered on delivery `MaxDeliveryCount` with reason
  `HandlerFailedMaxDelivery` and the handler exception's message, instead of the broker's
  `MaxDeliveryCountExceeded` (P-17). With `CreateResources = true`, new queues and subscriptions get
  `MaxDeliveryCount`; existing entities are not changed.
- **Tale:** a `Running` tale holds a lease in `TaleInstance.LeaseExpiresAt`. `ResumeStory` takes over a `Running`
  tale only after the lease expires; a row without it waits until `LastUpdatedAt` plus `RunningLeaseTimeout`. A
  running tale renews its lease every third of the timeout, and a run that lost its tale cancels the chapter's token
  and returns `ConflictError`. Custom repositories add a nullable `LeaseExpiresAt` column (P-18).
- **HTTP:** the custom options of `AddSolHTTPClient<TIClient, TClient, TOptions>` are validated with their data
  annotations at start (P-19). `HttpPolicyConfiguration` values outside the Polly 8 ranges stop the host at start.
- **Cache:** `CacheConfiguration.ExpirationSeconds` and `DistributedCacheConfiguration.ExpirationSeconds` must be
  greater than zero at start. A partial `CacheConfiguration` without `ExpirationSeconds` fails at start;
  `AddSolLocalCache()` without a configuration keeps the 20-minute default (P-20).
- **SQL:** `SQLConfiguration.ConnectionString` must be non-empty and parsable at start, and `AddSolSQL(null)` throws.
  `CreateConnection` retries only transient errors (EF Core's set plus `-2`, `53`, `258` and `10061`).
  `SqlErrorTranslator` puts a fixed text into `Error.Description`, and `Execute` translates only `2627`, `2601`,
  `1205` and `-2`; any other `SqlException` propagates (P-23).
- **MessageBus:** an empty `ConnectionString` or a `MaxDeliveryCount` of zero or less stops the host at start
  (P-24).
- **Blob:** `BlobConfiguration.ConnectionString` is validated at start; a null, empty, whitespace or unparsable
  value stops the host.
- **Hangfire:** `PreventOverlapJobFilter` holds a non-blocking storage lock for the run instead of scanning every
  job. A run that waits in `Scheduled` for a retry no longer blocks the next trigger. `preventOverlap` needs
  `UseSolFilters`; without it the module logs a Warning at start (P-25).
- **CQRS:** when the dispatch's token is cancelled and an event handler throws `OperationCanceledException`,
  `IEventDispatcher.Dispatch` stops and rethrows instead of logging an Error per handler (P-26). Hangfire event jobs
  interrupted by shutdown are requeued.
- **Logging:** `ICorrelationIdService.Clear()` removes the ambient correlation id; Hangfire uses it after each job
  (P-27).
- **Testing kits:** Ryuk is no longer switched off, so disposed containers are removed. Under Docker Desktop
  Enhanced Container Isolation set `TESTCONTAINERS_RYUK_DISABLED=true` (P-28).
- **ServiceBus.Testing:** `ServiceBusFixture` keeps its state per instance and owns the emulator's MSSQL sidecar and
  network. Two fixtures with the same name no longer share an emulator (P-29).
- **HTTP:** when `UsePolly` is on, `AddSolHTTPClient` removes every `ResilienceHandler` added to the client before
  its own, including the standard or hedging handler from `ConfigureHttpClientDefaults` (Aspire ServiceDefaults).
  Retries no longer multiply (P-30).
- **Hangfire:** `IJob.Execute` returns `Task<Result>`. A failed `Result` with `Error.Recoverable = true` is retried up
  to 3 times when `UseSolFilters` is called; any other failed `Result` ends as `Succeeded`, and a throw is not
  retried (C-19).
- **Blob.Testing:** `AzuriteFixture` starts `mcr.microsoft.com/azure-storage/azurite:3.37.0` by default; 3.35.0
  rejected every request of `Azure.Storage.Blobs` 12.29.0.

### Logging

- `LoggingPipelineBehavior` logs a failed `Result` as one Warning, EventId 2149, with the error type and
  `Error.Message`, and sets the activity status to `Error`. Validation failures now write this entry (L-01).
- The HTTP retry warning passes the exception as the log entry's exception; the `{Exception}` placeholder is gone
  (L-02).
- Every log template brackets its placeholders: `[{Placeholder}]`. Renamed properties: `HealthPath` is
  `UpstreamURL` (HTTP health check), and `Key` is `IdempotencyKey` (Cache idempotency store) (L-03).
- `SQLProjectDeployer` logs through `ILogger` instead of `Console.WriteLine` (L-04).
- The Tale log scope carries the real `TaleId` instead of `Auid.Empty` (L-05).
- The HTTP circuit-breaker warning is `Circuit breaker opened for [{ClientName}]`, with the exception as the log
  entry's exception (L-06).
- While the Redis connection is down, Cache logs `Redis not connected; skipping [{Operation}] for [{Key}]` (Warning
  on the first skip per operation, then Debug for 30 seconds) instead of the per-call failure warnings (L-07).
- `LoggingMiddleware` entries carry EventIds 2141 to 2148 instead of 0. Hangfire logs at start with EventIds 2150 to
  2153. Cache logs `Lock [{LockKey}] expired before release` when a Redis lock expired before its release. MessageBus
  logs `Failed to complete message [{MessageId}]; lock will expire naturally` when completing a handled message
  fails.

### Chronicle

New in 2.0, in `SolTechnology.Core.Logging` (namespace `SolTechnology.Core.Logging.Chronicles`). Chronicle records a
bounded tree of named steps for every root operation and writes one log entry per root. See
[docs/Log.md](docs/Log.md#chronicle).

- New API: `IChronicle` (`Begin`, `BeginRoot`, `Step`, `Current`, `IsActive`), `ChronicleStep`,
  `ChronicleStepStatus`, `ChronicleOptions` (section `Logging:Core:Chronicle`), `ChronicleFlightRecorderOptions`,
  and the report model `ChronicleReport`, `ChronicleReportStep` and `ChronicleFlightRecord`. `AddSolChronicle()`
  and `AddSolChronicle(IConfiguration)`; both `AddSolLogging` overloads call it.
- Roots: HTTP requests, CQRS commands outside a request, fire-and-forget CQRS events, MessageBus messages, Hangfire
  jobs, and `Begin`/`BeginRoot` in your code. Steps: CQRS handlers, Tale runs and chapters, `SolTechnology.Core.HTTP`
  calls and SqlClient commands, without user code.
- `ITimingService` is removed. Inject `IChronicle` and replace `StartContext("x")` with `Step("x")`.
  `LoggingMiddleware.InvokeAsync` takes `IChronicle` instead of `ITimingService`, and the `LoggingPipelineBehavior`
  constructor takes an `IChronicle`.
- The HTTP finish entry is EventId 2155 with `ChronicleStatus` and a `Chronicle` property, which replaces
  `{@Timings}`. EventId 2147 (the finish entry with timings) is retired. A failed request logs one Error 2155, and a
  client abort logs Warning 2155. A successful request slower than `SlowThreshold`, or one with a failed step, logs at
  Warning. WebSocket, other upgraded and server-sent-event requests keep the 2144 to 2146 entries. With
  `Enabled = false`, 2144 to 2146 remain.
- Every other root logs EventId 2154: `Chronicle [{ChronicleName}] [{ChronicleStatus}] in [{DurationMs} ms],
  [{StepCount}] steps: [{@Chronicle}]`. Each fire-and-forget event from the default publisher adds one 2154 entry.
  A Hangfire job that returns a failed `Result` gets an Error 2154 report, although Hangfire records `Succeeded`.
- Reports aggregate repeated siblings and mark N+1 patterns. With `SampleRate` below 1, fast successful roots may
  write nothing; a root with a failed step is always written.
- The opt-in flight recorder (`FlightRecorder.Enabled`) attaches buffered Debug entries to the report of a failed
  root. Serilog hosts need `UseSerilog(..., writeToProviders: true)` or `builder.Logging.AddSerilog()`. Providers
  receive the report under the state key `Chronicle` as the ASCII tree text.
- SQL steps are named `SQL {OPERATION} {target}`, for example `SQL SELECT dbo.Cities` or `SQL EXEC dbo.GetCities`,
  without `CaptureSQLCommandText`. A statement whose operation cannot be read is named `SQL`.
- `OperationsName` spans now include manual steps, HTTP calls, Tale chapters and job and message roots.
  `EmitActivities = false` also removes the CQRS operation spans that 1.x always emitted; `Enabled = false` keeps
  them.
- `SolTechnology.Core.Tale` depends on `SolTechnology.Core.Logging`. `AddSolCQRS` (with `UseLogging`), `AddSolTale`,
  `AddSolHTTPClient`, `AddSolMessageBus`, `AddSolPersistentEvents` and `AddSolRecurringJob` call `AddSolChronicle()`,
  so `ChronicleOptions` are validated at start in those hosts.

### Changed

Dependency floors (see [CONTRIBUTING.md](CONTRIBUTING.md#dependency-floors)):

- `SolTechnology.Core.HTTP.Testing` now requires `WireMock.Net` and `WireMock.Net.StandAlone` 2.31.0
  (was 2.11.0), which clears GHSA-6527-9fp8-r4x6 in the transitive `Microsoft.AspNetCore.WebUtilities`.
- `SolTechnology.Core.Testing`, `.SQL.Testing`, `.Redis.Testing`, `.Blob.Testing` and `.ServiceBus.Testing` require
  `Testcontainers` 4.16.0 (was 4.12.0), which clears the `SSH.NET` advisory.
- `SolTechnology.Core.SQL` and `SolTechnology.Core.SQL.Testing` depend on `Microsoft.Identity.Client` 4.92.0, which
  DacFx needs and `Microsoft.Data.SqlClient` 7 no longer brings, and on `System.Security.Cryptography.Pkcs` 10.0.13.
  Entra ID authentication needs `Microsoft.Data.SqlClient.Extensions.Azure` in your project.

## [1.0.0] - 2026-07-06

First stable release. Scope, deviations, and the release steps are recorded in
[the 1.0 delivery record](docs/features/2026-06-29-release-1-0.md) and the
[1.0 release runbook](docs/release-runbook-1.0.md).
