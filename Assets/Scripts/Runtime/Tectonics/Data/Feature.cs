using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using UnityEngine;
namespace Basanos.Runtime.Tectonics {
    public sealed class SpherePolygon {
        public List<Double3> outer = new(); // TODO: Make holes for future versions
    }
    
    public sealed class Feature {
        public enum FeatureType {
            Craton,
            ContinentalCrust
        }

        public string ID;
        public FeatureType Type;
        public string GroupID;
        
        public Color VisualColor;

        public SpherePolygon Polygon;
        public int tStart, tEnd; // time index
    }
}
