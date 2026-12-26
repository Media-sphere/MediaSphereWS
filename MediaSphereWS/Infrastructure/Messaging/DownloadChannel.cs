using System.Threading.Channels;
using MediaSphereWS.Models;

namespace MediaSphereWS.Infrastructure.Messaging;

/// <summary>
/// A singleton service that encapsulates the download channel, providing a shared queue.
/// </summary>
[RegisterSingleton]
public class DownloadChannel {
   private readonly Channel<DownloadRequest> _channel;

   public DownloadChannel() {
      _channel = Channel.CreateUnbounded<DownloadRequest>();
   }

   public ChannelReader<DownloadRequest> Reader => _channel.Reader;
   public ChannelWriter<DownloadRequest> Writer => _channel.Writer;
}
