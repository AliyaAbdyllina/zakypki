using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public sealed class PatchStatusRequest
{
    [Required]
    public string? Status { get; init; }
}
