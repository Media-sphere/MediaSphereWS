namespace MediaSphereCore.Plugins;

/// <summary>
/// Définit un plugin qui peut être configuré.
/// </summary>
public interface IConfigurablePlugin<TConfig> : IPlugin where TConfig : new() {
   /// <summary>
   /// L'objet de configuration fortement typé du plugin.
   /// </summary>
   TConfig Config { get; set; }
}
