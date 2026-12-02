using System.Reflection;

namespace PesticideWeatherApp.App;

/// <summary>The version this build was stamped with, the same whether installed as a package or run unpackaged.</summary>
public static class AppVersion
{
    public static string Display { get; } = Read();

    private static string Read()
    {
        var informational = typeof(AppVersion).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrWhiteSpace(informational))
        {
            return typeof(AppVersion).Assembly.GetName().Version?.ToString(3) ?? "unknown";
        }

        // The build appends "+<commit>" to the version; that is not part of the version users see.
        var plus = informational.IndexOf('+');
        return plus < 0 ? informational : informational[..plus];
    }
}
