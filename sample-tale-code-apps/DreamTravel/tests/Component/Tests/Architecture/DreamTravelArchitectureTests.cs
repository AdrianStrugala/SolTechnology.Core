extern alias ui;

using System.Reflection;
using DreamTravel.Commands.FetchTraffic;
using DreamTravel.Domain.Cities;
using DreamTravel.DomainServices.CityDomain;
using DreamTravel.GeolocationDataClients.GoogleApi;
using DreamTravel.GraphDatabase;
using DreamTravel.Queries.CalculateBestPath;
using DreamTravel.Queries.Events;
using DreamTravel.Sql;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SolTechnology.Core;
using SolTechnology.Core.CQRS;
using UiApiConfiguration = ui::DreamTravel.Ui.Configuration.ApiConfiguration;
using UiGoogleMapsConfiguration = ui::DreamTravel.Ui.Configuration.GoogleMapsConfiguration;
using UiServiceCollectionExtensions = ui::DreamTravel.Ui.DependencyInjection.ServiceCollectionExtensions;

namespace DreamTravel.FunctionalTests.Tests.Architecture;

/// <summary>
/// Structural and DI fitness tests for DreamTravel: layer boundaries, CQRS/event handler completeness,
/// and container resolution for UI, API, and Worker.
/// </summary>
public sealed class DreamTravelArchitectureTests
{
    /// <summary>
    /// Commands whose handler is intentionally commented out / work-in-progress. Adding a new
    /// command without a handler fails the completeness test until registered or explicitly listed.
    /// </summary>
    private static readonly HashSet<string> CommandsWithoutHandlerAllowList = new(StringComparer.Ordinal)
    {
        "RecalculateTrafficCommand",
    };

    [Test]
    public void DomainAssembly_DoesNotReferenceOuterLayersOrFrameworks()
    {
        // Arrange
        var domainAssembly = typeof(City).Assembly;
        var forbiddenPrefixes = new[]
        {
            "DreamTravel.",
            "SolTechnology.Core",
            "Microsoft.EntityFrameworkCore",
            "Microsoft.AspNetCore",
            "Hangfire",
            "Neo4j",
            "FluentValidation"
        };

        // Act
        var referencedNames = domainAssembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .ToList();

        // Assert
        var violations = referencedNames
            .Where(name => forbiddenPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        violations.Should().BeEmpty("DreamTravel.Domain must remain a pure dependency-free domain assembly");
    }

    [Test]
    public void DataLayerAssemblies_DoNotReferenceLogicOrPresentationLayers()
    {
        // Arrange
        var dataLayerAssemblies = new[]
        {
            typeof(DreamTripsDbContext).Assembly,
            typeof(GoogleHTTPClient).Assembly,
            typeof(Neo4jDriverProvider).Assembly,
        };
        var forbiddenPrefixes = new[]
        {
            "DreamTravel.Queries",
            "DreamTravel.Commands",
            "DreamTravel.DomainServices",
            "DreamTravel.Workflows",
            "DreamTravel.Api",
            "DreamTravel.Worker",
            "DreamTravel.Ui"
        };

        // Act
        var violations = dataLayerAssemblies
            .SelectMany(assembly => assembly.GetReferencedAssemblies()
                .Select(reference => (Assembly: assembly.GetName().Name!, Reference: reference.Name!)))
            .Where(pair => forbiddenPrefixes.Any(prefix => pair.Reference.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            .Select(pair => $"{pair.Assembly} -> {pair.Reference}")
            .ToList();

        // Assert
        violations.Should().BeEmpty("DataLayer projects must only reference Domain, Infrastructure, and SolTechnology.Core");
    }

    [Test]
    public void QueriesAssembly_DoesNotReferenceCommandsOrPresentation()
    {
        // Arrange
        var queriesAssembly = typeof(CalculateBestPathQuery).Assembly;
        var forbidden = new[] { "DreamTravel.Commands", "DreamTravel.Api", "DreamTravel.Worker", "DreamTravel.Ui" };

        // Act
        var references = queriesAssembly.GetReferencedAssemblies().Select(a => a.Name!).ToList();

        // Assert
        references.Should().NotContain(name => forbidden.Contains(name, StringComparer.OrdinalIgnoreCase));
    }

    [Test]
    public async Task EveryQuery_HasRegisteredHandlerInApi()
    {
        // Arrange
        var queryTypes = FindConcreteTypesImplementingGeneric(typeof(CalculateBestPathQuery).Assembly, typeof(IQuery<>));
        await using var scope = ComponentTestsFixture.ApiFixture.TestServer.Services.CreateAsyncScope();

        // Act & Assert
        queryTypes.Should().NotBeEmpty();
        foreach (var (queryType, responseType) in queryTypes)
        {
            var handlerType = typeof(IQueryHandler<,>).MakeGenericType(queryType, responseType);
            var handler = scope.ServiceProvider.GetService(handlerType);
            handler.Should().NotBeNull($"query [{queryType.Name}] must have a registered handler in DreamTravel.Api");
        }
    }

    [Test]
    public async Task EveryCommand_HasRegisteredHandlerInWorker_UnlessAllowListed()
    {
        // Arrange
        var assembly = typeof(FetchTrafficCommand).Assembly;
        var voidCommands = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ICommand).IsAssignableFrom(t))
            .ToList();
        var resultCommands = FindConcreteTypesImplementingGeneric(assembly, typeof(ICommand<>))
            .Where(pair => pair.ResponseType != typeof(Nothing))
            .ToList();
        await using var scope = ComponentTestsFixture.WorkerFixture.TestServer.Services.CreateAsyncScope();

        // Act
        var missing = new List<string>();
        foreach (var commandType in voidCommands)
        {
            if (CommandsWithoutHandlerAllowList.Contains(commandType.Name))
            {
                continue;
            }

            var handlerType = typeof(ICommandHandler<>).MakeGenericType(commandType);
            if (scope.ServiceProvider.GetService(handlerType) is null)
            {
                missing.Add(commandType.Name);
            }
        }

        foreach (var (commandType, responseType) in resultCommands)
        {
            if (CommandsWithoutHandlerAllowList.Contains(commandType.Name))
            {
                continue;
            }

            var handlerType = typeof(ICommandHandler<,>).MakeGenericType(commandType, responseType);
            if (scope.ServiceProvider.GetService(handlerType) is null)
            {
                missing.Add(commandType.Name);
            }
        }

        // Assert
        missing.Should().BeEmpty("every command must have a registered handler or be explicitly allow-listed");
    }

    [Test]
    public async Task EveryDomainEvent_HasAtLeastOneHandlerInWorker()
    {
        // Arrange
        var eventTypes = typeof(CitySearched).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IEvent).IsAssignableFrom(t))
            .ToList();
        await using var scope = ComponentTestsFixture.WorkerFixture.TestServer.Services.CreateAsyncScope();

