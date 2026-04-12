using System.Text.Json;

namespace MediaSphereWS.Services.Plugins;

// TODO : Utiliser cette classe
public class ConfigService {
   private static JsonSerializerOptions _jsonSerializerOptions = new JsonSerializerOptions { WriteIndented = true };
   private readonly string _configDirectory;

   public ConfigService(string basePath) {
      _configDirectory = Path.Combine(basePath, "Configs");
      if (!Directory.Exists(_configDirectory))
         Directory.CreateDirectory(_configDirectory);
   }

   private string GetConfigPath(string pluginName) => Path.Combine(_configDirectory, $"{pluginName}.json");

   public T LoadConfig<T>(string pluginName) where T : new() {
      string path = GetConfigPath(pluginName);
      if (!File.Exists(path))
         return new T();

      string json = File.ReadAllText(path);
      return JsonSerializer.Deserialize<T>(json) ?? new T();
   }

   public void SaveConfig<T>(string pluginName, T config) {
      string path = GetConfigPath(pluginName);
      string json = JsonSerializer.Serialize(config, _jsonSerializerOptions);
      File.WriteAllText(path, json);
   }
}
