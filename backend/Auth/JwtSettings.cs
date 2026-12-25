namespace backend.Auth;

public sealed class JwtSettings
{
    public string Issuer { get; init; } = "zakypki-api";
    public string Audience { get; init; } = "zakypki-web";
    public string SigningKey { get; init; } = "";
    public int ExpirationMinutes { get; init; } = 30;
}
