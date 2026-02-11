using MediaSphereWS.Interfaces.Services;
using System.Text.Json;

namespace MediaSphereWS.Services.UserAgentParsers;

public class JsonUserAgentParser : IUserAgentParser {
   public bool CanParse(string contentType, string content) => contentType.Contains("application/json", StringComparison.OrdinalIgnoreCase);

   public string Parse(string content) {
      using var doc = JsonDocument.Parse(content);
      var root = doc.RootElement;

      if (root.ValueKind == JsonValueKind.String) {
         return root.GetString() ?? throw new InvalidOperationException("JSON string is null");
      }

      if (root.ValueKind == JsonValueKind.Array) {
         var last = root.EnumerateArray().LastOrDefault();
         if (last.ValueKind == JsonValueKind.String) {
            return last.GetString() ?? throw new InvalidOperationException("Last JSON array element is null");
         }
         throw new NotSupportedException("JSON array elements must be strings.");
      }

      throw new NotSupportedException($"JSON type {root.ValueKind} is not supported. Only string or array of strings are allowed.");
   }
}
