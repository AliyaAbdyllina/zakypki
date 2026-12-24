using backend;
using backend.Data;
using backend.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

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
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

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

app.UseAuthorization();

app.MapControllers();

app.MapGet("/health", () => Results.Text("ok"));

app.MapGet("/info", () => Results.Ok(new
{
    name = "zakypki",
    environment = app.Environment.EnvironmentName,
    lab = "ЛР10",
}));

app.Run();
