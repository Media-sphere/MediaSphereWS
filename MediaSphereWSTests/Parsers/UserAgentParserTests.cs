using MediaSphereWS.Parsers.UserAgent;

namespace MediaSphereWS.Tests.Parsers;

public class UserAgentParserTests {
   [Fact]
   public void JsonUserAgentParser_CanParse_ShouldMatchApplicationJson() {
      var parser = new JsonUserAgentParser();
      Assert.True(parser.CanParse("application/json", ""));
      Assert.True(parser.CanParse("application/json; charset=utf-8", ""));
      Assert.False(parser.CanParse("text/plain", ""));
   }

   [Fact]
   public void JsonUserAgentParser_Parse_SingleString_ShouldReturnString() {
      var parser = new JsonUserAgentParser();
      string json = "\"Mozilla/5.0 (Windows NT 10.0; Win64; x64)\"";
      string result = parser.Parse(json);
      Assert.Equal("Mozilla/5.0 (Windows NT 10.0; Win64; x64)", result);
   }

   [Fact]
   public void JsonUserAgentParser_Parse_ArrayOfStrings_ShouldReturnLastElement() {
      var parser = new JsonUserAgentParser();
      string json = "[\"Agent1\", \"Agent2\", \"Mozilla/5.0 (Windows NT 10.0; Win64; x64)\"]";
      string result = parser.Parse(json);
      Assert.Equal("Mozilla/5.0 (Windows NT 10.0; Win64; x64)", result);
   }

   [Fact]
   public void PlainTextUserAgentParser_CanParse_ShouldMatchTextPlain() {
      var parser = new PlainTextUserAgentParser();
      Assert.True(parser.CanParse("text/plain", ""));
      Assert.True(parser.CanParse("plain/text", ""));
      Assert.False(parser.CanParse("application/json", ""));
   }

   [Fact]
   public void PlainTextUserAgentParser_Parse_MultipleLines_ShouldReturnLastLine() {
      var parser = new PlainTextUserAgentParser();
      string content = "Agent1\r\nAgent2\r\nMozilla/5.0 (Windows NT 10.0; Win64; x64)\r\n\r\n";
      string result = parser.Parse(content);
      Assert.Equal("Mozilla/5.0 (Windows NT 10.0; Win64; x64)", result);
   }
}
