using System.IO;
using DotNetEnv;

namespace MailReader.Configuration;

/// <summary>
/// Strongly typed application settings, loaded once at startup from a <c>.env</c> file
/// next to the executable, with process environment variables as a fallback.
/// </summary>
public sealed class AppSettings
{
    private const string FunctionBaseUrlKey = "FUNCTION_BASE_URL";

    private AppSettings(Uri functionBaseUrl)
    {
        FunctionBaseUrl = functionBaseUrl;
    }

    /// <summary>Base URL of the Azure Function app, always ending in a trailing slash (e.g. https://app.azurewebsites.net/api/).</summary>
    public Uri FunctionBaseUrl { get; }

    public static AppSettings Load()
    {
        var envFile = Path.Combine(AppContext.BaseDirectory, ".env");
        if (File.Exists(envFile))
        {
            Env.Load(envFile);
        }

        var rawUrl = Environment.GetEnvironmentVariable(FunctionBaseUrlKey);
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            throw new InvalidOperationException(
                $"{FunctionBaseUrlKey} is not configured. Copy .env.sample to .env and set it, or define it as an environment variable.");
        }

        if (!Uri.TryCreate(rawUrl.TrimEnd('/') + "/", UriKind.Absolute, out var url)
            || (url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp))
        {
            throw new InvalidOperationException($"{FunctionBaseUrlKey} must be an absolute http(s) URL. Got: '{rawUrl}'.");
        }

        return new AppSettings(url);
    }
}
