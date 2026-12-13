using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace backend.Dtos;

public sealed class PatchAssigneeRequest
{
    [Required]
    [Range(1, int.MaxValue)]
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int? AssigneeUserId { get; init; }
}
