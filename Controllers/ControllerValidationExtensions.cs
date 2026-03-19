using Microsoft.AspNetCore.Mvc;

namespace TCGLib.Back.Controllers;

internal static class ControllerValidationExtensions
{
    public static ActionResult RequiredFieldsProblem(this ControllerBase controller, params string[] fieldNames)
    {
        var errors = fieldNames.ToDictionary(
            fieldName => fieldName,
            _ => new[] { "Ce champ est requis." },
            StringComparer.OrdinalIgnoreCase);

        return new BadRequestObjectResult(new ValidationProblemDetails(errors)
        {
            Title = "Requete invalide",
            Detail = "Un ou plusieurs champs obligatoires sont manquants ou invalides.",
            Status = StatusCodes.Status400BadRequest,
        });
    }
}
