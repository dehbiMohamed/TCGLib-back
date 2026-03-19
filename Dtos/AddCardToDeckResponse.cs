namespace TCGLib.Back.Dtos;

public sealed record AddCardToDeckResponse(
    bool Added,
    string Reason,
    DeckResponse? Deck
);
