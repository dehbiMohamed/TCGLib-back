using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TCGLib.Back.Dtos;

namespace TCGLib.Back.Services;

public sealed class ScryfallCardService(HttpClient httpClient) : IScryfallCardService
{
    public async Task<IReadOnlyList<CardListItemResponse>> SearchCardsAsync(
        string? query,
        CancellationToken cancellationToken)
    {
        var trimmedQuery = query?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedQuery))
        {
            return [];
        }

        var scryfallQuery = $"{trimmedQuery} lang:en";
        var url = $"cards/search?q={Uri.EscapeDataString(scryfallQuery)}&unique=cards";

        using var response = await httpClient.GetAsync(url, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return [];
        }

        response.EnsureSuccessStatusCode();

        using var document = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: cancellationToken);
        if (document is null || !document.RootElement.TryGetProperty("data", out var dataElement))
        {
            return [];
        }

        var cards = new List<CardListItemResponse>();

        foreach (var cardElement in dataElement.EnumerateArray())
        {
            cards.Add(new CardListItemResponse(
                Id: GetString(cardElement, "id"),
                Name: GetString(cardElement, "name"),
                ImageUrl: GetCardImage(cardElement),
                SetName: GetString(cardElement, "set_name")));
        }

        return cards;
    }

    public async Task<CardDetailsResponse?> GetCardByIdAsync(string cardId, CancellationToken cancellationToken)
    {
        using var response = await httpClient.GetAsync($"cards/{Uri.EscapeDataString(cardId)}", cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        using var document = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: cancellationToken);
        if (document is null)
        {
            return null;
        }

        var cardElement = document.RootElement;

        return new CardDetailsResponse(
            Id: GetString(cardElement, "id"),
            Name: GetString(cardElement, "name"),
            ImageUrl: GetCardImage(cardElement),
            ManaCost: GetString(cardElement, "mana_cost"),
            TypeLine: GetTypeLine(cardElement),
            OracleText: GetText(cardElement, "oracle_text"),
            FlavorText: GetText(cardElement, "flavor_text"),
            SetName: GetString(cardElement, "set_name"),
            SetCode: GetString(cardElement, "set").ToUpperInvariant(),
            CollectorNumber: GetString(cardElement, "collector_number"),
            Rarity: GetString(cardElement, "rarity"),
            Artist: GetString(cardElement, "artist"),
            ReleasedAt: GetString(cardElement, "released_at"),
            Power: GetFaceValue(cardElement, "power"),
            Toughness: GetFaceValue(cardElement, "toughness"),
            Loyalty: GetFaceValue(cardElement, "loyalty"),
            Colors: GetColors(cardElement),
            ScryfallUri: GetString(cardElement, "scryfall_uri"));
    }

    private static string GetCardImage(JsonElement cardElement)
    {
        if (TryGetNestedString(cardElement, ["image_uris", "normal"], out var normalImage))
        {
            return normalImage;
        }

        if (TryGetCardFaceString(cardElement, "image_uris", "normal", out normalImage))
        {
            return normalImage;
        }

        if (TryGetNestedString(cardElement, ["image_uris", "small"], out var smallImage))
        {
            return smallImage;
        }

        return TryGetCardFaceString(cardElement, "image_uris", "small", out smallImage) ? smallImage : string.Empty;
    }

    private static string GetText(JsonElement cardElement, string propertyName)
    {
        var rootValue = GetString(cardElement, propertyName);
        if (!string.IsNullOrWhiteSpace(rootValue))
        {
            return rootValue;
        }

        return JoinCardFaceValues(cardElement, propertyName, "\n\n");
    }

    private static string GetTypeLine(JsonElement cardElement)
    {
        var rootValue = GetString(cardElement, "type_line");
        if (!string.IsNullOrWhiteSpace(rootValue))
        {
            return rootValue;
        }

        return JoinCardFaceValues(cardElement, "type_line", " // ");
    }

    private static string GetFaceValue(JsonElement cardElement, string propertyName)
    {
        var rootValue = GetString(cardElement, propertyName);
        if (!string.IsNullOrWhiteSpace(rootValue))
        {
            return rootValue;
        }

        return JoinCardFaceValues(cardElement, propertyName, " // ");
    }

    private static IReadOnlyList<string> GetColors(JsonElement cardElement)
    {
        if (cardElement.TryGetProperty("colors", out var colorsElement) && colorsElement.ValueKind == JsonValueKind.Array)
        {
            var rootColors = colorsElement
                .EnumerateArray()
                .Select(color => color.GetString())
                .OfType<string>()
                .Distinct()
                .ToArray();

            if (rootColors.Length > 0)
            {
                return rootColors;
            }
        }

        if (!cardElement.TryGetProperty("card_faces", out var cardFacesElement) || cardFacesElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return cardFacesElement
            .EnumerateArray()
            .Where(face => face.TryGetProperty("colors", out var nestedColors) && nestedColors.ValueKind == JsonValueKind.Array)
            .SelectMany(face => face.GetProperty("colors").EnumerateArray())
            .Select(color => color.GetString())
            .OfType<string>()
            .Distinct()
            .ToArray();
    }

    private static string JoinCardFaceValues(JsonElement cardElement, string propertyName, string separator)
    {
        if (!cardElement.TryGetProperty("card_faces", out var cardFacesElement) || cardFacesElement.ValueKind != JsonValueKind.Array)
        {
            return string.Empty;
        }

        var values = cardFacesElement
            .EnumerateArray()
            .Select(face => GetString(face, propertyName))
            .Where(value => !string.IsNullOrWhiteSpace(value));

        return string.Join(separator, values);
    }

    private static bool TryGetCardFaceString(JsonElement cardElement, string containerName, string propertyName, out string value)
    {
        value = string.Empty;

        if (!cardElement.TryGetProperty("card_faces", out var cardFacesElement) || cardFacesElement.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (var faceElement in cardFacesElement.EnumerateArray())
        {
            if (TryGetNestedString(faceElement, [containerName, propertyName], out value))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryGetNestedString(JsonElement element, IReadOnlyList<string> path, out string value)
    {
        value = string.Empty;
        var current = element;

        foreach (var segment in path)
        {
            if (!current.TryGetProperty(segment, out current))
            {
                return false;
            }
        }

        if (current.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = current.GetString() ?? string.Empty;
        return true;
    }

    private static string GetString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString() ?? string.Empty
            : string.Empty;
    }
}
