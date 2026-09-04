using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Contracts.Profile;

// Mode is bound as a string rather than as UserMode so an unrecognised value
// reaches the controller and fails validation with a message naming the
// allowed values, instead of being rejected by the JSON deserialiser with
// whatever wording it happens to use.
public sealed class UpdateModeRequest
{
    [Required(AllowEmptyStrings = false, ErrorMessage = "Mode is required.")]
    public string? Mode { get; set; }
}
