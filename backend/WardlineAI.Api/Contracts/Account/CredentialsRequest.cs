namespace WardlineAI.Api.Contracts.Account;

// The body of both POST /account/claim and POST /auth/login. One shape, because
// the two take the same two fields and nothing is gained by having two.
//
// Note what is deliberately missing: Equals, GetHashCode and a member-printing
// ToString. Every other contract in this project has them, and here they would
// be a way for a password to reach a log, an error message or a test failure.
// ToString is overridden to say nothing instead of being left to print the
// object's own fields.
public sealed class CredentialsRequest
{
    public string? Username { get; init; }

    public string? Password { get; init; }

    public CredentialsRequest(string? username, string? password)
    {
        Username = username;
        Password = password;
    }

    public override string ToString() => "CredentialsRequest { Username = <redacted>, Password = <redacted> }";
}
