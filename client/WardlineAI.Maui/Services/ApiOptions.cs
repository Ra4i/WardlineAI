namespace WardlineAI.Maui.Services;

public sealed class ApiOptions
{
    // The dev machine's address on the LAN, which a physical phone can reach.
    // One address for every platform: unlike 10.0.2.2 (the emulator's alias for
    // the host) or localhost, this works from a real device too.
    //
    // Plain HTTP for local dev only — AndroidManifest.xml opts into cleartext
    // traffic to match. Both must change together when this points at a
    // deployed API over HTTPS.
    public static Uri DefaultBaseAddress => new("http://192.168.0.2:5242");

    public Uri BaseAddress { get; set; } = DefaultBaseAddress;
}
