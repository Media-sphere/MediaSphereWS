using System.Threading.Channels;
using MediaSphereCore.Links;

namespace MediaSphereWS.Infrastructure.Messaging;

// Record to represent an item in the download queue
public record DownloadItem(Guid Id, MediaLink Link, string TargetPath);

/// <summary>
/// A singleton service that encapsulates the download channel, providing a shared queue.
/// </summary>
[RegisterSingleton]
public class DownloadChannel {
   private readonly Channel<DownloadItem> _channel;

   public DownloadChannel() {
      _channel = Channel.CreateUnbounded<DownloadItem>();
   }

   public ChannelReader<DownloadItem> Reader => _channel.Reader;
   public ChannelWriter<DownloadItem> Writer => _channel.Writer;
}
