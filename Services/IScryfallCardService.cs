using TCGLib.Back.Dtos;

namespace TCGLib.Back.Services;

public interface IScryfallCardService
{
    Task<IReadOnlyList<CardListItemResponse>> SearchCardsAsync(string? query, CancellationToken cancellationToken);

    Task<CardDetailsResponse?> GetCardByIdAsync(string cardId, CancellationToken cancellationToken);
}
