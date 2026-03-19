namespace TCGLib.Back.Dtos;

public sealed record CreateDeckRequest(
    string? Id,
    string Name,
    string Format,
    DateTime? CreatedAt,
    IReadOnlyList<DeckCardRequest>? Cards
);
