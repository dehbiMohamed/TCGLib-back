namespace TCGLib.Back.Dtos;

public sealed record DeckCardRequest(
    string CardId,
    string Name,
    string ImageUrl,
    int Quantity
);
