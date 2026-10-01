using System.Reflection;

namespace WardlineAI.Maui.Services;

public sealed class ApiOptions
{
    private const string BaseAddressKey = "WardlineApiBaseUrl";

    public static Uri DefaultBaseAddress { get; } = new(ConfiguredBaseAddress());

    public Uri BaseAddress { get; set; } = DefaultBaseAddress;

    private static string ConfiguredBaseAddress() =>
        typeof(ApiOptions).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == BaseAddressKey)
            ?.Value is { Length: > 0 } address
            ? address
            : throw new InvalidOperationException(
                $"The app was built without {BaseAddressKey}. Set it in "
                + "WardlineAI.Maui.csproj, or pass -p:WardlineApiBaseUrl=... to the build.");
}
