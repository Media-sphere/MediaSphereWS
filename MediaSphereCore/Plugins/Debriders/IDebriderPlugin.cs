using MediaSphereCore.Links;
using MediaSphereCore.Media;

namespace MediaSphereCore.Plugins.Debriders;

public interface IDebriderPlugin : IPlugin {
   bool CanDebride(MediaLink link);

   /// <summary>
   /// Tente de convertir les liens d'un média en liens de téléchargement direct.
   /// </summary>
   /// <param name="media">Le média à débrider (peut être un film, une série, etc.).</param>
   /// <param name="ct">Token d'annulation.</param>
   /// <returns>Une liste de liens directs correspondant aux liens sources.</returns>
   Task<MediaBase> DebrideAsync(MediaBase media, CancellationToken ct = default);
}
