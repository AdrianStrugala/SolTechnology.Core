<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="./docs/logo-dark.png">
    <img alt="SolTechnology / Core" src="./docs/logo.png" width="300">
  </picture>
</p>

<p align="center">
  Modern readable coding
</p>

<p align="center">
 <a href="https://dotnet.microsoft.com/download/dotnet/10.0"><img src="https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&labelColor=0B1F33"></a>
 <a href="https://www.nuget.org/packages?q=SolTechnology.Core"><img src="https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fraw.githubusercontent.com%2FAdrianStrugala%2FSolTechnology.Core%2Fmaster%2Fnuget-stats.json&query=%24.totals.downloads&label=NuGet%20Downloads&logo=nuget&color=blue&suffix=%20total&labelColor=0B1F33"></a>
 <br>
 <a href="https://github.com/AdrianStrugala/SolTechnology.Core/actions/workflows/publishPackages.yml"><img src="https://img.shields.io/github/actions/workflow/status/AdrianStrugala/SolTechnology.Core/publishPackages.yml?branch=master&label=Build%26Tests&logo=github&labelColor=0B1F33"></a>
 <a href="./LICENSE"><img src="https://img.shields.io/badge/licence-MIT-2F7D7A.svg?labelColor=0B1F33"></a>
</p>

<i>
<p align="center">
"Clean code is simple and direct. Clean code reads like well-written prose. Clean code never obscures the designer's intent but rather is full of crisp abstractions and straightforward lines of control."
</p>
<p align="right">
~Grady Booch, author of 'Object-Oriented Analysis and Design with Applications'
</p>
</i>

## Core Libraries

The SolTechnology.Core repository contains a set of shared libraries. This is a foundation for CQRS-driven ASP.NET Core applications, with SQL Server, Redis and Azure. The libraries support a modern coding approach presented in the example applications.

Upgrading from 1.x? Take a look at the [2.0 migration guide](docs/migration-2.0.md).


