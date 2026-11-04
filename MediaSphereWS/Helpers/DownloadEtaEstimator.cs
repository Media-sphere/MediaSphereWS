namespace MediaSphereWS.Helpers;

/// <summary>
/// Estimates and smooths download speed and remaining time (ETA) using Exponential Moving Average.
/// Prevents erratic spikes and drops when chunk completions cause momentary 0 B/s readings.
/// </summary>
public class DownloadEtaEstimator {
   private readonly double _alpha;
   private double _smoothedSpeed;
   private double? _smoothedRemainingSeconds;
   private DateTime _lastUpdate = DateTime.MinValue;
   private int _consecutiveZeroSpeedTicks;

   public DownloadEtaEstimator(double alpha = 0.25) {
      _alpha = alpha;
   }

   public double SmoothedSpeed => _smoothedSpeed;
   public TimeSpan? RemainingTime => _smoothedRemainingSeconds.HasValue 
      ? TimeSpan.FromSeconds(_smoothedRemainingSeconds.Value) 
      : null;

   public (double SmoothedSpeed, TimeSpan? RemainingTime) Update(double currentSpeed, long downloadedBytes, long totalBytes) {
      DateTime now = DateTime.UtcNow;
      double elapsedSeconds = _lastUpdate == DateTime.MinValue ? 1.0 : (now - _lastUpdate).TotalSeconds;
      _lastUpdate = now;
      if (elapsedSeconds <= 0) elapsedSeconds = 0.001;

      long remainingBytes = Math.Max(0, totalBytes - downloadedBytes);

      if (remainingBytes <= 0) {
         _smoothedRemainingSeconds = 0;
         return (_smoothedSpeed, TimeSpan.Zero);
      }

      if (currentSpeed > 0) {
         _consecutiveZeroSpeedTicks = 0;
         if (_smoothedSpeed <= 0) {
            _smoothedSpeed = currentSpeed;
         } else {
            _smoothedSpeed = (_alpha * currentSpeed) + ((1.0 - _alpha) * _smoothedSpeed);
         }
      } else {
         _consecutiveZeroSpeedTicks++;
         // Gentle decay during temporary 0 speed dips between chunks
         if (_consecutiveZeroSpeedTicks <= 5) {
            _smoothedSpeed *= 0.85;
         } else {
            _smoothedSpeed = 0;
            _smoothedRemainingSeconds = null;
            return (0, null);
         }
      }

      if (_smoothedSpeed > 1024) {
         double instantEtaSeconds = remainingBytes / _smoothedSpeed;
         if (!_smoothedRemainingSeconds.HasValue) {
            _smoothedRemainingSeconds = instantEtaSeconds;
         } else {
            double projectedPrevious = Math.Max(0, _smoothedRemainingSeconds.Value - elapsedSeconds);
            _smoothedRemainingSeconds = (_alpha * instantEtaSeconds) + ((1.0 - _alpha) * projectedPrevious);
         }
      } else if (_smoothedRemainingSeconds.HasValue && _consecutiveZeroSpeedTicks <= 5) {
         _smoothedRemainingSeconds = Math.Max(0, _smoothedRemainingSeconds.Value - elapsedSeconds);
      } else {
         _smoothedRemainingSeconds = null;
      }

      TimeSpan? resultTime = _smoothedRemainingSeconds.HasValue
         ? TimeSpan.FromSeconds(Math.Max(0, _smoothedRemainingSeconds.Value))
         : null;

      return (_smoothedSpeed, resultTime);
   }

   public void Reset() {
      _smoothedSpeed = 0;
      _smoothedRemainingSeconds = null;
      _lastUpdate = DateTime.MinValue;
      _consecutiveZeroSpeedTicks = 0;
   }
}
