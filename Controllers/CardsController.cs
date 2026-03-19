using Microsoft.AspNetCore.Mvc;
using TCGLib.Back.Dtos;
using TCGLib.Back.Services;

namespace TCGLib.Back.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class CardsController(IScryfallCardService scryfallCardService) : ControllerBase
{
    [HttpGet("search")]
    [ProducesResponseType(typeof(IReadOnlyList<CardListItemResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CardListItemResponse>>> Search(
        [FromQuery] string? query,
        CancellationToken cancellationToken)
    {
        var cards = await scryfallCardService.SearchCardsAsync(query, cancellationToken);
        return Ok(cards);
    }

    [HttpGet("{cardId}")]
    [ProducesResponseType(typeof(CardDetailsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CardDetailsResponse>> GetById(
        string cardId,
        CancellationToken cancellationToken)
    {
        var card = await scryfallCardService.GetCardByIdAsync(cardId, cancellationToken);
        return card is null ? NotFound() : Ok(card);
    }
}
