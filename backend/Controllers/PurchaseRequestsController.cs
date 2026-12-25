using backend.Dtos;
using backend.Models;
using backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

[ApiController]
[Authorize]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[Route("api/purchase-requests")]
public sealed class PurchaseRequestsController : ControllerBase
{
    private readonly ITicketService _ticketService;

    public PurchaseRequestsController(ITicketService ticketService)
    {
        _ticketService = ticketService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<PurchaseRequestResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var actor = CurrentActor;
        return Ok(await _ticketService.GetAllAsync(actor, cancellationToken));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(PurchaseRequestResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var actor = CurrentActor;
        return ToActionResult(await _ticketService.GetByIdAsync(id, actor, cancellationToken));
    }

    [HttpPost]
    [Authorize(Roles = UserRoles.SupplyEmployee)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(PurchaseRequestResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] CreatePurchaseRequestRequest request, CancellationToken cancellationToken)
    {
        var actor = CurrentActor;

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
    [Authorize(Roles = UserRoles.SupplyEmployee + "," + UserRoles.SupplyManager)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(PurchaseRequestResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Assign(int id, [FromBody] PatchAssigneeRequest request, CancellationToken cancellationToken)
    {
        var actor = CurrentActor;
        return ToActionResult(await _ticketService.AssignAsync(id, request.AssigneeUserId!.Value, actor, cancellationToken));
    }

    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = UserRoles.PurchasingSpecialist)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(PurchaseRequestResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ChangeStatus(int id, [FromBody] PatchStatusRequest request, CancellationToken cancellationToken)
    {
        var actor = CurrentActor;
        return ToActionResult(await _ticketService.ChangeStatusAsync(id, request.Status!, actor, cancellationToken));
    }

    private User CurrentActor => (User)HttpContext.Items["CurrentUser"]!;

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
            TicketOperationError.Forbidden => StatusCodes.Status403Forbidden,
            TicketOperationError.Conflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status500InternalServerError,
        };

        var title = result.Error switch
        {
            TicketOperationError.NotFound => "Заявка не найдена",
            TicketOperationError.Forbidden => "Недостаточно прав",
            TicketOperationError.Conflict => "Операция недоступна в текущем состоянии",
            _ => "Не удалось обработать запрос",
        };

        return Problem(statusCode: statusCode, title: title, detail: result.Message);
    }
}
