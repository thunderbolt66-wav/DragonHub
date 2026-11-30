using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using RedDragon.Core.Models;

namespace RedDragon.Core.Services
{
    public sealed class StorageService
    {
        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
            Converters = { new JsonStringEnumConverter() }
        };

        public string BaseDirectory { get; }
        public string PresetsDirectory { get; }
        public string ProfilesDirectory { get; }
        public string SettingsPath { get; }

        public StorageService(string? baseDirectory = null)
        {
            BaseDirectory = baseDirectory ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RedDragonCommandCenter");
            PresetsDirectory = Path.Combine(BaseDirectory, "Presets");
            ProfilesDirectory = Path.Combine(BaseDirectory, "Profiles");
            SettingsPath = Path.Combine(BaseDirectory, "settings.json");

            Directory.CreateDirectory(BaseDirectory);
            Directory.CreateDirectory(PresetsDirectory);
            Directory.CreateDirectory(ProfilesDirectory);
        }

        public AppSettings LoadSettings()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return new AppSettings();
                var json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<AppSettings>(json, JsonOpts) ?? new AppSettings();
            }
            catch
            {
                return new AppSettings();
            }
        }

        public void SaveSettings(AppSettings settings)
        {
            var json = JsonSerializer.Serialize(settings, JsonOpts);
            AtomicWrite(SettingsPath, json);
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
                catch { /* skip corrupt preset file */ }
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

        public CustomPresetData? ImportPresetFromFile(string filePath)
        {
            var json = File.ReadAllText(filePath);
            var item = JsonSerializer.Deserialize<CustomPresetData>(json, JsonOpts);
            if (item == null || string.IsNullOrWhiteSpace(item.Name)) return null;
            item.Id = Guid.NewGuid().ToString("N");
            item.CreatedUtc = DateTime.UtcNow;
            item.ModifiedUtc = DateTime.UtcNow;
            SaveCustomPreset(item);
            return item;
        }

        public void ExportPresetToFile(CustomPresetData preset, string filePath)
        {
            AtomicWrite(filePath, JsonSerializer.Serialize(preset, JsonOpts));
        }

        public List<UserProfileData> LoadProfiles()
        {
            var list = new List<UserProfileData>();
            foreach (var file in Directory.GetFiles(ProfilesDirectory, "*.json"))
            {
                try
                {
                    var item = JsonSerializer.Deserialize<UserProfileData>(File.ReadAllText(file), JsonOpts);
                    if (item != null && !string.IsNullOrWhiteSpace(item.Id))
                        list.Add(item);
                }
                catch { /* skip corrupt profile file */ }
            }
            list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return list;
        }

        public void SaveProfile(UserProfileData profile)
        {
            profile.ModifiedUtc = DateTime.UtcNow;
            var path = Path.Combine(ProfilesDirectory, $"{SanitizeFileName(profile.Id)}.json");
            AtomicWrite(path, JsonSerializer.Serialize(profile, JsonOpts));
        }

        public void DeleteProfile(string id)
        {
            var path = Path.Combine(ProfilesDirectory, $"{SanitizeFileName(id)}.json");
            if (File.Exists(path)) File.Delete(path);
        }

        public UserProfileData? ImportProfileFromFile(string filePath)
        {
            var json = File.ReadAllText(filePath);
            var item = JsonSerializer.Deserialize<UserProfileData>(json, JsonOpts);
            if (item == null || string.IsNullOrWhiteSpace(item.Name)) return null;
            item.Id = Guid.NewGuid().ToString("N");
            item.ModifiedUtc = DateTime.UtcNow;
            SaveProfile(item);
            return item;
        }

        public void ExportProfileToFile(UserProfileData profile, string filePath)
        {
            AtomicWrite(filePath, JsonSerializer.Serialize(profile, JsonOpts));
        }

        private static string SanitizeFileName(string name)
        {
            foreach (var c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name;
        }

        private static void AtomicWrite(string path, string contents)
        {
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, contents);
            File.Move(tmp, path, overwrite: true);
        }
    }
}
