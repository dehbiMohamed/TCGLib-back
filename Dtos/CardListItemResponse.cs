namespace TCGLib.Back.Dtos;

public sealed record CardListItemResponse(
    string Id,
    string Name,
    string ImageUrl,
    string SetName
);
