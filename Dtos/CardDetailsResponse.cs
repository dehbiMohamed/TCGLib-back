namespace TCGLib.Back.Dtos;

public sealed record CardDetailsResponse(
    string Id,
    string Name,
    string ImageUrl,
    string ManaCost,
    string TypeLine,
    string OracleText,
    string FlavorText,
    string SetName,
    string SetCode,
    string CollectorNumber,
    string Rarity,
    string Artist,
    string ReleasedAt,
    string Power,
    string Toughness,
    string Loyalty,
    IReadOnlyList<string> Colors,
    string ScryfallUri
);
