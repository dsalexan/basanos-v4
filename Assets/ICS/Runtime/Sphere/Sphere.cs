using System;
using Basanos.ICS.Runtime.Base;

namespace Basanos.ICS.Runtime.Sphere {
    public static class Sphere {
        /// CONVENTION
        ///   Geographic: latitude/longitude in degrees
        ///   Spherical: polar (θ) and aximuthal (φ) in radians (radial distance is NOT included)
        ///   Polar: Spherical and radial distance (so: polar angle, azimuthal angle, and radial distance)
        ///   Cartesian: x, y and z
        ///   Barycentric: u, v, w inside a triangle with vertices ABC. Each component is how much of vertex the coordinate has
        ///                P_barycentric = (u, v, w) | u + v + w = 1, P_cartesian = uA + vB + wC
        ///
        
        /// <summary>
        /// Converts latitude/longitude to a direction vector (i.e. normalized unit vector).
        /// </summary>
        public static Double3 GeographicToDirection(double latitude, double longitude) {
            double lat = latitude * Double3.Deg2Rad;
            double lon = longitude * Double3.Deg2Rad;
            
            double cosLat = Math.Cos(lat);
            return new Double3(
                (cosLat * Math.Cos(lon)),
                Math.Sin(lat),
                (cosLat * Math.Sin(lon))
            ).normalized;
        }
        
        public static (double lat, double lon) DirectionToGeographic(Double3 direction) {
            double lat = Math.Asin(direction.y);
            double lon = Math.Atan2(direction.z, direction.x);
            
            return (lat * Double3.Rad2Deg, lon * Double3.Rad2Deg);
        }
    }
}
