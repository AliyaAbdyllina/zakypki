using backend.Data;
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
    public IActionResult GetAll()
    {
        if (!TryGetActor(out var actor, out var error)) return error;
        return Ok(_ticketService.GetAll(actor));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(PurchaseRequestResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public IActionResult GetById(int id)
    {
        if (!TryGetActor(out var actor, out var error)) return error;
        return ToActionResult(_ticketService.GetById(id, actor));
    }

    [HttpPost]
    [ProducesResponseType(typeof(PurchaseRequestResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public IActionResult Create([FromBody] CreatePurchaseRequestRequest request)
    {
        if (!TryGetActor(out var actor, out var error)) return error;

        HttpContext.Items["materialId"] = request.MaterialId;
        var result = _ticketService.Create(request, actor);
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
    public IActionResult Assign(int id, [FromBody] PatchAssigneeRequest request)
    {
        if (!TryGetActor(out var actor, out var error)) return error;
        return ToActionResult(_ticketService.Assign(id, request.AssigneeUserId!.Value, actor));
    }

    [HttpPatch("{id:int}/status")]
    [ProducesResponseType(typeof(PurchaseRequestResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public IActionResult ChangeStatus(int id, [FromBody] PatchStatusRequest request)
    {
        if (!TryGetActor(out var actor, out var error)) return error;
        return ToActionResult(_ticketService.ChangeStatus(id, request.Status!, actor));
    }

    private bool TryGetActor(out User actor, out IActionResult error)
    {
        actor = null!;
        error = null!;

        var rawUserId = Request.Headers[UserIdHeader].ToString();
        if (!int.TryParse(rawUserId, out var userId)
            || userId <= 0
            || !InMemoryReferenceData.TryGetUser(userId, out actor))
        {
            error = Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Проверьте X-User-Id",
                detail: "Передайте существующий положительный ID локального тестового пользователя.");
            return false;
        }

        return true;
    }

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
