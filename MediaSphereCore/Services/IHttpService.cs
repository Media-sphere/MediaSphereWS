namespace MediaSphereCore.Services; 
public interface IHttpService {
   string UserAgent { get; }
   Task<HttpResponseMessage> GetAsync(string url);
   Task<HttpResponseMessage> GetAsync(Uri uri);
   Task<string> GetStringAsync(string url);
   Task<byte[]> GetBytesAsync(string url);
}
