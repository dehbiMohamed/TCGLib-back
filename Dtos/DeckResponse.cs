namespace TCGLib.Back.Dtos;

public sealed record DeckResponse(
    string Id,
    string Name,
    string Format,
    DateTime CreatedAt,
    IReadOnlyList<DeckCardResponse> Cards
);
