using MediaSphereWS.Models;

namespace MediaSphereWS.Interfaces.Services;

public interface ISettingsService {
    AppSettings Settings { get; }
    void SaveSettings();
    void LoadSettings();
}
