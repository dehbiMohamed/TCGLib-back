using Microsoft.AspNetCore.Mvc;
using TCGLib.Back.Dtos;
using TCGLib.Back.Services;

namespace TCGLib.Back.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class DecksController(IDeckService deckService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<DeckResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DeckResponse>>> Get(CancellationToken cancellationToken)
    {
        var decks = await deckService.GetDecksAsync(cancellationToken);
        return Ok(decks);
    }

    [HttpGet("{deckId}")]
    [ProducesResponseType(typeof(DeckResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DeckResponse>> GetById(string deckId, CancellationToken cancellationToken)
    {
        var deck = await deckService.GetDeckByIdAsync(deckId, cancellationToken);
        return deck is null ? NotFound() : Ok(deck);
    }

    [HttpPost]
    [ProducesResponseType(typeof(DeckResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DeckResponse>> Post(
        [FromBody] CreateDeckRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Format))
        {
            return this.RequiredFieldsProblem(nameof(request.Name), nameof(request.Format));
        }

        var deck = await deckService.CreateDeckAsync(request, cancellationToken);
        if (deck is null)
        {
            return this.RequiredFieldsProblem(nameof(request.Name), nameof(request.Format));
        }

        return CreatedAtAction(nameof(GetById), new { deckId = deck.Id }, deck);
    }

    [HttpPut("{deckId}")]
    [ProducesResponseType(typeof(DeckResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DeckResponse>> Put(
        string deckId,
        [FromBody] UpdateDeckRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(deckId))
        {
            return this.RequiredFieldsProblem(nameof(deckId));
        }

        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Format))
        {
            return this.RequiredFieldsProblem(nameof(request.Name), nameof(request.Format));
        }

        var deck = await deckService.UpdateDeckAsync(deckId, request, cancellationToken);
        return deck is null ? NotFound() : Ok(deck);
    }

    [HttpDelete("{deckId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string deckId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(deckId))
        {
            return this.RequiredFieldsProblem(nameof(deckId));
        }

        var deleted = await deckService.DeleteDeckAsync(deckId, cancellationToken);
        return deleted ? NoContent() : NotFound();
    }
}
