using InvoicePdfParser.Api.Configuration;
using Microsoft.Extensions.Configuration;

namespace InvoicePdfParser.Tests;

/// <summary>The API's own configuration for tests that talk to real services: appsettings.json, then user secrets, then environment variables.</summary>
public static class TestConfiguration
{
    public static AiOptions LoadAiOptions() =>
        Load().GetSection(AiOptions.Section).Get<AiOptions>() ?? new();

    public static IConfiguration Load()
    {
        var apiDir = Path.Combine(Samples.RepoRoot, "src", "InvoicePdfParser.Api");
        return new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(apiDir, "appsettings.json"))
            .AddUserSecrets(typeof(AiOptions).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build();
    }
}
