namespace WardlineAI.Maui.Services;

public sealed class ApiOptions
{
    // 10.0.2.2 is the host machine as seen from the Android emulator; the iOS
    // simulator shares the host's loopback. Replace with the deployed API for a
    // real build.
    public static Uri DefaultBaseAddress => DeviceInfo.Platform == DevicePlatform.Android
        ? new Uri("http://10.0.2.2:8080")
        : new Uri("http://localhost:8080");

    public Uri BaseAddress { get; set; } = DefaultBaseAddress;
}
