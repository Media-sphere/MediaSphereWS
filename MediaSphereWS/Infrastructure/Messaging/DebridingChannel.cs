using System.Threading.Channels;
using MediaSphereWS.Models;

namespace MediaSphereWS.Infrastructure.Messaging;

/// <summary>
/// A singleton service that encapsulates the debriding channel.
/// </summary>
[RegisterSingleton]
public class DebridingChannel {
   private readonly Channel<DebridRequest> _channel;

   public DebridingChannel() {
      _channel = Channel.CreateUnbounded<DebridRequest>();
   }

   public ChannelReader<DebridRequest> Reader => _channel.Reader;
   public ChannelWriter<DebridRequest> Writer => _channel.Writer;
}
