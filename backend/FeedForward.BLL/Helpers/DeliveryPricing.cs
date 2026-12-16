namespace FeedForward.BLL.Helpers;

// Delivery by distance (owner decision 2026-12-16).
//   RoadKm  = round(haversine(restaurant, drop-off area) × 1.3, 2)   (straight line → streets)
//   Points  = clamp(BasePoints + ceiling(RoadKm × PointsPerKm), MinPoints, MaxPoints)
//   Fee     = Points × PointValue                                   (the donor pays it; the provider earns the points)
public static class DeliveryPricing
{
    public const decimal RoadFactor = 1.3m;
    private const double EarthRadiusKm = 6371.0;

    public static decimal RoadKm(decimal fromLatitude, decimal fromLongitude, decimal toLatitude, decimal toLongitude)
    {
        // Trigonometry needs double; the result goes back to decimal at once.
        static double Radians(decimal degrees) => (double)degrees * Math.PI / 180.0;
        var dLat = Radians(toLatitude - fromLatitude);
        var dLng = Radians(toLongitude - fromLongitude);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                + Math.Cos(Radians(fromLatitude)) * Math.Cos(Radians(toLatitude)) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        var straightKm = 2 * EarthRadiusKm * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
        return Math.Round((decimal)straightKm * RoadFactor, 2, MidpointRounding.AwayFromZero);
    }

    public static int Points(decimal? roadKm, int basePoints, decimal pointsPerKm, int minPoints, int maxPoints)
    {
        var points = basePoints + (int)Math.Ceiling((roadKm ?? 0m) * pointsPerKm);
        return Math.Clamp(points, minPoints, Math.Max(minPoints, maxPoints));
    }

    public static decimal Fee(int points, decimal pointValue) =>
        Math.Round(points * pointValue, 2, MidpointRounding.AwayFromZero);
}
