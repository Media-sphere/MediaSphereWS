using MediaSphereWS.Helpers;
using MediaSphereWS.Models;

namespace MediaSphereWS.Tests.Helpers;

public class DownloadEtaEstimatorTests {
   [Fact]
   public void Update_WithConstantSpeed_ShouldComputeRealisticEta() {
      var estimator = new DownloadEtaEstimator(alpha: 0.5);

      // 100 MB total, 10 MB downloaded, 10 MB/s speed -> ~9 seconds remaining
      long total = 100 * 1024 * 1024;
      long downloaded = 10 * 1024 * 1024;
      double speed = 10 * 1024 * 1024;

      var (smoothedSpeed, remaining) = estimator.Update(speed, downloaded, total);

      Assert.True(smoothedSpeed > 0);
      Assert.NotNull(remaining);
      Assert.InRange(remaining.Value.TotalSeconds, 8, 10);
   }

   [Fact]
   public void Update_WhenSpeedMomentarilyDipsToZero_ShouldSmoothAndNotSpikeToInfinity() {
      var estimator = new DownloadEtaEstimator(alpha: 0.25);

      long total = 100 * 1024 * 1024;
      long downloaded = 50 * 1024 * 1024;
      double speed = 10 * 1024 * 1024;

      // Initial tick
      estimator.Update(speed, downloaded, total);

      // Chunk completed, speed drops to 0 for a tick
      var (smoothedSpeed, remaining) = estimator.Update(0, downloaded, total);

      // Speed should gently decay, remaining time should NOT be null and NOT be huge
      Assert.True(smoothedSpeed > 0, "Smoothed speed should not immediately collapse to 0");
      Assert.NotNull(remaining);
      Assert.InRange(remaining.Value.TotalSeconds, 1, 15);
   }

   [Fact]
   public void Update_WhenSpeedStallsProlonged_ShouldEventuallyReturnNullEta() {
      var estimator = new DownloadEtaEstimator(alpha: 0.25);

      long total = 100 * 1024 * 1024;
      long downloaded = 50 * 1024 * 1024;
      double speed = 10 * 1024 * 1024;

      estimator.Update(speed, downloaded, total);

      // 6 consecutive 0 speed ticks
      TimeSpan? lastRemaining = null;
      for (int i = 0; i < 6; i++) {
         var (_, rem) = estimator.Update(0, downloaded, total);
         lastRemaining = rem;
      }

      Assert.Null(lastRemaining);
   }

   [Fact]
   public void Update_WhenDownloadCompleted_ShouldReturnZeroRemaining() {
      var estimator = new DownloadEtaEstimator();

      long total = 50 * 1024 * 1024;
      long downloaded = 50 * 1024 * 1024;

      var (_, remaining) = estimator.Update(5 * 1024 * 1024, downloaded, total);

      Assert.NotNull(remaining);
      Assert.Equal(TimeSpan.Zero, remaining.Value);
   }

   [Theory]
   [InlineData(25, "25s")]
   [InlineData(90, "1m 30s")]
   [InlineData(3665, "1h 1m")]
   [InlineData(90000, "1d 1h")]
   public void FormattedRemainingTime_ShouldFormatProperly(int totalSeconds, string expected) {
      var info = new DownloadProgressInfo {
         RemainingTime = TimeSpan.FromSeconds(totalSeconds)
      };

      Assert.Equal(expected, info.FormattedRemainingTime);
   }
}
