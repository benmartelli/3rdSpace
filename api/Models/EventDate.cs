namespace MessageApi.Models;

/// <summary>Represents a public 3rd Space event date.</summary>
public sealed record EventDate(
    string Id,
    DateTimeOffset Date,
    string Description,
    string Location,
    string Time);
