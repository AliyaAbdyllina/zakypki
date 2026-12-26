using backend;
using backend.Auth;
using backend.Models;
using System.Text;
using backend.Data;
using backend.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var initializeDemoUsers = args.Contains("--init-demo-users", StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(x => x != "--init-demo-users").ToArray());

// Add services to the container.

builder.Services.AddControllers();
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var hasJsonPathError = context.ModelState.Keys.Any(key => key.StartsWith("$.", StringComparison.Ordinal));
        var errors = context.ModelState
            .Where(entry => entry.Value?.Errors.Count > 0
                && !(hasJsonPathError && entry.Key == "request"))
            .ToDictionary(
                entry =>
                {
                    var field = entry.Key;
                    if (field.StartsWith("$.", StringComparison.Ordinal)) field = field[2..];
                    if (field.StartsWith("request.", StringComparison.OrdinalIgnoreCase)) field = field[8..];
                    return field.Length == 0 || field == "request"
                        ? "body"
                        : char.ToLowerInvariant(field[0]) + field[1..];
                },
                entry => entry.Value!.Errors
                    .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                        ? "Значение не прошло проверку."
                        : error.ErrorMessage)
                    .ToArray());

        var problem = new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Проверьте поля",
            Type = "about:blank",
        };

        var result = new BadRequestObjectResult(problem);
        result.ContentTypes.Add("application/problem+json");
        return result;
    };
});
var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Настройте ConnectionStrings:Default через user-secrets или переменные окружения.");
builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddScoped<ITicketService, TicketService>();
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();
if (Encoding.UTF8.GetByteCount(jwt.SigningKey) < 32 || jwt.ExpirationMinutes is < 1 or > 120
    || string.IsNullOrWhiteSpace(jwt.Issuer) || string.IsNullOrWhiteSpace(jwt.Audience))
    throw new InvalidOperationException("Настройте Jwt:SigningKey (не менее 32 байт) локально; проверьте настройки JWT.");
builder.Services.AddSingleton(jwt);
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
        ValidateIssuer = true, ValidIssuer = jwt.Issuer,
        ValidateAudience = true, ValidAudience = jwt.Audience,
        ValidateLifetime = true, RequireExpirationTime = true, RequireSignedTokens = true,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256], ClockSkew = TimeSpan.Zero,
        NameClaimType = "sub", RoleClaimType = "role",
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var subject = context.Principal?.FindFirst("sub")?.Value;
            var role = context.Principal?.FindFirst("role")?.Value;
            if (!int.TryParse(subject, out var id) || id <= 0) { context.Fail("Invalid subject"); return; }
            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var actor = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, context.HttpContext.RequestAborted);
            if (actor is null || actor.Role != role) { context.Fail("User is unavailable"); return; }
            context.HttpContext.Items["CurrentUser"] = actor;
        },
        OnChallenge = async context =>
        {
            context.HandleResponse();
            context.Response.StatusCode = 401;
            context.Response.Headers.WWWAuthenticate = "Bearer";
            await context.Response.WriteAsJsonAsync(new ProblemDetails
                { Status = 401, Title = "Требуется вход", Type = "about:blank" }, options: null, contentType: "application/problem+json");
        },
        OnForbidden = context => context.Response.WriteAsJsonAsync(new ProblemDetails
            { Status = 403, Title = "Недостаточно прав", Type = "about:blank" }, options: null, contentType: "application/problem+json"),
    };
});
builder.Services.AddAuthorization();
builder.Services.AddCors(options => options.AddPolicy("Frontend", policy => policy
    .WithOrigins("http://localhost:5173")
    .WithMethods("GET", "POST", "PATCH")
    .WithHeaders("Authorization", "Content-Type")
    .WithExposedHeaders("Location")));
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

if (initializeDemoUsers)
{
    await DemoUsersInitializer.InitializeAsync(app.Services, app.Configuration);
    return;
}

// Configure the HTTP request pipeline.
app.UseMiddleware<ApiExceptionHandlerMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "zakypki API");
    });
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapGet("/health", () => Results.Text("ok"));

app.MapGet("/info", () => Results.Ok(new
{
    name = "zakypki",
    environment = app.Environment.EnvironmentName,
    lab = "ЛР12",
}));

app.Run();
