using MediaSphereWS.Interfaces.Services;

namespace MediaSphereWS.Services.UserAgentParsers;

public class PlainTextUserAgentParser : IUserAgentParser {
   public bool CanParse(string contentType, string content) => contentType.Contains("plain/text", StringComparison.OrdinalIgnoreCase);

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
