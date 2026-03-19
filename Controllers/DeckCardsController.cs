using Microsoft.AspNetCore.Mvc;
using TCGLib.Back.Dtos;
using TCGLib.Back.Services;

namespace TCGLib.Back.Controllers;

[ApiController]
[Route("api/decks/{deckId}/cards")]
public sealed class DeckCardsController(IDeckService deckService) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(AddCardToDeckResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AddCardToDeckResponse>> Post(
        string deckId,
        [FromBody] AddDeckCardRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(deckId))
        {
            return this.RequiredFieldsProblem(nameof(deckId));
        }

        if (string.IsNullOrWhiteSpace(request.CardId) || string.IsNullOrWhiteSpace(request.Name))
        {
            return this.RequiredFieldsProblem(nameof(request.CardId), nameof(request.Name));
        }

        var result = await deckService.AddCardToDeckAsync(deckId, request, cancellationToken);
        return result.Reason == DeckOperationReasons.DeckNotFound ? NotFound() : Ok(result);
    }

    [HttpDelete("{cardId}")]
    [ProducesResponseType(typeof(DeckResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DeckResponse>> Delete(
        string deckId,
        string cardId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(deckId) || string.IsNullOrWhiteSpace(cardId))
        {
            return this.RequiredFieldsProblem(nameof(deckId), nameof(cardId));
        }

        var deck = await deckService.RemoveCardFromDeckAsync(deckId, cardId, cancellationToken);
        return deck is null ? NotFound() : Ok(deck);
    }
}
