using System.Security.Cryptography;
using System.Text;

namespace SmartMeter.Server.Security;

public sealed class ApiKeyHasher
{
    public static string CreateSalt()
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        return Convert.ToBase64String(salt);
    }

    public string Hash(string key, string saltAsBase64)
    {
        var salt = Convert.FromBase64String(saltAsBase64);
       var hashedKey = Rfc2898DeriveBytes.Pbkdf2(key, salt, 100000, HashAlgorithmName.SHA256, 32);
       return Convert.ToBase64String(hashedKey);
    }
    

    public bool Verify(string key, string salt, string hashedKey )
    {
        var actualHashedKey = Convert.FromBase64String(Hash(key, salt));
        var expected = Convert.FromBase64String(hashedKey);
        var equivalent = CryptographicOperations.FixedTimeEquals(actualHashedKey, expected);
        return equivalent;
        
    }
    
}