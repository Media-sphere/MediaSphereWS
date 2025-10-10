using MediaSphereCore.Links;
using MediaSphereCore.Plugins.Debriders;

namespace AllDebridPlugin;
public class AllDebrid : IDebriderPlugin {
    public string Name => "AllDebrid";

    public bool CanDebride(MediaLink link) {
        // Pour l'instant, on considère qu'il peut tout gérer.
        // On affinera cette logique plus tard.
        return true;
    }

    public async Task<MediaLink> DebrideAsync(MediaLink link) {
        // Ici viendra la logique d'appel à l'API AllDebrid.
        // Pour le moment, on simule un débridage réussi en retournant
        // un nouveau lien avec le protocole Direct.

        // Simule un appel réseau
        await Task.Delay(1000);

        var debridedUrl = $"https://alldebrid.com/fake-download/{Guid.NewGuid()}";

        return new MediaLink {
            Url = debridedUrl,
            Protocol = LinkProtocol.Direct,
            Quality = link.Quality, // On conserve la qualité du lien original
            Size = link.Size // Et la taille
        };
    }
}
