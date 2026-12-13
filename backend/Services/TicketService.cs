using backend.Data;
using backend.Dtos;
using backend.Models;

namespace backend.Services;

public class TicketService : ITicketService
{
    private readonly object _sync = new();
    private readonly List<PurchaseRequest> _items = [];
    private int _nextId = 1;
    private int _nextNumber = 1;

    public IReadOnlyList<PurchaseRequestResponse> GetAll(User actor)
    {
        lock (_sync)
        {
            var requests = actor.Role == UserRoles.PurchasingSpecialist
                ? _items.Where(item => item.AssigneeUserId == actor.Id)
                : _items;

            return requests.Select(ToResponse).ToArray();
        }
    }

    public TicketOperationResult<PurchaseRequestResponse> GetById(int id, User actor)
    {
        lock (_sync)
        {
            var item = _items.FirstOrDefault(request => request.Id == id);
            if (item is null)
            {
                return TicketOperationResult<PurchaseRequestResponse>.NotFound("Заявка не найдена.");
            }

            if (actor.Role == UserRoles.PurchasingSpecialist && item.AssigneeUserId != actor.Id)
            {
                return TicketOperationResult<PurchaseRequestResponse>.Conflict("Заявка не назначена текущему специалисту.");
            }

            return TicketOperationResult<PurchaseRequestResponse>.Success(ToResponse(item));
        }
    }

    public TicketOperationResult<PurchaseRequestResponse> Create(CreatePurchaseRequestRequest request, User actor)
    {
        if (actor.Role != UserRoles.SupplyEmployee)
        {
            return TicketOperationResult<PurchaseRequestResponse>.Conflict("Текущая роль не может создавать заявки в ЛР8.");
        }

        var title = request.Title!.Trim();
        var materialId = request.MaterialId!.Value;
        if (!InMemoryReferenceData.TryGetMaterial(materialId, out _))
        {
            return TicketOperationResult<PurchaseRequestResponse>.BadRequest("Материал с таким materialId не найден.", "materialId");
        }

        lock (_sync)
        {
            var item = new PurchaseRequest
            {
                Id = _nextId++,
                Number = $"ЗК-{_nextNumber++}",
                Title = title,
                MaterialId = materialId,
                Description = request.Description!,
                Status = PurchaseRequestStatuses.New,
                CreatedByUserId = actor.Id,
                AssigneeUserId = null,
                CreatedAt = DateTimeOffset.UtcNow,
            };

            _items.Add(item);
            return TicketOperationResult<PurchaseRequestResponse>.Success(ToResponse(item));
        }
    }

    public TicketOperationResult<PurchaseRequestResponse> Assign(int id, int assigneeUserId, User actor)
    {
        if (actor.Role is not (UserRoles.SupplyEmployee or UserRoles.SupplyManager))
        {
            return TicketOperationResult<PurchaseRequestResponse>.Conflict("Текущая роль не может назначать исполнителя в ЛР8.");
        }

        if (!InMemoryReferenceData.TryGetUser(assigneeUserId, out var assignee)
            || assignee.Role != UserRoles.PurchasingSpecialist)
        {
            return TicketOperationResult<PurchaseRequestResponse>.BadRequest("Исполнитель должен быть существующим специалистом по закупкам.", "assigneeUserId");
        }

        lock (_sync)
        {
            var item = _items.FirstOrDefault(request => request.Id == id);
            if (item is null)
            {
                return TicketOperationResult<PurchaseRequestResponse>.NotFound("Заявка не найдена.");
            }

            if (item.Status != PurchaseRequestStatuses.New)
            {
                return TicketOperationResult<PurchaseRequestResponse>.Conflict("Назначить исполнителя можно только заявке со статусом New.");
            }

            item.AssigneeUserId = assigneeUserId;
            return TicketOperationResult<PurchaseRequestResponse>.Success(ToResponse(item));
        }
    }

    public TicketOperationResult<PurchaseRequestResponse> ChangeStatus(int id, string status, User actor)
    {
        if (actor.Role != UserRoles.PurchasingSpecialist)
        {
            return TicketOperationResult<PurchaseRequestResponse>.Conflict("Менять статус может только назначенный специалист по закупкам.");
        }

        if (!PurchaseRequestStatuses.All.Contains(status, StringComparer.Ordinal))
        {
            return TicketOperationResult<PurchaseRequestResponse>.BadRequest("Недопустимый статус заявки.", "status");
        }

        lock (_sync)
        {
            var item = _items.FirstOrDefault(request => request.Id == id);
            if (item is null)
            {
                return TicketOperationResult<PurchaseRequestResponse>.NotFound("Заявка не найдена.");
            }

            if (item.AssigneeUserId is null)
            {
                return TicketOperationResult<PurchaseRequestResponse>.Conflict("У заявки не назначен исполнитель.");
            }

            if (item.AssigneeUserId != actor.Id)
            {
                return TicketOperationResult<PurchaseRequestResponse>.Conflict("Заявка назначена другому специалисту.");
            }

            var allowed = (item.Status, status) switch
            {
                (PurchaseRequestStatuses.New, PurchaseRequestStatuses.InProgress) => true,
                (PurchaseRequestStatuses.InProgress, PurchaseRequestStatuses.Closed) => true,
                (PurchaseRequestStatuses.New or PurchaseRequestStatuses.InProgress, PurchaseRequestStatuses.Cancelled) => true,
                _ => false,
            };

            if (!allowed)
            {
                return TicketOperationResult<PurchaseRequestResponse>.Conflict("Такой переход статуса запрещён.");
            }

            item.Status = status;
            return TicketOperationResult<PurchaseRequestResponse>.Success(ToResponse(item));
        }
    }

    private static PurchaseRequestResponse ToResponse(PurchaseRequest item)
    {
        InMemoryReferenceData.TryGetMaterial(item.MaterialId, out var material);
        var assigneeFullName = item.AssigneeUserId is int assigneeId
            && InMemoryReferenceData.TryGetUser(assigneeId, out var assignee)
                ? assignee.FullName
                : null;

        return new PurchaseRequestResponse
        {
            Id = item.Id,
            Number = item.Number,
            Title = item.Title,
            MaterialId = item.MaterialId,
            MaterialName = material.Name,
            Description = item.Description,
            Status = item.Status,
            CreatedByUserId = item.CreatedByUserId,
            AssigneeUserId = item.AssigneeUserId,
            AssigneeFullName = assigneeFullName,
            CreatedAt = item.CreatedAt,
        };
    }
}
