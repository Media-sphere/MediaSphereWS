using System.Threading.Channels;
using MediaSphereWS.Models;

namespace MediaSphereWS.Infrastructure.Messaging;

// Record to represent an item in the debriding queue
public record DebridingItem(DownloadRequest Request);

/// <summary>
/// A singleton service that encapsulates the debriding channel.
/// </summary>
[RegisterSingleton]
public class DebridingChannel {
   private readonly Channel<DebridingItem> _channel;

   public DebridingChannel() {
      _channel = Channel.CreateUnbounded<DebridingItem>();
   }

   public ChannelReader<DebridingItem> Reader => _channel.Reader;
   public ChannelWriter<DebridingItem> Writer => _channel.Writer;
}
