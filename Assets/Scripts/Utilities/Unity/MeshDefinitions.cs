using System;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Projection;
using UnityEngine;
using UnityEngine.UIElements;

namespace Basanos.Utilities.Unity {
    // TODO: Move this elsewhere
    public struct PlanetProjectionDefinition {
        public float Radius;
        public SphereProjectionType Projection;
    }

    public struct ArcArrowDefinition {
        public float Radius;
        public Double3 Axis; // normalized
        public Double3 Anchor;
        public Double Length;
        public float LineWidth;
        public int Segments;
        //
        public Align? Alignment;
    }
    
    public struct AxisDefinition {
        public Double3 Axis; // normalized
        public float ShaftRadius;
        public float ConeRadius;
        public float ConeLength;
        public int Segments;
    }

    public struct GreatArcDefinition {
        public float Radius;
        public Double3 Start;
        public Double3 End;
        public float LineWidth;
        public int Segments;
    }

    public struct GreatCircleDefinition {
        public float Radius; // Sphere radius
        public Double3 Axis; // Rotation axis (normalized)
        public Double3 Point; // Point on sphere surface that Defines the trajectory
        public float LineWidth;
        public int Segments;
    }

    public struct TrenchDefinition {
        public float Radius;
        public System.Collections.Generic.List<Double3> Points;
        public float LineWidth;
        public float MarkerRadius;
        public int Segments;
    }
}
