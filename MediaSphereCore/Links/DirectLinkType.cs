namespace MediaSphereCore.Links;

public enum DirectLinkType {
   /// <summary>
   /// Lien HTTP directement téléchargeable sans débrideur (ex: LibGen, serveur direct).
   /// </summary>
   Raw,

   /// <summary>
   /// Lien hébergeur ou protecteur nécessitant un débrideur (ex: 1fichier, rapidgator, dl-protect).
   /// </summary>
   Hoster
}
