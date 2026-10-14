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
}
