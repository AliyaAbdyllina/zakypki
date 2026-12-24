using backend.Dtos;
using backend.Models;

namespace backend.Services;

public interface ITicketService
{
    Task<User?> GetActorAsync(int userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PurchaseRequestResponse>> GetAllAsync(User actor, CancellationToken cancellationToken);
    Task<TicketOperationResult<PurchaseRequestResponse>> GetByIdAsync(int id, User actor, CancellationToken cancellationToken);
    Task<TicketOperationResult<PurchaseRequestResponse>> CreateAsync(CreatePurchaseRequestRequest request, User actor, CancellationToken cancellationToken);
    Task<TicketOperationResult<PurchaseRequestResponse>> AssignAsync(int id, int assigneeUserId, User actor, CancellationToken cancellationToken);
    Task<TicketOperationResult<PurchaseRequestResponse>> ChangeStatusAsync(int id, string status, User actor, CancellationToken cancellationToken);
}
