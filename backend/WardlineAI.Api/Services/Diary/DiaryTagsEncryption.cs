using WardlineAI.Api.Entities;
using WardlineAI.Api.Services.Encryption;

namespace WardlineAI.Api.Services.Diary;

// A diary entry's tags are stored as an encrypted JSON document. Callers pass
// the IEncryptionService explicitly, as TrustedContactsController does.
public static class DiaryTagsEncryption
{
    public static byte[] Encrypt(IEncryptionService encryption, DiaryTags tags) =>
        encryption.Encrypt(tags.ToJson());

    // Null (never written) reads as no tags. A damaged value throws the
    // encryption service's DecryptionException; neither the tags nor the key
    // appear in its message.
    public static DiaryTags Decrypt(IEncryptionService encryption, byte[]? ciphertext) =>
        ciphertext is null ? DiaryTags.Empty : DiaryTags.FromJson(encryption.Decrypt(ciphertext));
}
