using System.Globalization;
using System.Text;
using Microsoft.Data.SqlClient;
using TCGLib.Back.Dtos;

namespace TCGLib.Back.Services;

public sealed class SqlDeckService(IConfiguration configuration) : IDeckService
{
    private readonly string connectionString = configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        var databaseName = builder.InitialCatalog;

        if (string.IsNullOrWhiteSpace(databaseName))
        {
            throw new InvalidOperationException("The database name is missing from the SQL connection string.");
        }

        var masterBuilder = new SqlConnectionStringBuilder(connectionString)
        {
            InitialCatalog = "master",
        };

        await using (var masterConnection = new SqlConnection(masterBuilder.ConnectionString))
        {
            await masterConnection.OpenAsync(cancellationToken);

            await using var createDatabaseCommand = masterConnection.CreateCommand();
            createDatabaseCommand.CommandText =
                $"IF DB_ID(N'{EscapeSqlLiteral(databaseName)}') IS NULL CREATE DATABASE [{EscapeSqlIdentifier(databaseName)}];";

            await createDatabaseCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var createTablesCommand = connection.CreateCommand();
        createTablesCommand.CommandText =
            """
            IF OBJECT_ID(N'dbo.Decks', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Decks
                (
                    Id NVARCHAR(128) NOT NULL CONSTRAINT PK_Decks PRIMARY KEY,
                    Name NVARCHAR(200) NOT NULL,
                    Format NVARCHAR(50) NOT NULL,
                    CreatedAt DATETIME2 NOT NULL
                );
            END;

            IF OBJECT_ID(N'dbo.DeckCards', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.DeckCards
                (
                    DeckId NVARCHAR(128) NOT NULL,
                    CardId NVARCHAR(128) NOT NULL,
                    Name NVARCHAR(200) NOT NULL,
                    ImageUrl NVARCHAR(1000) NOT NULL,
                    Quantity INT NOT NULL CONSTRAINT DF_DeckCards_Quantity DEFAULT (1),
                    CONSTRAINT PK_DeckCards PRIMARY KEY (DeckId, CardId),
                    CONSTRAINT FK_DeckCards_Decks FOREIGN KEY (DeckId) REFERENCES dbo.Decks(Id) ON DELETE CASCADE,
                    CONSTRAINT CK_DeckCards_Quantity CHECK (Quantity > 0)
                );

                CREATE INDEX IX_DeckCards_DeckId ON dbo.DeckCards(DeckId);
            END;
            """;

        await createTablesCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DeckResponse>> GetDecksAsync(CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await ReadDecksAsync(connection, transaction: null, deckId: null, cancellationToken);
    }

    public async Task<DeckResponse?> GetDeckByIdAsync(string deckId, CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        var decks = await ReadDecksAsync(connection, transaction: null, deckId.Trim(), cancellationToken);
        return decks.SingleOrDefault();
    }

    public async Task<DeckResponse?> CreateDeckAsync(CreateDeckRequest request, CancellationToken cancellationToken)
    {
        var trimmedName = request.Name.Trim();
        var trimmedFormat = request.Format.Trim();

        if (string.IsNullOrWhiteSpace(trimmedName) || string.IsNullOrWhiteSpace(trimmedFormat))
        {
            return null;
        }

        var deckId = string.IsNullOrWhiteSpace(request.Id) ? BuildDeckId(trimmedName) : request.Id.Trim();
        var createdAt = (request.CreatedAt ?? DateTime.UtcNow).ToUniversalTime();
        var cards = NormalizeCards(request.Cards);

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

        await using (var createDeckCommand = connection.CreateCommand())
        {
            createDeckCommand.Transaction = transaction;
            createDeckCommand.CommandText =
                """
                INSERT INTO dbo.Decks (Id, Name, Format, CreatedAt)
                VALUES (@id, @name, @format, @createdAt);
                """;

            createDeckCommand.Parameters.AddWithValue("@id", deckId);
            createDeckCommand.Parameters.AddWithValue("@name", trimmedName);
            createDeckCommand.Parameters.AddWithValue("@format", trimmedFormat);
            createDeckCommand.Parameters.AddWithValue("@createdAt", createdAt);

            await createDeckCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (var card in cards)
        {
            await InsertDeckCardAsync(connection, transaction, deckId, card, cancellationToken);
        }

        var createdDeck = await ReadSingleDeckAsync(connection, transaction, deckId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return createdDeck;
    }

    public async Task<DeckResponse?> UpdateDeckAsync(
        string deckId,
        UpdateDeckRequest request,
        CancellationToken cancellationToken)
    {
        var trimmedDeckId = deckId.Trim();
        var trimmedName = request.Name.Trim();
        var trimmedFormat = request.Format.Trim();

        if (string.IsNullOrWhiteSpace(trimmedDeckId) ||
            string.IsNullOrWhiteSpace(trimmedName) ||
            string.IsNullOrWhiteSpace(trimmedFormat))
        {
            return null;
        }

        await using var connection = await OpenConnectionAsync(cancellationToken);

        await using var updateDeckCommand = connection.CreateCommand();
        updateDeckCommand.CommandText =
            """
            UPDATE dbo.Decks
            SET Name = @name,
                Format = @format
            WHERE Id = @deckId;
            """;

        updateDeckCommand.Parameters.AddWithValue("@deckId", trimmedDeckId);
        updateDeckCommand.Parameters.AddWithValue("@name", trimmedName);
        updateDeckCommand.Parameters.AddWithValue("@format", trimmedFormat);

        var updatedRows = await updateDeckCommand.ExecuteNonQueryAsync(cancellationToken);
        if (updatedRows == 0)
        {
            return null;
        }

        return await ReadSingleDeckAsync(connection, transaction: null, trimmedDeckId, cancellationToken);
    }

    public async Task<bool> DeleteDeckAsync(string deckId, CancellationToken cancellationToken)
    {
        var trimmedDeckId = deckId.Trim();
        if (string.IsNullOrWhiteSpace(trimmedDeckId))
        {
            return false;
        }

        await using var connection = await OpenConnectionAsync(cancellationToken);

        await using var deleteDeckCommand = connection.CreateCommand();
        deleteDeckCommand.CommandText =
            """
            DELETE FROM dbo.Decks
            WHERE Id = @deckId;
            """;

        deleteDeckCommand.Parameters.AddWithValue("@deckId", trimmedDeckId);
        var deletedRows = await deleteDeckCommand.ExecuteNonQueryAsync(cancellationToken);
        return deletedRows > 0;
    }

    public async Task<AddCardToDeckResponse> AddCardToDeckAsync(
        string deckId,
        AddDeckCardRequest request,
        CancellationToken cancellationToken)
    {
        var trimmedDeckId = deckId.Trim();
        var trimmedCardId = request.CardId.Trim();
        var trimmedName = request.Name.Trim();
        var trimmedImageUrl = request.ImageUrl.Trim();

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

        var deckFormat = await GetDeckFormatAsync(connection, transaction, trimmedDeckId, cancellationToken);
        if (deckFormat is null)
        {
            return new AddCardToDeckResponse(false, DeckOperationReasons.DeckNotFound, null);
        }

        int? existingQuantity;

        await using (var getCardCommand = connection.CreateCommand())
        {
            getCardCommand.Transaction = transaction;
            getCardCommand.CommandText =
                """
                SELECT Quantity
                FROM dbo.DeckCards
                WHERE DeckId = @deckId AND CardId = @cardId;
                """;

            getCardCommand.Parameters.AddWithValue("@deckId", trimmedDeckId);
            getCardCommand.Parameters.AddWithValue("@cardId", trimmedCardId);

            var quantityResult = await getCardCommand.ExecuteScalarAsync(cancellationToken);
            existingQuantity = quantityResult is null || quantityResult is DBNull
                ? null
                : Convert.ToInt32(quantityResult, CultureInfo.InvariantCulture);
        }

        if (IsCommanderFormat(deckFormat) && existingQuantity.HasValue)
        {
            var currentDeck = await ReadSingleDeckAsync(connection, transaction, trimmedDeckId, cancellationToken);
            await transaction.RollbackAsync(cancellationToken);
            return new AddCardToDeckResponse(false, DeckOperationReasons.CommanderSingleton, currentDeck);
        }

        if (existingQuantity.HasValue)
        {
            await using var updateCardCommand = connection.CreateCommand();
            updateCardCommand.Transaction = transaction;
            updateCardCommand.CommandText =
                """
                UPDATE dbo.DeckCards
                SET Quantity = Quantity + 1
                WHERE DeckId = @deckId AND CardId = @cardId;
                """;

            updateCardCommand.Parameters.AddWithValue("@deckId", trimmedDeckId);
            updateCardCommand.Parameters.AddWithValue("@cardId", trimmedCardId);

            await updateCardCommand.ExecuteNonQueryAsync(cancellationToken);
        }
        else
        {
            await InsertDeckCardAsync(
                connection,
                transaction,
                trimmedDeckId,
                new DeckCardRequest(trimmedCardId, trimmedName, trimmedImageUrl, 1),
                cancellationToken);
        }

        var updatedDeck = await ReadSingleDeckAsync(connection, transaction, trimmedDeckId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new AddCardToDeckResponse(true, DeckOperationReasons.Added, updatedDeck);
    }

    public async Task<DeckResponse?> RemoveCardFromDeckAsync(
        string deckId,
        string cardId,
        CancellationToken cancellationToken)
    {
        var trimmedDeckId = deckId.Trim();
        var trimmedCardId = cardId.Trim();

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

        var currentDeck = await ReadSingleDeckAsync(connection, transaction, trimmedDeckId, cancellationToken);
        if (currentDeck is null)
        {
            return null;
        }

        int? existingQuantity;

        await using (var getCardCommand = connection.CreateCommand())
        {
            getCardCommand.Transaction = transaction;
            getCardCommand.CommandText =
                """
                SELECT Quantity
                FROM dbo.DeckCards
                WHERE DeckId = @deckId AND CardId = @cardId;
                """;

            getCardCommand.Parameters.AddWithValue("@deckId", trimmedDeckId);
            getCardCommand.Parameters.AddWithValue("@cardId", trimmedCardId);

            var quantityResult = await getCardCommand.ExecuteScalarAsync(cancellationToken);
            existingQuantity = quantityResult is null || quantityResult is DBNull
                ? null
                : Convert.ToInt32(quantityResult, CultureInfo.InvariantCulture);
        }

        if (!existingQuantity.HasValue)
        {
            await transaction.RollbackAsync(cancellationToken);
            return currentDeck;
        }

        await using var updateCardCommand = connection.CreateCommand();
        updateCardCommand.Transaction = transaction;

        if (existingQuantity.Value <= 1)
        {
            updateCardCommand.CommandText =
                """
                DELETE FROM dbo.DeckCards
                WHERE DeckId = @deckId AND CardId = @cardId;
                """;
        }
        else
        {
            updateCardCommand.CommandText =
                """
                UPDATE dbo.DeckCards
                SET Quantity = Quantity - 1
                WHERE DeckId = @deckId AND CardId = @cardId;
                """;
        }

        updateCardCommand.Parameters.AddWithValue("@deckId", trimmedDeckId);
        updateCardCommand.Parameters.AddWithValue("@cardId", trimmedCardId);

        await updateCardCommand.ExecuteNonQueryAsync(cancellationToken);

        var updatedDeck = await ReadSingleDeckAsync(connection, transaction, trimmedDeckId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return updatedDeck;
    }

    private async Task<SqlConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    private static string EscapeSqlIdentifier(string identifier)
    {
        return identifier.Replace("]", "]]", StringComparison.Ordinal);
    }

    private static string EscapeSqlLiteral(string value)
    {
        return value.Replace("'", "''", StringComparison.Ordinal);
    }

    private static bool IsCommanderFormat(string format)
    {
        return format.Trim().Equals("commander", StringComparison.OrdinalIgnoreCase);
    }

    private static string BuildDeckId(string name)
    {
        var normalizedName = name.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var slugBuilder = new StringBuilder();
        var previousWasSeparator = false;

        foreach (var character in normalizedName)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(character))
            {
                slugBuilder.Append(character);
                previousWasSeparator = false;
                continue;
            }

            if (previousWasSeparator)
            {
                continue;
            }

            slugBuilder.Append('-');
            previousWasSeparator = true;
        }

        var slug = slugBuilder.ToString().Trim('-');
        return $"{(string.IsNullOrWhiteSpace(slug) ? "deck" : slug)}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
    }

    private static IReadOnlyList<DeckCardRequest> NormalizeCards(IReadOnlyList<DeckCardRequest>? cards)
    {
        if (cards is null || cards.Count == 0)
        {
            return [];
        }

        return cards
            .Where(card => !string.IsNullOrWhiteSpace(card.CardId) && !string.IsNullOrWhiteSpace(card.Name))
            .GroupBy(card => card.CardId.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var card = group.Last();
                return new DeckCardRequest(
                    group.Key,
                    card.Name.Trim(),
                    card.ImageUrl.Trim(),
                    group.Sum(item => Math.Max(item.Quantity, 1)));
            })
            .ToArray();
    }

    private async Task InsertDeckCardAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        string deckId,
        DeckCardRequest card,
        CancellationToken cancellationToken)
    {
        await using var insertCardCommand = connection.CreateCommand();
        insertCardCommand.Transaction = transaction;
        insertCardCommand.CommandText =
            """
            INSERT INTO dbo.DeckCards (DeckId, CardId, Name, ImageUrl, Quantity)
            VALUES (@deckId, @cardId, @name, @imageUrl, @quantity);
            """;

        insertCardCommand.Parameters.AddWithValue("@deckId", deckId);
        insertCardCommand.Parameters.AddWithValue("@cardId", card.CardId.Trim());
        insertCardCommand.Parameters.AddWithValue("@name", card.Name.Trim());
        insertCardCommand.Parameters.AddWithValue("@imageUrl", card.ImageUrl.Trim());
        insertCardCommand.Parameters.AddWithValue("@quantity", Math.Max(card.Quantity, 1));

        await insertCardCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<string?> GetDeckFormatAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        string deckId,
        CancellationToken cancellationToken)
    {
        await using var getDeckFormatCommand = connection.CreateCommand();
        getDeckFormatCommand.Transaction = transaction;
        getDeckFormatCommand.CommandText =
            """
            SELECT Format
            FROM dbo.Decks
            WHERE Id = @deckId;
            """;

        getDeckFormatCommand.Parameters.AddWithValue("@deckId", deckId);
        var formatResult = await getDeckFormatCommand.ExecuteScalarAsync(cancellationToken);

        return formatResult is null || formatResult is DBNull
            ? null
            : Convert.ToString(formatResult, CultureInfo.InvariantCulture);
    }

    private async Task<DeckResponse?> ReadSingleDeckAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        string deckId,
        CancellationToken cancellationToken)
    {
        var decks = await ReadDecksAsync(connection, transaction, deckId, cancellationToken);
        return decks.SingleOrDefault();
    }

