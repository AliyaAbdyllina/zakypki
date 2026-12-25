using System.ComponentModel.DataAnnotations;
using backend.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

public sealed class LoginRequest
{
    [Required, MaxLength(256)] public string Login { get; init; } = "";
    [Required, MaxLength(128)] public string Password { get; init; } = "";
}

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService auth) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await auth.LoginAsync(request.Login, request.Password, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return result is null
            ? Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Неверный логин или пароль")
            : Ok(result);
    }
}
