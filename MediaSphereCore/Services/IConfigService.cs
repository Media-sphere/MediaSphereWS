namespace MediaSphereCore.Services; 
public interface IConfigService {
   T LoadConfig<T>(string pluginName) where T : class;
   void SaveConfig<T>(string pluginName, T config) where T : class;

}
