using MediaSphereWS.Interfaces.Parsers;

namespace MediaSphereWS.Parsers.UserAgent;

public class PlainTextUserAgentParser : IUserAgentParser {
   public bool CanParse(string contentType, string content) => 
      contentType.Contains("text/plain", StringComparison.OrdinalIgnoreCase) || 
      contentType.Contains("plain/text", StringComparison.OrdinalIgnoreCase);

   public string Parse(string content) {
      var lines = content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                         .Select(l => l.Trim())
                         .Where(l => !string.IsNullOrWhiteSpace(l))
                         .ToList();

      if (lines.Count == 0) {
         throw new InvalidOperationException("No User Agents found in plain text content.");
      }

      return lines[^1];
   }
}
