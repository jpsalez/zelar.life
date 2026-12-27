using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Zelar.Api.Common;

/// <summary>O corpo de uma notificação, que só o navegador inscrito abre (RFC 8291, aes128gcm).</summary>
public static class WebPushEncryption
{
    private const int PublicKeyLength = 65;
    private const int RecordSize = 4096;
    private const byte LastRecord = 2;

    /// <param name="ephemeral">Um par novo por mensagem.</param>
    /// <param name="salt">16 bytes sorteados por mensagem.</param>
    public static byte[] Encrypt(
        byte[] plaintext, byte[] browserKey, byte[] authSecret, ECDiffieHellman ephemeral, byte[] salt)
    {
        var senderKey = PublicKey(ephemeral);
        using var browser = ECDiffieHellman.Create(Point(browserKey));
        var shared = ephemeral.DeriveRawSecretAgreement(browser.PublicKey);
        var keyMaterial = Derive(shared, authSecret, [.. "WebPush: info\0"u8, .. browserKey, .. senderKey], 32);
        var key = Derive(keyMaterial, salt, [.. "Content-Encoding: aes128gcm\0"u8], 16);
        var nonce = Derive(keyMaterial, salt, [.. "Content-Encoding: nonce\0"u8], 12);

        byte[] padded = [.. plaintext, LastRecord];
        var cipher = new byte[padded.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(key, tag.Length);
        aes.Encrypt(nonce, padded, cipher, tag);

        var recordSize = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(recordSize, RecordSize);
        return [.. salt, .. recordSize, PublicKeyLength, .. senderKey, .. cipher, .. tag];
    }

    /// <summary>Um ponto não comprimido da P-256: 0x04, X e Y.</summary>
    public static ECParameters Point(byte[] publicKey, byte[]? privateKey = null) =>
        publicKey is [4, ..] && publicKey.Length == PublicKeyLength
            ? new()
            {
                Curve = ECCurve.NamedCurves.nistP256,
                Q = new() { X = publicKey[1..33], Y = publicKey[33..] },
                D = privateKey,
            }
            : throw new CryptographicException("Chave pública inválida.");

    public static byte[] PublicKey(ECDiffieHellman pair)
    {
        var point = pair.ExportParameters(includePrivateParameters: false).Q;
        return [4, .. point.X!, .. point.Y!];
    }

    private static byte[] Derive(byte[] input, byte[] salt, byte[] info, int length) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, input, length, salt, info);
}
