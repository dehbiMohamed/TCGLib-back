namespace TCGLib.Back.Dtos;

public sealed record AddDeckCardRequest(
    string CardId,
    string Name,
    string ImageUrl
);
