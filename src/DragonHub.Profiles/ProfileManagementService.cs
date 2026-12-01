using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DragonHub.Core.Interfaces;
using DragonHub.Core.Models;
using RedDragon.Core.Models;

namespace DragonHub.Profiles
{
    public sealed class ProfileManagementService : IProfileManagementService
    {
        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
            Converters = { new JsonStringEnumConverter() }
        };

        public string BaseDirectory { get; }
        public string ProfilesDirectory { get; }
        public string PresetsDirectory { get; }
        public string SettingsPath { get; }
        public string MouseConfigPath { get; }

        public ProfileManagementService(string? baseDirectory = null)
        {
            BaseDirectory = baseDirectory ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DragonHub");
            ProfilesDirectory = Path.Combine(BaseDirectory, "Profiles");
            PresetsDirectory = Path.Combine(BaseDirectory, "Presets");
            SettingsPath = Path.Combine(BaseDirectory, "settings.json");
            MouseConfigPath = Path.Combine(BaseDirectory, "evofox-blaze.json");

            Directory.CreateDirectory(BaseDirectory);
            Directory.CreateDirectory(ProfilesDirectory);
            Directory.CreateDirectory(PresetsDirectory);
        }

        public DragonHubSettings LoadSettings()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return new DragonHubSettings();
                var json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<DragonHubSettings>(json, JsonOpts) ?? new DragonHubSettings();
            }
            catch
            {
                return new DragonHubSettings();
            }
        }

        public void SaveSettings(DragonHubSettings settings)
        {
            AtomicWrite(SettingsPath, JsonSerializer.Serialize(settings, JsonOpts));
        }

        public EvoFoxConfiguration LoadMouseConfig()
        {
            try
            {
                if (!File.Exists(MouseConfigPath)) return new EvoFoxConfiguration();
                var json = File.ReadAllText(MouseConfigPath);
                return JsonSerializer.Deserialize<EvoFoxConfiguration>(json, JsonOpts) ?? new EvoFoxConfiguration();
            }
            catch
            {
                return new EvoFoxConfiguration();
            }
        }

        public void SaveMouseConfig(EvoFoxConfiguration config)
        {
            AtomicWrite(MouseConfigPath, JsonSerializer.Serialize(config, JsonOpts));
        }

        public List<CustomPresetData> LoadCustomPresets()
        {
            var list = new List<CustomPresetData>();
            foreach (var file in Directory.GetFiles(PresetsDirectory, "*.json"))
            {
                try
                {
                    var item = JsonSerializer.Deserialize<CustomPresetData>(File.ReadAllText(file), JsonOpts);
                    if (item != null && !string.IsNullOrWhiteSpace(item.Id))
                        list.Add(item);
                }
                catch { /* skip corrupt preset */ }
            }
            list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return list;
        }

        public void SaveCustomPreset(CustomPresetData preset)
        {
            preset.ModifiedUtc = DateTime.UtcNow;
            var path = Path.Combine(PresetsDirectory, $"{SanitizeFileName(preset.Id)}.json");
            AtomicWrite(path, JsonSerializer.Serialize(preset, JsonOpts));
        }

        public void DeleteCustomPreset(string id)
        {
            var path = Path.Combine(PresetsDirectory, $"{SanitizeFileName(id)}.json");
            if (File.Exists(path)) File.Delete(path);
        }

        public IReadOnlyList<CombinedProfileData> LoadProfiles()
        {
            var list = new List<CombinedProfileData>();
            foreach (var file in Directory.GetFiles(ProfilesDirectory, "*.json"))
            {
                try
                {
                    var item = JsonSerializer.Deserialize<CombinedProfileData>(File.ReadAllText(file), JsonOpts);
                    if (item != null && !string.IsNullOrWhiteSpace(item.Id))
                        list.Add(item);
                }
                catch { /* skip corrupt profile */ }
            }
            list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return list;
        }

        public void SaveProfile(CombinedProfileData profile)
        {
            profile.ModifiedUtc = DateTime.UtcNow;
            var path = Path.Combine(ProfilesDirectory, $"{SanitizeFileName(profile.Id)}.json");
            AtomicWrite(path, JsonSerializer.Serialize(profile, JsonOpts));
        }

        public void DeleteProfile(string profileId)
        {
            var path = Path.Combine(ProfilesDirectory, $"{SanitizeFileName(profileId)}.json");
            if (File.Exists(path)) File.Delete(path);
        }

        public CombinedProfileData DuplicateProfile(CombinedProfileData source, string newName)
        {
            var json = JsonSerializer.Serialize(source, JsonOpts);
            var copy = JsonSerializer.Deserialize<CombinedProfileData>(json, JsonOpts) ?? new CombinedProfileData();
            copy.Id = Guid.NewGuid().ToString("N");
            copy.Name = string.IsNullOrWhiteSpace(newName) ? $"{source.Name} (Copy)" : newName.Trim();
            copy.CreatedUtc = DateTime.UtcNow;
            copy.ModifiedUtc = DateTime.UtcNow;
            SaveProfile(copy);
            return copy;
        }

        public void ExportProfile(CombinedProfileData profile, string filePath)
        {
            AtomicWrite(filePath, JsonSerializer.Serialize(profile, JsonOpts));
        }

        public CombinedProfileData? ImportProfile(string filePath)
        {
            var json = File.ReadAllText(filePath);
            var item = JsonSerializer.Deserialize<CombinedProfileData>(json, JsonOpts);
            if (item == null || string.IsNullOrWhiteSpace(item.Name)) return null;
            item.Id = Guid.NewGuid().ToString("N");
            item.CreatedUtc = DateTime.UtcNow;
            item.ModifiedUtc = DateTime.UtcNow;
            SaveProfile(item);
            return item;
        }

        public void ResetAllPreferences()
        {
            if (File.Exists(SettingsPath)) File.Delete(SettingsPath);
            if (File.Exists(MouseConfigPath)) File.Delete(MouseConfigPath);
        }

        private static void AtomicWrite(string targetPath, string content)
        {
            var dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var tmp = targetPath + ".tmp";
            File.WriteAllText(tmp, content);
            File.Move(tmp, targetPath, overwrite: true);
        }

        private static string SanitizeFileName(string name)
        {
            foreach (var c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name;
        }
    }
}
