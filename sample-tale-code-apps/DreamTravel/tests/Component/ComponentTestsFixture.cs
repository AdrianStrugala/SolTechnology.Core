using DreamTravel.Api;
using DreamTravel.FunctionalTests.FakeApis;
using DreamTravel.FunctionalTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SolTechnology.Core.API.Testing;
using SolTechnology.Core.HTTP.Testing;
using SolTechnology.Core.SQL.Testing;

namespace DreamTravel.FunctionalTests
{
    [SetUpFixture]
    [SetCulture("en-US")]
    public static class ComponentTestsFixture
    {
        // In-memory fixtures (for API integration tests)
        public static APIFixture<Program> ApiFixture { get; set; } = null!;
        public static APIFixture<Worker.Program> WorkerFixture { get; set; } = null!;

        // Shared fixtures
        public static SQLFixture SqlFixture { get; set; } = null!;
        public static WireMockFixture WireMockFixture { get; set; } = null!;
        public static WireMockStartup WireMockStartup { get; set; } = null!;

        [OneTimeSetUp]
        public static async Task SetUp()
        {
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "development");

            // 1. Start SQL Server (Docker container)
            SqlFixture = new SQLFixture("DreamTravelDatabase")
                .WithSQLProject(Path.GetFullPath("../../../../../src/Infrastructure/DreamTravelDatabase/DreamTravelDatabase.csproj"));
            await SqlFixture.Initialize();

            // 2. Start WireMock (mocks Google & Michelin APIs) on a dynamic port — read its URL into config below.
            WireMockFixture = new WireMockFixture();
            WireMockStartup = WireMockFixture.Initialize();
            WireMockFixture.RegisterFakeApi(new GoogleFakeApi());
            WireMockFixture.RegisterFakeApi(new MichelinFakeApi());

            var configuration = new TestConfigurationBuilder()
                .AddJsonFile("appsettings.tests.json")
                .Override("Sql:ConnectionString", SqlFixture.DatabaseConnectionString)
                .Override("HTTPClients:Google:BaseAddress", $"{WireMockFixture.Url}/google/")
                .Override("HTTPClients:Michelin:BaseAddress", $"{WireMockFixture.Url}/michelin/")
                .Override("HTTPClients:GeoDb:BaseAddress", $"{WireMockFixture.Url}/geodb/")
                .Build();

            WorkerFixture = new APIFixture<Worker.Program>(configuration, services =>
            {
                services.AddLogging(logging => logging.AddFakeLogging());
                services.ConfigureHttpClientDefaults(builder => builder.AddHttpMessageHandler(() => new EgressGuardHandler()));
            });

            // Fake logging keeps every API log record, so tests can read the Chronicle reports.
            ApiFixture = new APIFixture<Program>(configuration, services =>
            {
                services.AddLogging(logging => logging.AddFakeLogging());
                services.ConfigureHttpClientDefaults(builder => builder.AddHttpMessageHandler(() => new EgressGuardHandler()));
            });
        }

        [OneTimeTearDown]
        public static async Task TearDown()
        {
            // Dispose hosts first so background workers stop querying SQL before the container shuts down.
            WorkerFixture.Dispose();
            ApiFixture.Dispose();
            WireMockFixture.Dispose();
            await SqlFixture.DisposeAsync();
        }
    }
}



