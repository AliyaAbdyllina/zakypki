using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace backend.Dtos;

public sealed class CreatePurchaseRequestRequest : IValidatableObject
{
    public string? Title { get; init; }

    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int? MaterialId { get; init; }

    public string? Description { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var titleLength = Title?.Trim().Length ?? 0;
        if (titleLength is < 5 or > 80)
        {
            yield return new ValidationResult(
                "Заголовок должен содержать от 5 до 80 символов после удаления пробелов по краям.",
                [nameof(Title)]);
        }

        if (MaterialId is null or <= 0)
        {
            yield return new ValidationResult(
                "Укажите целый идентификатор материала больше нуля.",
                [nameof(MaterialId)]);
        }

        var descriptionLength = Description?.Length ?? 0;
        if (descriptionLength is < 10 or > 500 || string.IsNullOrWhiteSpace(Description))
        {
            yield return new ValidationResult(
                "Описание должно содержать от 10 до 500 символов.",
                [nameof(Description)]);
        }
    }
}
