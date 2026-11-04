namespace MediaSphereWS.Interfaces.Parsers;

public interface IUserAgentParser {
   bool CanParse(string contentType, string content);
   string Parse(string content);
}
