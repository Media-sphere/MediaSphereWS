using MediaSphereWS.Infrastructure.Storage;
using MediaSphereWS.Models;

namespace MediaSphereWS.Tests.Infrastructure.Storage;

public class MediaPathValidatorTests : IDisposable {
   private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"MediaSpherePathTests_{Guid.NewGuid():N}");

   public MediaPathValidatorTests() {
      Directory.CreateDirectory(_tempRoot);
   }

   [Fact]
   public void Check_ExistingWritableDirectory_ShouldReturnOk() {
      MediaPathCheckResult result = MediaPathValidator.Check(_tempRoot);

      Assert.Equal(MediaPathStatus.Ok, result.Status);
   }

   [Fact]
   public void Check_MissingDirectoryWithWritableParent_ShouldReturnWillCreateWithoutCreatingIt() {
      string missingDir = Path.Combine(_tempRoot, "Nested", "Movies");

      MediaPathCheckResult result = MediaPathValidator.Check(missingDir);

      Assert.Equal(MediaPathStatus.WillCreate, result.Status);
      Assert.False(Directory.Exists(missingDir));
      Assert.False(Directory.Exists(Path.Combine(_tempRoot, "Nested")));
   }

   [Fact]
   public void Check_PathPointingToExistingFile_ShouldReturnError() {
      string filePath = Path.Combine(_tempRoot, "not-a-directory.txt");
      File.WriteAllText(filePath, "test");

      MediaPathCheckResult result = MediaPathValidator.Check(filePath);

      Assert.Equal(MediaPathStatus.Error, result.Status);
   }

   [Fact]
   public void Check_EmptyPath_ShouldReturnError() {
      MediaPathCheckResult result = MediaPathValidator.Check("   ");

      Assert.Equal(MediaPathStatus.Error, result.Status);
   }

   public void Dispose() {
      if (Directory.Exists(_tempRoot)) {
         Directory.Delete(_tempRoot, recursive: true);
      }
      GC.SuppressFinalize(this);
   }
}
