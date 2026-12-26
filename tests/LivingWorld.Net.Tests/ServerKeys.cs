using System.Security.Cryptography;
using LivingWorld.Net;

public class ServerKeys
{
    [Fact]
    public void AKeyComesOutOfItsFileAsItWentIn()
    {
        for (int i = 0; i < 50; i++)
        {
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256); using var back = ECDsa.Create(); back.ImportParameters(Sealed.ReadKey(key.ExportPkcs8PrivateKey()));
            Assert.Equal(key.ExportECPrivateKey(), back.ExportECPrivateKey()); Assert.True(key.VerifyHash(new byte[32], back.SignHash(new byte[32])));
        }
    }
    [Fact]
    public void AnotherKindOfKeyOrABrokenFileIsRefused()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP384); using var rsa = RSA.Create(2048); using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256); byte[] whole = key.ExportPkcs8PrivateKey();
        foreach (var file in new[] { other.ExportPkcs8PrivateKey(), rsa.ExportPkcs8PrivateKey(), whole[..40], Array.Empty<byte>() }) Assert.ThrowsAny<CryptographicException>(() => Sealed.ReadKey(file));
    }
}
