namespace MediaSphereWS.Infrastructure.Storage;

public static class AppPaths {
   public static string DataDir => Path.Combine(AppContext.BaseDirectory, "Data");
   public static string KeysDir => Path.Combine(DataDir, "Keys");
   public static string ConfigsDir => Path.Combine(DataDir, "Configs");
   public static string PluginsDir => Path.Combine(DataDir, "Plugins");
   public static string ConfigFile => Path.Combine(DataDir, "config.json");

   public static void EnsureDirectoriesCreated() {
      Directory.CreateDirectory(DataDir);
      Directory.CreateDirectory(KeysDir);
      Directory.CreateDirectory(ConfigsDir);
      Directory.CreateDirectory(PluginsDir);
   }
}
