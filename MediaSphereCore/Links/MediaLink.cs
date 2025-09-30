namespace MediaSphereCore.Links; 
public class MediaLink {
   public required string Url { get; set; }

   /// <summary>
   /// Protocole du lien : Direct, Torrent...
   /// </summary>
   public required LinkProtocol Protocol { get; set; }

   /// <summary>
   /// Type de lien torrent (Magnet ou TorrentFile), si applicable.
   /// </summary>
   public TorrentLinkType? TorrentType { get; set; }

   /// <summary>
   /// Qualité associée (si connue), sinon Unknown.
   /// </summary>
   public QualityLevel Quality { get; set; } = QualityLevel.Unknown;

   /// <summary>
   /// Taille optionnelle (ex: "1.4 GiB"), utile en métadonnée.
   /// </summary>
   public string? Size { get; set; }
}
