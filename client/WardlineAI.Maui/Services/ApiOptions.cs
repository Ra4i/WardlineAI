using System.Reflection;

namespace WardlineAI.Maui.Services;

// Where the app looks for the API.
//
// The address itself is NOT written here. It lives in the WardlineApiBaseUrl
// property in WardlineAI.Maui.csproj and is carried into the assembly at build
// time, so there is one place to change it and it can be overridden per build
// without editing a tracked file:
//
//   dotnet build -p:WardlineApiBaseUrl=http://192.168.0.42:5242
//
// This is a build-time value, not a runtime one: it is compiled in, so changing
// it means rebuilding and redeploying. That is the honest limit of this
// approach, and it is why a bundled appsettings.json would buy nothing — an
// asset inside the app package is baked in at exactly the same moment.
public sealed class ApiOptions
{
    private const string BaseAddressKey = "WardlineApiBaseUrl";

    public static Uri DefaultBaseAddress { get; } = new(ConfiguredBaseAddress());

    public Uri BaseAddress { get; set; } = DefaultBaseAddress;

    // Throws rather than falling back to a built-in address.
    //
    // A fallback would be a second copy of the one thing this class exists not
    // to duplicate, and the failure it papers over is the dangerous one: an app
    // that silently talks to the wrong host looks like a network bug for as long
    // as it takes someone to think of checking. The csproj always defines the
    // property, so the only realistic way to get here is the linker stripping
    // the attribute from a trimmed Release build — which is worth finding out
    // about at startup rather than in the field.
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
