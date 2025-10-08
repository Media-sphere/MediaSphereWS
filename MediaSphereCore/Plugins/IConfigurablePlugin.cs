using MediaSphereCore.Services;

namespace MediaSphereCore.Plugins; 

public interface IConfigurablePlugin<TConfig> where TConfig : new() {
   string Name { get; }
   TConfig Config { get; set; }
   void SaveConfig(IConfigService configService);
}
