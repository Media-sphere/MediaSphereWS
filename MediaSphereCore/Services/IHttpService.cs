namespace MediaSphereCore.Services; 
public interface IHttpService {
   Task<string> GetStringAsync(string url);
   Task<byte[]> GetBytesAsync(string url);
}
