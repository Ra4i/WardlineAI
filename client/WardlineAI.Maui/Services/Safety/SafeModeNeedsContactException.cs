namespace WardlineAI.Maui.Services.Safety;

// The server refused to turn Safe Mode on (or to leave it on) with nobody to tell.
public sealed class SafeModeNeedsContactException()
    : Exception("Safe Mode needs at least one designated trusted contact.");
