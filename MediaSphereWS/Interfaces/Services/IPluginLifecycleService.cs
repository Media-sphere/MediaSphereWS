using MediaSphereCore.Plugins;

namespace MediaSphereWS.Interfaces.Services;

public interface IPluginLifecycleService {
   /// <summary>
   /// Événement déclenché lorsque le statut d'un plugin change (ex: initialisation terminée, redémarrage).
   /// </summary>
   event Action<IPlugin>? OnPluginStatusChanged;

   /// <summary>
   /// Notifie l'hôte et les abonnés qu'un changement d'état est survenu sur un plugin.
   /// </summary>
   void NotifyPluginStatusChanged(IPlugin plugin);

   /// <summary>
   /// Initialise tous les plugins disponibles (chargement des configurations et initialisation asynchrone).
   /// </summary>
   Task InitializeAllPluginsAsync();

   /// <summary>
   /// Charge la configuration du plugin et exécute son initialisation asynchrone si applicable.
   /// </summary>
   Task InitializePluginAsync(IPlugin plugin);

   /// <summary>
   /// Redémarre un plugin en rechargeant sa configuration et en relançant InitializeAsync.
   /// </summary>
   Task RestartPluginAsync(IPlugin plugin);

   /// <summary>
   /// Recherche un plugin par son ID (assembly) ou son nom et le redémarre.
   /// </summary>
   Task<bool> RestartPluginAsync(string pluginId);
}
