using System.IO;
using System.Text.Json;

namespace ACBookSync.Client.Desktop.Config;

/// <summary>
/// Configurazione locale del client: solo URL del server e admin token. Persistita in chiaro
/// in un file JSON in %AppData%\ACBookSync\, stesso trust model del token salvato dalle
/// estensioni browser (nessuna cifratura aggiuntiva) — coerente per un tool self-hosted a uso
/// personale.
/// </summary>
public class ClientSettings
{
    public string ServerUrl { get; set; } = "";

    public string AdminToken { get; set; } = "";

    /// <summary>"en"/"it" dopo una scelta esplicita dell'utente; null/vuoto finché non sceglie mai,
    /// nel qual caso la cultura viene ri-rilevata dalla regione di Windows a ogni avvio (vedi
    /// <see cref="LanguageResolver"/>).</summary>
    public string? Language { get; set; }

    private static string SettingsPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ACBookSync", "client-settings.json");

    public static ClientSettings Load()
    {
        try
        {
            var json = File.ReadAllText(SettingsPath);
            return JsonSerializer.Deserialize<ClientSettings>(json) ?? new ClientSettings();
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return new ClientSettings();
        }
    }

    public void Save()
    {
        var dir = Path.GetDirectoryName(SettingsPath)!;
        Directory.CreateDirectory(dir);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this));
    }
}
