using System;

namespace GeoProjection {
    /// <summary>
    /// Represents a geographic coordinate in longitude and latitude (degrees).
    /// </summary>
    public readonly struct Geo {
        /// <summary>
        /// Longitude in degrees, typically in range [-180, 180).
        /// </summary>
        public readonly double LonDeg;

        /// <summary>
        /// Latitude in degrees, in range [-90, 90].
        /// </summary>
        public readonly double LatDeg;

        /// <summary>
        /// Creates a new geographic coordinate.
        /// </summary>
        /// <param name="lonDeg">Longitude in degrees.</param>
        /// <param name="latDeg">Latitude in degrees.</param>
        public Geo(double lonDeg, double latDeg) {
            LonDeg = lonDeg;
            LatDeg = latDeg;
        }

        public override string ToString() => $"({LonDeg:F6}°, {LatDeg:F6}°)";
    }

    /// <summary>
    /// Represents which side of the anti-meridian a polygon segment belongs to.
    /// Left corresponds to λ=-180° side, Right corresponds to λ=+180° side.
    /// </summary>
    internal enum Side {
        Left,
        Right
    }
}

