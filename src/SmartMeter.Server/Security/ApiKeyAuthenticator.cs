using System.Collections.ObjectModel;

namespace SmartMeter.Server.Security;

public sealed class ApiKeyAuthenticator
{
    private readonly IReadOnlyDictionary<string, MeterCredential> _meters;
    private readonly ApiKeyHasher _hasher;

    public ApiKeyAuthenticator(ApiKeyHasher hasher, IEnumerable<MeterCredential> meters)
    {
        ArgumentNullException.ThrowIfNull(meters);
        
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

        var meterDict = meters.ToDictionary(
            m => m.MeterId,
            m => m,
            StringComparer.Ordinal);
        _meters = meterDict;
        
    }

    public bool Authenticate(string? meterId, string? presentedKey)
    {
        // Check for null
        if (string.IsNullOrWhiteSpace(meterId) || string.IsNullOrWhiteSpace(presentedKey))
        {
            return false;
        }
        
        return _meters.TryGetValue(meterId, out var credential) && _hasher.Verify(presentedKey, credential.Salt, credential.KeyHash);
    }

}