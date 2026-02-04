using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;

namespace MediaSphereCore.Services;

public interface IVideoMediaInfoParserService {
   VideoMediaInfo ParseMediaTitle(string title, MediaType mediaType);
}
