using TCGLib.Back.Dtos;

namespace TCGLib.Back.Services;

public interface IDeckService
{
    Task InitializeAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<DeckResponse>> GetDecksAsync(CancellationToken cancellationToken);

    Task<DeckResponse?> GetDeckByIdAsync(string deckId, CancellationToken cancellationToken);

    Task<DeckResponse?> CreateDeckAsync(CreateDeckRequest request, CancellationToken cancellationToken);

    Task<DeckResponse?> UpdateDeckAsync(string deckId, UpdateDeckRequest request, CancellationToken cancellationToken);

    Task<bool> DeleteDeckAsync(string deckId, CancellationToken cancellationToken);

    Task<AddCardToDeckResponse> AddCardToDeckAsync(
        string deckId,
        AddDeckCardRequest request,
        CancellationToken cancellationToken);

    Task<DeckResponse?> RemoveCardFromDeckAsync(string deckId, string cardId, CancellationToken cancellationToken);
}
