namespace PesticideWeatherApp.Domain;

/// <summary>Ordered so that a higher value is a worse condition for spraying.</summary>
public enum SprayStatus
{
    Go = 0,
    Caution = 1,
    NoGo = 2
}
