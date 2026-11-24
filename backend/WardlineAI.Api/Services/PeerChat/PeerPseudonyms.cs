using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.PeerChat;

// "Родител K7M4": the same person always gets the same one, and nobody can work
// back from it to an id. It is an HMAC of the user id under a key derived from
// the server's encryption key (with a label of its own, so the encryption key
// itself is never used directly as an HMAC key), cut to four characters of an
// alphabet with nothing easily misread (no 0/O, 1/I/L).
//
// 31 characters in four places is 923,521 names. Two people can still share
// one (about 0.5% likely among 100 parents, about 42% among 1000), which is
// accepted: the name tells voices apart in a conversation, it does not
// identify anyone.
public sealed class PeerPseudonyms
{
    public const string Prefix = "Родител";

    // A-Z without I, L, O; 2-9. 31 characters.
    public const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public const int CodeLength = 4;

    private readonly byte[] _key;

    public PeerPseudonyms(IOptions<EncryptionOptions> options)
    {
        var root = Convert.FromBase64String(options.Value.Key);

        _key = HMACSHA256.HashData(root, Encoding.UTF8.GetBytes("wardlineai:peer-chat:pseudonym:v1"));
    }

    public string For(Guid userId)
    {
        var hash = HMACSHA256.HashData(_key, userId.ToByteArray());

        // 64 bits reduced to 31^4 values: the bias is about 1 in 10^13.
        var value = BitConverter.ToUInt64(hash, 0) % (ulong)Math.Pow(Alphabet.Length, CodeLength);
        var code = new char[CodeLength];

        for (var index = CodeLength - 1; index >= 0; index--)
        {
            code[index] = Alphabet[(int)(value % (ulong)Alphabet.Length)];
            value /= (ulong)Alphabet.Length;
        }

        return $"{Prefix} {new string(code)}";
    }
}
