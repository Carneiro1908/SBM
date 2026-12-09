// Settings/JwtSettings.cs - Shared BPR API settings for validating Auth API tokens

namespace SBM.BprApi.Settings;

public class JwtSettings
{
    public string SecretKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
}
