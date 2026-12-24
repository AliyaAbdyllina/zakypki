namespace backend.Models;

public sealed class PurchaseRequest
{
    public required int Id { get; init; }
    public required string Number { get; init; }
    public required string Title { get; init; }
    public required int MaterialId { get; init; }
    public required string Description { get; init; }
    public required string Status { get; set; }
    public required int CreatedByUserId { get; init; }
    public int? AssigneeUserId { get; set; }
    public required DateTimeOffset CreatedAt { get; init; }
    public Material Material { get; set; } = null!;
    public User CreatedBy { get; set; } = null!;
    public User? Assignee { get; set; }
}

public static class PurchaseRequestStatuses
{
    public const string New = "New";
    public const string InProgress = "InProgress";
    public const string Closed = "Closed";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All = [New, InProgress, Closed, Cancelled];
}