        // Act & Assert
        eventTypes.Should().NotBeEmpty();
        foreach (var eventType in eventTypes)
        {
            var handlerType = typeof(IEventHandler<>).MakeGenericType(eventType);
            var handlers = scope.ServiceProvider.GetServices(handlerType).ToList();
            handlers.Should().NotBeEmpty($"event [{eventType.Name}] must have at least one subscriber in DreamTravel.Worker");
        }
    }

    [Test]
    public async Task UiServiceRegistration_ResolvesClientsWithRequiredApiHeaders()
    {
        // Arrange
        var services = new ServiceCollection();
        UiServiceCollectionExtensions.AddDreamTravelServices(
            services,
            new UiApiConfiguration { BaseUrl = "https://localhost:2021", ApiKey = "<SECRET>" },
            new UiGoogleMapsConfiguration { ApiKey = "test-key" });

        // Act
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true
        });
        await using var scope = provider.CreateAsyncScope();
        var httpClient = scope.ServiceProvider.GetRequiredService<HttpClient>();
        var tspService = scope.ServiceProvider.GetRequiredService<ui::DreamTravel.Ui.Services.ITspService>();
        var graphService = scope.ServiceProvider.GetRequiredService<ui::DreamTravel.Ui.Services.GraphService>();

        // Assert
        tspService.Should().NotBeNull();
        graphService.Should().NotBeNull();
        httpClient.BaseAddress.Should().Be(new Uri("https://localhost:2021"));
        httpClient.DefaultRequestHeaders.GetValues("X-Api-Key").Should().Equal("<SECRET>");
        httpClient.DefaultRequestHeaders.GetValues("X-API-VERSION").Should().Equal("2.0");
    }

    private static List<(Type RequestType, Type ResponseType)> FindConcreteTypesImplementingGeneric(
        Assembly assembly,
        Type openGenericInterface) =>
        assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .SelectMany(t => t.GetInterfaces()
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == openGenericInterface)
                .Select(i => (t, i.GetGenericArguments()[0])))
            .ToList();
}