|    | Documentation                                                                                                    | Tags                                   | NuGet                                                                                                                                                   |
|---|------------------------------------------------------------------------------------------------------------|----------------------------------------|---------------------------------------------------------------------------------------------------------------------------------------------------------|
| <img src="docs/icons/SolTechnology.Core.png" width="32"> | [Core (foundation)](docs/Core.md) | `Result`, `Error`, `Foundation`        | <a href="https://www.nuget.org/packages/SolTechnology.Core/"><img src="https://badgen.net/nuget/v/SolTechnology.Core?icon=nuget&color=blue"></a>                       |
| <img src="docs/icons/SolTechnology.Core.Api.png" width="32"> | [API](docs/Api.md)                        | `API`, `Web`, `Controllers`            | <a href="https://www.nuget.org/packages/SolTechnology.Core.Api/"><img src="https://badgen.net/nuget/v/SolTechnology.Core.Api?icon=nuget&color=blue"></a>               |
| <img src="docs/icons/SolTechnology.Core.HTTP.png" width="32"> | [HTTP](docs/Clients.md)           | `HTTP`, `Client`, `Resilience`         | <a href="https://www.nuget.org/packages/SolTechnology.Core.HTTP/"><img src="https://badgen.net/nuget/v/SolTechnology.Core.HTTP?icon=nuget&color=blue"></a>    |
| <img src="docs/icons/SolTechnology.Core.AUID.png" width="32"> | [AUID](docs/AUID.md)                      | `GUID`, `UUID`, `ID`, `Identifier`     | <a href="https://www.nuget.org/packages/SolTechnology.Core.AUID/"><img src="https://badgen.net/nuget/v/SolTechnology.Core.AUID?icon=nuget&color=blue"></a>             |
| <img src="docs/icons/SolTechnology.Core.Auth.png" width="32"> | [Auth](docs/Auth.md)                      | `Auth`, `Security`, `API key`                       | <a href="https://www.nuget.org/packages/SolTechnology.Core.Auth/"><img src="https://badgen.net/nuget/v/SolTechnology.Core.Auth?icon=nuget&color=blue"></a> |
| <img src="docs/icons/SolTechnology.Core.Blob.png" width="32"> | [Blob Storage](docs/Blob.md)              | `Azure`, `Blob`, `Storage`, `no-SQL`             | <a href="https://www.nuget.org/packages/SolTechnology.Core.Blob/"><img src="https://badgen.net/nuget/v/SolTechnology.Core.Blob?icon=nuget&color=blue"></a> |
| <img src="docs/icons/SolTechnology.Core.Cache.png" width="32"> | [Cache](docs/Cache.md)                    | `Cache`, `Memory`, `Redis`, `Lock`     | <a href="https://www.nuget.org/packages/SolTechnology.Core.Cache/"><img src="https://badgen.net/nuget/v/SolTechnology.Core.Cache?icon=nuget&color=blue"></a>           |
| <img src="docs/icons/SolTechnology.Core.CQRS.png" width="32"> | [CQRS](docs/CQRS.md)                      | `CQRS`, `Patterns`, `Architecture`     | <a href="https://www.nuget.org/packages/SolTechnology.Core.CQRS/"><img src="https://badgen.net/nuget/v/SolTechnology.Core.CQRS?icon=nuget&color=blue"></a>             |
| <img src="docs/icons/SolTechnology.Core.Hangfire.png" width="32"> | [Hangfire](docs/Hangfire.md)              | `Hangfire`, `Events`, `Jobs`, `Cron`   | <a href="https://www.nuget.org/packages/SolTechnology.Core.Hangfire/"><img src="https://badgen.net/nuget/v/SolTechnology.Core.Hangfire?icon=nuget&color=blue"></a>       |
| <img src="docs/icons/SolTechnology.Core.Tale.png" width="32"> | [Tale Framework](docs/Tale.md)          | `Workflow`, `Interactive`, `Tale Code` | <a href="https://www.nuget.org/packages/SolTechnology.Core.Tale/"><img src="https://badgen.net/nuget/v/SolTechnology.Core.Tale?icon=nuget&color=blue"></a>             |
| <img src="docs/icons/SolTechnology.Core.Logging.png" width="32"> | [Logging](docs/Log.md)                    | `Logging`, `Chronicle`, `Tracing`      | <a href="https://www.nuget.org/packages/SolTechnology.Core.Logging/"><img src="https://badgen.net/nuget/v/SolTechnology.Core.Logging?icon=nuget&color=blue"></a>       |
| <img src="docs/icons/SolTechnology.Core.MessageBus.png" width="32"> | [Message Bus](docs/Bus.md)                | `Azure`, `Messaging`, `Async`, `Queue`          | <a href="https://www.nuget.org/packages/SolTechnology.Core.MessageBus/"><img src="https://badgen.net/nuget/v/SolTechnology.Core.MessageBus?icon=nuget&color=blue"></a>  |
| <img src="docs/icons/SolTechnology.Core.SQL.png" width="32"> | [SQL Database](docs/SQL.md)               | `Database`, `SQL`, `ORM`, `Dapper`, `EF`               | <a href="https://www.nuget.org/packages/SolTechnology.Core.SQL/"><img src="https://badgen.net/nuget/v/SolTechnology.Core.SQL?icon=nuget&color=blue"></a>           |

> 📦 [Deprecated libraries](dontreadme.md)



### Testing companions

Modular NUnit `.Testing` packages for component / integration tests, one companion per concern, all on
the shared `SolTechnology.Core.Testing` foundation. Reference from test projects only.

