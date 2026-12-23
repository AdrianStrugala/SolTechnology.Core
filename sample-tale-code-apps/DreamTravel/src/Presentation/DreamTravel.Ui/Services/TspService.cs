using System.Net.Http.Json;
using System.Text.Json;
using DreamTravel.Domain.Cities;
using DreamTravel.Ui.Models;
using SolTechnology.Core;

namespace DreamTravel.Ui.Services;

public class TspService : ITspService
{
    private readonly HttpClient _http;
    private const string FindCityByNameUrl = "/api/FindCityByName";
    private const string FindCityByCoordinatesUrl = "/api/FindCityByCoordinates";
    private const string CalculateBestPathUrl = "/api/CalculateBestPath";

    public TspService(HttpClient http) => _http = http;

    public async Task<Result<City>> FindCityByNameAsync(string name)
    {
        try
        {
            var response = await _http.PostAsJsonAsync(FindCityByNameUrl, new { name });
            if (!response.IsSuccessStatusCode)
            {
                return Result<City>.Fail(await ReadErrorMessageAsync(response));
            }

            var city = await response.Content.ReadFromJsonAsync<City>();
            return city is not null ? Result<City>.Success(city) : Result<City>.Fail("Failed to deserialize response");
        }
        catch (HttpRequestException ex)
        {
            return Result<City>.Fail($"Network error: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Result<City>.Fail($"Unexpected error: {ex.Message}");
        }
    }

    public async Task<Result<City>> FindCityByCoordinatesAsync(double lat, double lng)
    {
        try
        {
            var response = await _http.PostAsJsonAsync(FindCityByCoordinatesUrl, new { lat, lng });
            if (!response.IsSuccessStatusCode)
            {
                return Result<City>.Fail(await ReadErrorMessageAsync(response));
            }

            var city = await response.Content.ReadFromJsonAsync<City>();
            return city is not null ? Result<City>.Success(city) : Result<City>.Fail("Failed to deserialize response");
        }
        catch (HttpRequestException ex)
        {
            return Result<City>.Fail($"Network error: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Result<City>.Fail($"Unexpected error: {ex.Message}");
        }
    }

    public async Task<Result<CalculateBestPathResult>> CalculateBestPathAsync(List<City> cities)
    {
        try
        {
            var query = new CalculateBestPathQuery { Cities = cities };
            var response = await _http.PostAsJsonAsync(CalculateBestPathUrl, query);
            if (!response.IsSuccessStatusCode)
            {
                return Result<CalculateBestPathResult>.Fail(await ReadErrorMessageAsync(response));
            }

            var result = await response.Content.ReadFromJsonAsync<CalculateBestPathResult>();
            return result is not null
                ? Result<CalculateBestPathResult>.Success(result)
                : Result<CalculateBestPathResult>.Fail("Failed to deserialize response");
        }
        catch (HttpRequestException ex)
        {
            return Result<CalculateBestPathResult>.Fail($"Network error: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Result<CalculateBestPathResult>.Fail($"Unexpected error: {ex.Message}");
        }
    }

    private static async Task<string> ReadErrorMessageAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("title", out var title) && !string.IsNullOrWhiteSpace(title.GetString()))
            {
                return title.GetString()!;
            }
        }
        catch (JsonException)
        {
        }

        return $"HTTP {(int)response.StatusCode} ({response.ReasonPhrase})";
    }

    public static string FormatTimeFromSeconds(double totalSeconds)
    {
        var hours = (int)(totalSeconds / 3600);
        var minutes = (int)((totalSeconds % 3600) / 60);
        var seconds = (int)(totalSeconds % 60);

        return $"{hours}:{minutes:D2}:{seconds:D2}";
    }
}
