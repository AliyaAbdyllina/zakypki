using System.Linq.Expressions;
using backend.Data;
using backend.Dtos;
using backend.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace backend.Services;

public sealed class TicketService(AppDbContext db) : ITicketService
{
    private static readonly Expression<Func<PurchaseRequest, PurchaseRequestResponse>> ResponseProjection = item => new PurchaseRequestResponse
    {
        Id = item.Id, Number = item.Number, Title = item.Title,
        MaterialId = item.MaterialId, MaterialName = item.Material.Name,
        Description = item.Description, Status = item.Status,
        CreatedByUserId = item.CreatedByUserId, AssigneeUserId = item.AssigneeUserId,
        AssigneeFullName = item.Assignee == null ? null : item.Assignee.FullName,
        CreatedAt = item.CreatedAt,
    };

    public Task<User?> GetActorAsync(int userId, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);

    public async Task<IReadOnlyList<PurchaseRequestResponse>> GetAllAsync(User actor, CancellationToken cancellationToken)
    {
        var requests = db.PurchaseRequests.AsNoTracking();
        if (actor.Role == UserRoles.PurchasingSpecialist)
            requests = requests.Where(item => item.AssigneeUserId == actor.Id);

        return await requests.OrderBy(item => item.Id).Select(ResponseProjection).ToArrayAsync(cancellationToken);
    }

    public async Task<TicketOperationResult<PurchaseRequestResponse>> GetByIdAsync(int id, User actor, CancellationToken cancellationToken)
    {
        var item = await ReadResponseAsync(id, cancellationToken);
        if (item is null) return TicketOperationResult<PurchaseRequestResponse>.NotFound("Заявка не найдена.");
        if (actor.Role == UserRoles.PurchasingSpecialist && item.AssigneeUserId != actor.Id)
            return TicketOperationResult<PurchaseRequestResponse>.Conflict("Заявка не назначена текущему специалисту.");
        return TicketOperationResult<PurchaseRequestResponse>.Success(item);
    }

    public async Task<TicketOperationResult<PurchaseRequestResponse>> CreateAsync(CreatePurchaseRequestRequest request, User actor, CancellationToken cancellationToken)
    {
        if (actor.Role != UserRoles.SupplyEmployee)
            return TicketOperationResult<PurchaseRequestResponse>.Conflict("Текущая роль не может создавать заявки в ЛР8.");

        if (!await db.Materials.AnyAsync(material => material.Id == request.MaterialId, cancellationToken))
            return TicketOperationResult<PurchaseRequestResponse>.BadRequest("Материал с таким materialId не найден.", "materialId");

        // nextval атомарен между соединениями и не зависит от перезапуска API.
        var sequence = await db.Database.SqlQueryRaw<int>(
            "SELECT nextval('purchase_request_number_seq')::integer AS \"Value\"").SingleAsync(cancellationToken);
        var item = new PurchaseRequest
        {
            Id = 0, Number = $"ЗК-{sequence}", Title = request.Title!.Trim(),
            MaterialId = request.MaterialId!.Value, Description = request.Description!,
            Status = PurchaseRequestStatuses.New, CreatedByUserId = actor.Id,
            AssigneeUserId = null, CreatedAt = DateTimeOffset.UtcNow,
        };
        db.PurchaseRequests.Add(item);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "purchase_requests_number_key" })
        {
            return TicketOperationResult<PurchaseRequestResponse>.Conflict("Номер заявки уже занят. Повторите создание заявки.");
        }

        return TicketOperationResult<PurchaseRequestResponse>.Success((await ReadResponseAsync(item.Id, cancellationToken))!);
    }

    public async Task<TicketOperationResult<PurchaseRequestResponse>> AssignAsync(int id, int assigneeUserId, User actor, CancellationToken cancellationToken)
    {
        if (actor.Role is not (UserRoles.SupplyEmployee or UserRoles.SupplyManager))
            return TicketOperationResult<PurchaseRequestResponse>.Conflict("Текущая роль не может назначать исполнителя в ЛР8.");
        if (!await db.Users.AnyAsync(user => user.Id == assigneeUserId && user.Role == UserRoles.PurchasingSpecialist, cancellationToken))
            return TicketOperationResult<PurchaseRequestResponse>.BadRequest("Исполнитель должен быть существующим специалистом по закупкам.", "assigneeUserId");

        var item = await db.PurchaseRequests.SingleOrDefaultAsync(request => request.Id == id, cancellationToken);
        if (item is null) return TicketOperationResult<PurchaseRequestResponse>.NotFound("Заявка не найдена.");
        if (item.Status != PurchaseRequestStatuses.New)
            return TicketOperationResult<PurchaseRequestResponse>.Conflict("Назначить исполнителя можно только заявке со статусом New.");
        item.AssigneeUserId = assigneeUserId;
        return await SaveUpdateAsync(item, cancellationToken);
    }

    public async Task<TicketOperationResult<PurchaseRequestResponse>> ChangeStatusAsync(int id, string status, User actor, CancellationToken cancellationToken)
    {
        if (actor.Role != UserRoles.PurchasingSpecialist)
            return TicketOperationResult<PurchaseRequestResponse>.Conflict("Менять статус может только назначенный специалист по закупкам.");
        if (!PurchaseRequestStatuses.All.Contains(status, StringComparer.Ordinal))
            return TicketOperationResult<PurchaseRequestResponse>.BadRequest("Недопустимый статус заявки.", "status");

        var item = await db.PurchaseRequests.SingleOrDefaultAsync(request => request.Id == id, cancellationToken);
        if (item is null) return TicketOperationResult<PurchaseRequestResponse>.NotFound("Заявка не найдена.");
        if (item.AssigneeUserId is null)
            return TicketOperationResult<PurchaseRequestResponse>.Conflict("У заявки не назначен исполнитель.");
        if (item.AssigneeUserId != actor.Id)
            return TicketOperationResult<PurchaseRequestResponse>.Conflict("Заявка назначена другому специалисту.");

        var allowed = (item.Status, status) switch
        {
            (PurchaseRequestStatuses.New, PurchaseRequestStatuses.InProgress) => true,
            (PurchaseRequestStatuses.InProgress, PurchaseRequestStatuses.Closed) => true,
            (PurchaseRequestStatuses.New or PurchaseRequestStatuses.InProgress, PurchaseRequestStatuses.Cancelled) => true,
            _ => false,
        };
        if (!allowed) return TicketOperationResult<PurchaseRequestResponse>.Conflict("Такой переход статуса запрещён.");
        item.Status = status;
        return await SaveUpdateAsync(item, cancellationToken);
    }

    private async Task<TicketOperationResult<PurchaseRequestResponse>> SaveUpdateAsync(PurchaseRequest item, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return TicketOperationResult<PurchaseRequestResponse>.Conflict("Заявка изменена другим запросом. Обновите данные и повторите действие.");
        }
        return TicketOperationResult<PurchaseRequestResponse>.Success((await ReadResponseAsync(item.Id, cancellationToken))!);
    }

    private Task<PurchaseRequestResponse?> ReadResponseAsync(int id, CancellationToken cancellationToken) =>
        db.PurchaseRequests.AsNoTracking().Where(item => item.Id == id).Select(ResponseProjection).SingleOrDefaultAsync(cancellationToken);
}
