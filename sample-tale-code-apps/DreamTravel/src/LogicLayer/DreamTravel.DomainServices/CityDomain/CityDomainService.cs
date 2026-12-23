﻿using DreamTravel.DomainServices.CityDomain.SaveSteps;
using DreamTravel.DomainServices.CityDomain.SaveCityTale;
using DreamTravel.DomainServices.CityDomain.SaveCityTale.Chapters;
using DreamTravel.Domain.Cities;
using DreamTravel.GeolocationDataClients.GoogleApi;
using DreamTravel.Sql;
using DreamTravel.Sql.QueryBuilders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SolTechnology.Core;
using SolTechnology.Core.Cache;
using SolTechnology.Core.Tale;

namespace DreamTravel.DomainServices.CityDomain;

/// <summary>
/// Domain service for managing city entities.
/// Provides methods to retrieve cities from the database or external APIs,
/// and to save city information with statistics tracking.
/// </summary>
public interface ICityDomainService
{
    /// <summary>
    /// Retrieves a city by its name.
    /// If the city exists in the database, returns it with the requested options.
    /// Otherwise, fetches the city information from Google API.
    /// </summary>
    /// <param name="name">The name of the city to retrieve.</param>
    /// <param name="configureOptions">Optional configuration for what data to include (e.g., statistics).</param>
    /// <returns>The city domain model, or a failed result with a NotFoundError when Google cannot find the name.</returns>
    Task<Result<City>> Get(string name, Action<CityReadOptions>? configureOptions = null);

    /// <summary>
    /// Retrieves a city by its geographic coordinates.
    /// If the city exists in the database, returns it with the requested options.
    /// Otherwise, fetches the city information from Google API.
    /// </summary>
    /// <param name="latitude">The latitude of the city.</param>
    /// <param name="longitude">The longitude of the city.</param>
    /// <param name="configureOptions">Optional configuration for what data to include (e.g., statistics).</param>
    /// <returns>The city domain model, or a failed result with a NotFoundError when Google cannot find the coordinates.</returns>
    Task<Result<City>> Get(double latitude, double longitude, Action<CityReadOptions>? configureOptions = null);

    /// <summary>
    /// Saves a city to the database.
    /// If the city already exists (based on coordinates), updates it.
    /// Otherwise, creates a new city entity.
    /// Also tracks the alternative name and increments search statistics.
    /// </summary>
    /// <param name="city">The city to save.</param>
    Task Save(City city);
}

/// <summary>
/// Implements domain service for managing city entities.
/// Orchestrates city retrieval from database or external APIs,
/// and manages city persistence with statistics tracking.
/// </summary>
public class CityDomainService(
    ICityMapper cityMapper,
    DreamTripsDbContext dbContext,
    IGoogleHTTPClient googleHTTPClient,
    IDistributedLockService lockService,
    IServiceProvider serviceProvider,
    ILogger<CityDomainService> logger)
    : TaleHandler<SaveCityInput, SaveCityContext, SaveCityResult>(serviceProvider, logger), ICityDomainService
{
    public async Task<Result<City>> Get(string name, Action<CityReadOptions>? configureOptions = null)
    {
        Result<City> result;

        var options = CityReadOptions.Default;
        configureOptions?.Invoke(options);

        var cityEntity = await dbContext.Cities
            .ApplyReadOptions(options)
            .Include(c => c.AlternativeNames)
            .WhereName(name)
            .FirstOrDefaultAsync();

        if (cityEntity != null)
        {
            result = cityMapper.ToDomain(cityEntity, options, name);
        }
        else
        {
            result = await googleHTTPClient.GetLocationOfCity(name);
        }

        result.Data?.ReadOptions = options;

        return result;
    }

    public async Task<Result<City>> Get(double latitude, double longitude, Action<CityReadOptions>? configureOptions = null)
    {
        Result<City> result;

        var options = CityReadOptions.Default;
        configureOptions?.Invoke(options);

        var cityEntity = await dbContext.Cities
            .ApplyReadOptions(options)
            .Include(c => c.AlternativeNames)
            .WhereCoordinates(latitude, longitude)
            .FirstOrDefaultAsync();

        if (cityEntity != null)
        {
            result = cityMapper.ToDomain(cityEntity, options);
        }
        else
        {
            result = await googleHTTPClient.GetNameOfCity(new City
            {
                Latitude = latitude,
                Longitude = longitude
            });
        }

        result.Data?.ReadOptions = options;

        return result;
    }

    public async Task Save(City city)
    {
        var lockKey = FormattableString.Invariant($"city:{Math.Round(city.Latitude, 3):F3}:{Math.Round(city.Longitude, 3):F3}");
        await using var cityLock = await AcquireCityLock(lockKey);

        var input = new SaveCityInput { City = city };
        var result = await Handle(input);

        if (!result.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to save city: {result.Error?.Message}");
        }
    }

    private async Task<IAsyncDisposable> AcquireCityLock(string lockKey)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            var handle = await lockService.TryAcquireLock(lockKey, TimeSpan.FromSeconds(15));
            if (handle is not null)
            {
                return handle;
            }

            await Task.Delay(25);
        }

        throw new TimeoutException($"Could not acquire city lock [{lockKey}] within timeout.");
    }

    /// <summary>
    /// Tale for saving a city to the database. Loads (or creates) the entity, assigns its
    /// alternative name, increments search statistics, and persists the result.
    /// </summary>
    protected override Tale<SaveCityResult> Tell() =>
        Open<LoadCityForSave>()
            .Read<AssignAlternativeNameChapter>()
            .Read<IncrementSearchCountChapter>()
            .Read<PersistCity>()
            .Finale(ctx => ctx.Output);
}
