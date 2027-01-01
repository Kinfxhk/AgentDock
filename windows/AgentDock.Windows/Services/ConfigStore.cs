using System;
using System.IO;
using System.Text.Json;
using AgentDock.Windows.Models;

namespace AgentDock.Windows.Services;

public enum ConfigLoadStatus
{
    Missing,
    Loaded,
    Corrupt
}

public sealed record ConfigLoadResult(ConfigLoadStatus Status, AgentDockConfig? Config, string? ErrorMessage);

public sealed class ConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public string ConfigDirectory { get; }
    public string ConfigPath { get; }

    public ConfigStore()
    {
        string? overrideDir = Environment.GetEnvironmentVariable("AGENTDOCK_CONFIG_DIR");
        if (!string.IsNullOrWhiteSpace(overrideDir))
        {
            ConfigDirectory = Path.GetFullPath(overrideDir.Trim());
        }
        else
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            ConfigDirectory = Path.Combine(localAppData, "AgentDock");
        }

        ConfigPath = Path.Combine(ConfigDirectory, "config.json");
    }

    public ConfigLoadResult LoadDetailed()
    {
        if (!File.Exists(ConfigPath))
        {
            return new ConfigLoadResult(ConfigLoadStatus.Missing, null, null);
        }

        try
        {
            string json = File.ReadAllText(ConfigPath);
            AgentDockConfig? parsed = JsonSerializer.Deserialize<AgentDockConfig>(json, JsonOptions);
            if (parsed is null)
            {
                return new ConfigLoadResult(ConfigLoadStatus.Corrupt, null, "Empty config document");
            }
            return new ConfigLoadResult(ConfigLoadStatus.Loaded, parsed, null);
        }
        catch (Exception ex)
        {
            return new ConfigLoadResult(ConfigLoadStatus.Corrupt, null, ex.Message);
        }
    }

    public void Save(AgentDockConfig config)
    {
        try
        {
            Directory.CreateDirectory(ConfigDirectory);
            string json = JsonSerializer.Serialize(config, JsonOptions);
            string tempPath = ConfigPath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, ConfigPath, overwrite: true);
        }
        catch
        {
            // Keep running calmly if disk write transiently fails
        }
    }
}
