using System.Collections.Generic;
using UnityEngine;

namespace Basanos.Runtime.Planet {
    public enum EdgeColorType {
        Color,
        DefaultToCellColor
    }
    
    public readonly struct EdgeColorSpec {
        public EdgeColorType Type { get; }
        public Color Color { get; } // Only valid when Type == CustomColorType.Color
        
        private EdgeColorSpec(EdgeColorType type, Color color) {
            Type = type;
            Color = color;
        }
        
        // Factory methods for clarity
        public static EdgeColorSpec FromColor(Color color) => new(EdgeColorType.Color, color);
        public static EdgeColorSpec FromComponents(float r, float g, float b, float a) => new(EdgeColorType.Color, new Color(r, g, b, a));
        public static EdgeColorSpec FromRGB(int r, int g, int b) => new(EdgeColorType.Color, new Color(r / 255f, g / 255f, b / 255f));
        public static EdgeColorSpec DefaultToCellColorSpec => new(EdgeColorType.DefaultToCellColor, default);
        
        public bool IsDefaultToCellColor => Type == EdgeColorType.DefaultToCellColor;
    }
}
