using System.Reflection;

namespace MediaSphereCore.Plugins;

/// <summary>
/// Classe de base pour faciliter l'implémentation des plugins, avec extraction automatique des métadonnées
/// depuis l'assembly et gestion réactive de l'état IsReady.
/// </summary>
public abstract class PluginBase : IPlugin {
   public virtual string Name =>
       GetType().Assembly.GetCustomAttribute<AssemblyTitleAttribute>()?.Title
       ?? GetType().Assembly.GetName().Name
       ?? GetType().Name;

   public virtual string? Description =>
       GetType().Assembly.GetCustomAttribute<AssemblyDescriptionAttribute>()?.Description;

   public virtual string Version =>
       GetType().Assembly.GetName().Version?.ToString() ?? "1.0.0";

   public bool IsReady {
      get;
      set {
         if (field != value) {
            field = value;
            OnStatusChanged?.Invoke(this);
         }
      }
   }

   public event Action<IPlugin>? OnStatusChanged;

   protected PluginBase() {
      // Si le plugin nécessite une initialisation asynchrone, il démarre non-prêt par défaut (false).
      // Sinon, il est immédiatement prêt (true).
      IsReady = this is not IAsyncInitializable;
   }
}
