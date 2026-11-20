using System.Globalization;
using SmartMeter.Server.Security;

namespace SmartMeter.Integration.Tests.Support;

// The twelve meters the test server knows about, MTR-0001 to MTR-0012.
// Each one's key is "test-key-" plus its number, e.g. MTR-0003 uses "test-key-0003".
public static class TestMeters
{
    public const int Count = 12;

    public static string IdFor(int number)
    {
        return "MTR-" + number.ToString("0000", CultureInfo.InvariantCulture);
    }

    public static string KeyFor(string meterId)
    {
        string number = meterId.Substring(meterId.Length - 4);
        return "test-key-" + number;
    }

    public static List<string> AllIds()
    {
        List<string> ids = new List<string>();
        for (int number = 1; number <= Count; number++)
        {
            ids.Add(IdFor(number));
        }

        return ids;
    }

    // The server only stores a salted hash of each key, never the key itself.
    public static MeterCredential[] Credentials()
    {
        ApiKeyHasher hasher = new ApiKeyHasher();
        List<MeterCredential> credentials = new List<MeterCredential>();

        foreach (string meterId in AllIds())
        {
            string salt = ApiKeyHasher.CreateSalt();
            credentials.Add(new MeterCredential
            {
                MeterId = meterId,
                Salt = salt,
                KeyHash = hasher.Hash(KeyFor(meterId), salt),
            });
        }

        return credentials.ToArray();
    }
}
