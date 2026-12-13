namespace backend.Dtos;

public sealed class PurchaseRequestResponse
{
    public required int Id { get; init; }
    public required string Number { get; init; }
    public required string Title { get; init; }
    public required int MaterialId { get; init; }
    public required string MaterialName { get; init; }
    public required string Description { get; init; }
    public required string Status { get; init; }
    public required int CreatedByUserId { get; init; }
    public int? AssigneeUserId { get; init; }
    public string? AssigneeFullName { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
}
