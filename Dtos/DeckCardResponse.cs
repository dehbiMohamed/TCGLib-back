namespace TCGLib.Back.Dtos;

public sealed record DeckCardResponse(
    string CardId,
    string Name,
    string ImageUrl,
    int Quantity
);