    private async Task<IReadOnlyList<DeckResponse>> ReadDecksAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        string? deckId,
        CancellationToken cancellationToken)
    {
        var decks = new Dictionary<string, DeckResponse>(StringComparer.Ordinal);

        await using (var getDecksCommand = connection.CreateCommand())
        {
            getDecksCommand.Transaction = transaction;
            getDecksCommand.CommandText = deckId is null
                ? """
                  SELECT Id, Name, Format, CreatedAt
                  FROM dbo.Decks
                  ORDER BY CreatedAt DESC, Name ASC;
                  """
                : """
                  SELECT Id, Name, Format, CreatedAt
                  FROM dbo.Decks
                  WHERE Id = @deckId;
                  """;

            if (deckId is not null)
            {
                getDecksCommand.Parameters.AddWithValue("@deckId", deckId);
            }

            await using var reader = await getDecksCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var cards = new List<DeckCardResponse>();
                var createdAt = DateTime.SpecifyKind(reader.GetDateTime(3), DateTimeKind.Utc);
                var deck = new DeckResponse(
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    createdAt,
                    cards);

                decks[deck.Id] = deck;
            }
        }

        if (decks.Count == 0)
        {
            return [];
        }

        await using var getCardsCommand = connection.CreateCommand();
        getCardsCommand.Transaction = transaction;
        getCardsCommand.CommandText = deckId is null
            ? """
              SELECT DeckId, CardId, Name, ImageUrl, Quantity
              FROM dbo.DeckCards
              ORDER BY DeckId, Name ASC, CardId ASC;
              """
            : """
              SELECT DeckId, CardId, Name, ImageUrl, Quantity
              FROM dbo.DeckCards
              WHERE DeckId = @deckId
              ORDER BY Name ASC, CardId ASC;
              """;

        if (deckId is not null)
        {
            getCardsCommand.Parameters.AddWithValue("@deckId", deckId);
        }

        await using var cardsReader = await getCardsCommand.ExecuteReaderAsync(cancellationToken);
        while (await cardsReader.ReadAsync(cancellationToken))
        {
            var currentDeckId = cardsReader.GetString(0);
            if (!decks.TryGetValue(currentDeckId, out var deck))
            {
                continue;
            }

            ((List<DeckCardResponse>)deck.Cards).Add(new DeckCardResponse(
                cardsReader.GetString(1),
                cardsReader.GetString(2),
                cardsReader.GetString(3),
                cardsReader.GetInt32(4)));
        }

        return decks.Values.ToArray();
    }
}
