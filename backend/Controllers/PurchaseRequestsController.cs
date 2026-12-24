using backend.Dtos;
using backend.Models;
using backend.Services;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

[ApiController]
[Route("api/purchase-requests")]
public sealed class PurchaseRequestsController : ControllerBase
{
    private const string UserIdHeader = "X-User-Id";
    private readonly ITicketService _ticketService;

    public PurchaseRequestsController(ITicketService ticketService)
    {
        _ticketService = ticketService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<PurchaseRequestResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var actor = await GetActorAsync(cancellationToken);
        if (actor is null) return InvalidActor();
        return Ok(await _ticketService.GetAllAsync(actor, cancellationToken));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(PurchaseRequestResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var actor = await GetActorAsync(cancellationToken);
        if (actor is null) return InvalidActor();
        return ToActionResult(await _ticketService.GetByIdAsync(id, actor, cancellationToken));
    }

    [HttpPost]
    [ProducesResponseType(typeof(PurchaseRequestResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] CreatePurchaseRequestRequest request, CancellationToken cancellationToken)
    {
        var actor = await GetActorAsync(cancellationToken);
        if (actor is null) return InvalidActor();

        HttpContext.Items["materialId"] = request.MaterialId;
        var result = await _ticketService.CreateAsync(request, actor, cancellationToken);
        return result.Error switch
        {
            TicketOperationError.None => CreatedAtAction(
                nameof(GetById),
                new { id = result.Value!.Id },
                result.Value),
            _ => ToActionResult(result),
        };
    }

    [HttpPatch("{id:int}/assignee")]
    [ProducesResponseType(typeof(PurchaseRequestResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Assign(int id, [FromBody] PatchAssigneeRequest request, CancellationToken cancellationToken)
    {
        var actor = await GetActorAsync(cancellationToken);
        if (actor is null) return InvalidActor();
        return ToActionResult(await _ticketService.AssignAsync(id, request.AssigneeUserId!.Value, actor, cancellationToken));
    }

    [HttpPatch("{id:int}/status")]
    [ProducesResponseType(typeof(PurchaseRequestResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ChangeStatus(int id, [FromBody] PatchStatusRequest request, CancellationToken cancellationToken)
    {
        var actor = await GetActorAsync(cancellationToken);
        if (actor is null) return InvalidActor();
        return ToActionResult(await _ticketService.ChangeStatusAsync(id, request.Status!, actor, cancellationToken));
    }

    private async Task<User?> GetActorAsync(CancellationToken cancellationToken)
    {
        var rawUserId = Request.Headers[UserIdHeader].ToString();
        return int.TryParse(rawUserId, out var userId) && userId > 0
            ? await _ticketService.GetActorAsync(userId, cancellationToken)
            : null;
    }

    private ObjectResult InvalidActor() => Problem(
        statusCode: StatusCodes.Status400BadRequest,
        title: "Проверьте X-User-Id",
        detail: "Передайте существующий положительный ID локального тестового пользователя.");

    private IActionResult ToActionResult<T>(TicketOperationResult<T> result)
    {
        if (result.Succeeded)
        {
            return Ok(result.Value);
        }

        if (result.Error == TicketOperationError.BadRequest)
        {
            var field = result.Field ?? "request";
            var problem = new ValidationProblemDetails(
                new Dictionary<string, string[]> { [field] = [result.Message ?? "Проверьте значение."] })
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Проверьте поля",
                Type = "about:blank",
            };
            var response = new BadRequestObjectResult(problem);
            response.ContentTypes.Add("application/problem+json");
            return response;
        }

        var statusCode = result.Error switch
        {
            TicketOperationError.NotFound => StatusCodes.Status404NotFound,
            TicketOperationError.Conflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status500InternalServerError,
        };

        var title = result.Error switch
        {
            TicketOperationError.NotFound => "Заявка не найдена",
            TicketOperationError.Conflict => "Операция недоступна в текущем состоянии",
            _ => "Не удалось обработать запрос",
        };

        return Problem(statusCode: statusCode, title: title, detail: result.Message);
    }
}
