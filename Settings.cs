using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PrTray;

// The user's setup - saved as JSON in %APPDATA%\PrTray\settings.json.
public sealed class Settings
{
    public const string DefaultQuery = "is:open is:pr review-requested:@me archived:false";

    public string View { get; set; } = DefaultQuery;

    public int PollMinutes { get; set; } = 2;

    public int LowThreshold { get; set; } = 0;
    public int HighThreshold { get; set; } = 10;

    public string LowColor { get; set; } = "#2EA043";
    public string MiddleColor { get; set; } = "#D29922";
    public string HighColor { get; set; } = "#CF222E";

    public bool ShowCount { get; set; } = false;

    // Encrypted Github Token
    public string? EncryptedToken { get; set; }

    [JsonIgnore]
    public string? Token
    {
        get => Decrypt(EncryptedToken);
        set => EncryptedToken = string.IsNullOrWhiteSpace(value) ? null : Encrypt(value.Trim());
    }

    public Settings Clone() => (Settings)MemberwiseClone();

    private static readonly string SettingsDirectory =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PrTray");

    private static readonly string SettingsFile = Path.Combine(SettingsDirectory, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static Settings Load()
    {
        try
        {
            if (File.Exists(SettingsFile))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsFile)) ?? new Settings();
        }
        catch
        {
            // Corrupt or unreadable file: fall back to defaults rather than failing to start
        }
        return new Settings();
    }

    public void Save()
    {
        Directory.CreateDirectory(SettingsDirectory);
        File.WriteAllText(SettingsFile, JsonSerializer.Serialize(this, JsonOptions));
    }

    // Encrypt the Github Token
    private static string Encrypt(string plaintext)
    {
        byte[] encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(plaintext), null, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(encrypted);
    }

    // Decrypt the Github Token
    private static string? Decrypt(string? base64)
    {
        if (string.IsNullOrEmpty(base64))
            return null;
        try
        {
            byte[] decrypted = ProtectedData.Unprotect(Convert.FromBase64String(base64), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(decrypted);
        }
        catch
        {
            return null;
        }
    }
}
