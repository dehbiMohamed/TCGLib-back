namespace TCGLib.Back.Dtos;

public sealed record UpdateDeckRequest(
    string Name,
    string Format
);
