using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Contracts.Profile;

public sealed class UpdateModeRequest
{
    [Required(AllowEmptyStrings = false, ErrorMessage = "Mode is required.")]
    public string? Mode { get; set; }
}
