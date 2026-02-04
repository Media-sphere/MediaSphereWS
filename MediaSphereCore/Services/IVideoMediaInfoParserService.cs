using MediaSphereCore.Media.Video;

namespace MediaSphereCore.Services;

public interface IVideoMediaInfoParserService {
   VideoMediaInfo ParseMediaTitle(string title);
}
