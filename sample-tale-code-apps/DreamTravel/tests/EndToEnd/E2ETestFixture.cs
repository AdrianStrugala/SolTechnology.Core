using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using SolTechnology.Core.HTTP.Testing;
using SolTechnology.Core.SQL.Testing;

namespace DreamTravel.E2E.Tests;

/// <summary>
/// Self-contained E2E harness: boots SQL Server (Testcontainers), WireMock, the real Kestrel
/// DreamTravel.Api process, and the Blazor WebAssembly DreamTravel.Ui dev server on dynamic ports.
/// </summary>
[SetUpFixture]
[SetCulture("en-US")]
public static class E2ETestFixture
{
    public const string ApiKey = "<SECRET>";

    public static SQLFixture SqlFixture { get; private set; } = null!;
    public static WireMockFixture WireMockFixture { get; private set; } = null!;
    public static WireMockStartup WireMockStartup { get; private set; } = null!;
    public static string ApiUrl { get; private set; } = null!;
    public static string UiUrl { get; private set; } = null!;

    private static Process? _apiProcess;
    private static Process? _uiProcess;

    [OneTimeSetUp]
    public static async Task SetUp()
    {
        var dreamTravelRoot = FindDreamTravelRoot();
        var configuration = DetectBuildConfiguration();

        SqlFixture = new SQLFixture("DreamTravelE2EDatabase")
            .WithSQLProject(Path.Combine(dreamTravelRoot, "src", "Infrastructure", "DreamTravelDatabase", "DreamTravelDatabase.csproj"));
        await SqlFixture.Initialize();

        WireMockFixture = new WireMockFixture();
        WireMockStartup = WireMockFixture.Initialize();

        var apiPort = GetFreeTcpPort();
        var uiPort = GetFreeTcpPort();
        ApiUrl = $"http://localhost:{apiPort}";
        UiUrl = $"http://localhost:{uiPort}";

        var apiDll = Path.Combine(
            dreamTravelRoot, "src", "Presentation", "DreamTravel.Api",
            "bin", configuration, "net10.0", "DreamTravel.Api.dll");
        var apiWorkingDir = Path.GetDirectoryName(apiDll)!;

        _apiProcess = StartProcess(
            "dotnet",
            $"\"{apiDll}\" --urls {ApiUrl}",
            apiWorkingDir,
            new Dictionary<string, string>
            {
                ["ASPNETCORE_ENVIRONMENT"] = "Development",
                ["Sql__ConnectionString"] = SqlFixture.DatabaseConnectionString,
                ["Authentication__ApiKey"] = ApiKey,
                ["HTTPClients__Google__BaseAddress"] = $"{WireMockFixture.Url}/google/",
                ["HTTPClients__Google__Options__Key"] = "googleKey",
                ["HTTPClients__Michelin__BaseAddress"] = $"{WireMockFixture.Url}/michelin/",
                ["HTTPClients__Michelin__Options__Key"] = "michelinKey",
                ["HTTPClients__GeoDb__BaseAddress"] = $"{WireMockFixture.Url}/geodb/",
            });

        var uiProject = Path.Combine(dreamTravelRoot, "src", "Presentation", "DreamTravel.Ui", "DreamTravel.Ui.csproj");
        _uiProcess = StartProcess(
            "dotnet",
            $"run --no-build -c {configuration} --project \"{uiProject}\" --urls {UiUrl}",
            Path.GetDirectoryName(uiProject)!,
            new Dictionary<string, string>
            {
                ["ASPNETCORE_ENVIRONMENT"] = "Development",
            });

        await WaitUntilHealthy($"{ApiUrl}/healthz", _apiProcess, "DreamTravel.Api", TimeSpan.FromSeconds(45));
        await WaitUntilHealthy(UiUrl, _uiProcess, "DreamTravel.Ui", TimeSpan.FromSeconds(45));
    }

    [OneTimeTearDown]
    public static async Task TearDown()
    {
        StopProcess(_uiProcess);
        _uiProcess?.Dispose();
        StopProcess(_apiProcess);
        _apiProcess?.Dispose();
        WireMockFixture?.Dispose();
        if (SqlFixture is not null)
        {
            await SqlFixture.DisposeAsync();
        }
    }

    private static Process StartProcess(
        string fileName,
        string arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string> environment)
    {
        var startInfo = new ProcessStartInfo(fileName, arguments)
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        foreach (var (key, value) in environment)
        {
            startInfo.Environment[key] = value;
        }

        var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Failed to start [{fileName} {arguments}].");

        process.OutputDataReceived += (_, _) => { };
        process.ErrorDataReceived += (_, _) => { };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return process;
    }

    private static async Task WaitUntilHealthy(string url, Process process, string serviceName, TimeSpan timeout)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        var deadline = DateTime.UtcNow.Add(timeout);

        while (DateTime.UtcNow < deadline)
        {
            if (process.HasExited)
            {
                throw new InvalidOperationException($"[{serviceName}] exited early with code [{process.ExitCode}].");
            }

            try
            {
                using var response = await client.GetAsync(url);
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
            }
            catch (TaskCanceledException)
            {
            }

            await Task.Delay(250);
        }

        throw new TimeoutException($"[{serviceName}] did not become healthy at [{url}] within [{timeout.TotalSeconds}s].");
    }

    private static void StopProcess(Process? process)
    {
        if (process is null)
        {
            return;
        }

        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(5000);
            }
        }
        catch (InvalidOperationException)
        {
        }
    }

    private static int GetFreeTcpPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static string FindDreamTravelRoot()
    {
        var dir = TestContext.CurrentContext.TestDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "src", "Presentation", "DreamTravel.Api")))
        {
            dir = Directory.GetParent(dir)?.FullName;
        }

        return dir ?? throw new InvalidOperationException("Could not locate sample-tale-code-apps/DreamTravel root.");
    }

    private static string DetectBuildConfiguration() =>
        TestContext.CurrentContext.TestDirectory.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
            ? "Release"
            : "Debug";
}
