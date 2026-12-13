using backend.Dtos;
using backend.Models;

namespace backend.Services;

public interface ITicketService
{
    IReadOnlyList<PurchaseRequestResponse> GetAll(User actor);
    TicketOperationResult<PurchaseRequestResponse> GetById(int id, User actor);
    TicketOperationResult<PurchaseRequestResponse> Create(CreatePurchaseRequestRequest request, User actor);
    TicketOperationResult<PurchaseRequestResponse> Assign(int id, int assigneeUserId, User actor);
    TicketOperationResult<PurchaseRequestResponse> ChangeStatus(int id, string status, User actor);
}
