using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace MediaSphereCore.Links;

public class MediaLink {
   public string Url { get; set; }

   /// <summary>
   /// Protocole du lien : Direct, Torrent...
   /// </summary>
   public LinkProtocol Protocol { get; init; }

   /// <summary>
   /// Type de lien torrent (Magnet ou TorrentFile), non null lorsque Protocol == Torrent.
   /// </summary>
   public TorrentLinkType? TorrentType { get; init; }

   /// <summary>
   /// Type de lien direct (Raw ou Hoster), non null lorsque Protocol == Direct.
   /// </summary>
   public DirectLinkType? DirectType { get; init; }

   [MemberNotNullWhen(true, nameof(DirectType))]
   [JsonIgnore]
   public bool IsDirect => Protocol == LinkProtocol.Direct && DirectType.HasValue;

   [MemberNotNullWhen(true, nameof(TorrentType))]
   [JsonIgnore]
   public bool IsTorrent => Protocol == LinkProtocol.Torrent && TorrentType.HasValue;

   /// <summary>
   /// Crée un lien de téléchargement direct (DirectLinkType obligatoire à la compilation).
   /// </summary>
   public static MediaLink CreateDirect(string url, DirectLinkType directType) =>
      new(url, LinkProtocol.Direct, torrentType: null, directType: directType);

   /// <summary>
   /// Crée un lien torrent (TorrentLinkType obligatoire à la compilation).
   /// </summary>
   public static MediaLink CreateTorrent(string url, TorrentLinkType torrentType) =>
      new(url, LinkProtocol.Torrent, torrentType: torrentType, directType: null);

   [JsonConstructor]
   public MediaLink(string url, LinkProtocol protocol, TorrentLinkType? torrentType = null, DirectLinkType? directType = null) {
      if (protocol == LinkProtocol.Torrent && torrentType is null)
         throw new ArgumentException("TorrentType must be specified when Protocol is Torrent.", nameof(torrentType));
      if (protocol == LinkProtocol.Direct && directType is null)
         throw new ArgumentException("DirectType must be specified when Protocol is Direct.", nameof(directType));

      Url = url;
      Protocol = protocol;
      TorrentType = torrentType;
      DirectType = directType;
   }
}