|    | Documentation                                                                                                              | Tags                                   | NuGet                                                                                                                                                                       |
|---|----------------------------------------------------------------------------------------------------------------------------|----------------------------------------|----------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| <img src="docs/icons/SolTechnology.Core.Testing.png" width="32"> | [Testing (foundation)](docs/Testing.md)                   | `Testing`, `NUnit`, `AutoFixture`      | <a href="https://www.nuget.org/packages/SolTechnology.Core.Testing/"><img src="https://badgen.net/nuget/v/SolTechnology.Core.Testing?icon=nuget&color=blue"></a>                     |
| <img src="docs/icons/SolTechnology.Core.API.Testing.png" width="32"> | [API Testing](docs/API.Testing.md)                        | `TestServer`, `Integration`            | <a href="https://www.nuget.org/packages/SolTechnology.Core.API.Testing/"><img src="https://badgen.net/nuget/v/SolTechnology.Core.API.Testing?icon=nuget&color=blue"></a>             |
| <img src="docs/icons/SolTechnology.Core.SQL.Testing.png" width="32"> | [SQL Testing](docs/SQL.Testing.md)                        | `SQL`, `Postgres`, `Testcontainers`    | <a href="https://www.nuget.org/packages/SolTechnology.Core.SQL.Testing/"><img src="https://badgen.net/nuget/v/SolTechnology.Core.SQL.Testing?icon=nuget&color=blue"></a>             |
| <img src="docs/icons/SolTechnology.Core.HTTP.Testing.png" width="32"> | [HTTP Testing](docs/HTTP.Testing.md)                      | `HTTP`, `WireMock`, `Mocks`            | <a href="https://www.nuget.org/packages/SolTechnology.Core.HTTP.Testing/"><img src="https://badgen.net/nuget/v/SolTechnology.Core.HTTP.Testing?icon=nuget&color=blue"></a>           |
| <img src="docs/icons/SolTechnology.Core.Redis.Testing.png" width="32"> | [Redis Testing](docs/Redis.Testing.md)                    | `Redis`, `Cache`, `Testcontainers`     | <a href="https://www.nuget.org/packages/SolTechnology.Core.Redis.Testing/"><img src="https://badgen.net/nuget/v/SolTechnology.Core.Redis.Testing?icon=nuget&color=blue"></a>         |
| <img src="docs/icons/SolTechnology.Core.Blob.Testing.png" width="32"> | [Blob Storage Testing](docs/Blob.Testing.md)       | `Azure`, `Blob`, `Azurite`             | <a href="https://www.nuget.org/packages/SolTechnology.Core.Blob.Testing/"><img src="https://badgen.net/nuget/v/SolTechnology.Core.Blob.Testing?icon=nuget&color=blue"></a> |
| <img src="docs/icons/SolTechnology.Core.ServiceBus.Testing.png" width="32"> | [Service Bus Testing](docs/ServiceBus.Testing.md)         | `Azure`, `Service Bus`, `Emulator`     | <a href="https://www.nuget.org/packages/SolTechnology.Core.ServiceBus.Testing/"><img src="https://badgen.net/nuget/v/SolTechnology.Core.ServiceBus.Testing?icon=nuget&color=blue"></a> |



## Tale Code

The idea of clean and readable code has stayed with me from the very beginning of my career. As a book lover and amateur writer, this is the most natural part of programming.\
In the Tale Code approach, I am trying to summarize all the information about coding, design, automation, and configuration that I have learned over the years. The Tale Code rule is simple:

<i>
<p align="center">
"Make your code a pleasure to read, like a tale."
</p>
<p align="right">
~Adrian Aleksander Strugała
</p>
</i>

The sample application is the most common case that came to my mind. It's built of a user-facing API and a background worker responsible for fetching data and feeding the SQL database. The communication between these two is asynchronous and based on messages, as shown in the picture:

![design](./docs/taleCodeArchitecture.png)

<p>
<b>Code design is the main goal</b> of Tale Code. Logical flow and code structure are described in detail, and it reads like a well-written story.

Take a look at one query from the sample. The query, its result and the handler live in one folder:

```
CalculateBestPath/
├── CalculateBestPathQuery.cs
├── CalculateBestPathResult.cs
├── CalculateBestPathContext.cs
├── CalculateBestPathTale.cs        ← the handler
└── Chapters/
    ├── 0.InitiateContext.cs
    ├── 1.DownloadRoadData.cs
    ├── 2.FindProfitablePath.cs
    ├── 3.SolveTsp.cs
    ├── 4.FormCalculateBestPathResult.cs
    └── JustOrderCities.cs
```

The handler tells the story. Each chapter is one class with one job:

```csharp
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
```

The same flow in a plain handler, without Tale:

```csharp
public async Task<Result<CalculateBestPathResult>> Handle(CalculateBestPathQuery query, CancellationToken ct)
{
    var context = InitiateContext(query);

    var result = context.NoOfCities > 1
        ? Result.Success()
        : Result.Fail(new NotFoundError { Message = "A route needs at least two cities." });
    if (result.IsSuccess) result = await DownloadRoadData(context, ct);
    if (result.IsSuccess) result = FindProfitablePath(context);
    if (result.IsFailure) result = JustOrderCities(context);   // Otherwise: recovers from any earlier failure
    if (result.IsSuccess) result = SolveTsp(context);
    if (result.IsFailure) logger.LogWarning("Best path calculation failed: {Error}", result.Error!.Message);
    if (result.IsSuccess) result = FormCalculateBestPathResult(context);

    return result.IsSuccess ? context.Output : result.Error!;
}
```

It works, but the flow hides between the `if`s.


I have summarized the knowledge and decisions into three chapters.\
Enjoy your reading! 
</p>


[1. The Design](docs/theDesign.md) \
[2. The Automation](docs/theAutomation.md) \
[3. The Quality](docs/theQuality.md)
