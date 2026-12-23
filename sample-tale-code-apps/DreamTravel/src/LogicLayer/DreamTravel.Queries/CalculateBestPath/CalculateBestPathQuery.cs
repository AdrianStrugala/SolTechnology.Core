﻿using FluentValidation;
using SolTechnology.Core.CQRS;

namespace DreamTravel.Queries.CalculateBestPath;

public class CalculateBestPathQuery : IQuery<CalculateBestPathResult>
{
    public List<CityQueryModel> Cities { get; set; } = new();

    public class CityQueryModel
    {
        public string Name { get; set; } = null!;
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public string Country { get; set; } = null!;
    }
}

public class CalculateBestPathQueryValidator : AbstractValidator<CalculateBestPathQuery>
{
    public CalculateBestPathQueryValidator()
    {
        RuleFor(x => x.Cities)
            .NotNull()
            .Must(cities => cities is { Count: >= 2 })
            .WithMessage("At least two cities are required.");
    }
}
