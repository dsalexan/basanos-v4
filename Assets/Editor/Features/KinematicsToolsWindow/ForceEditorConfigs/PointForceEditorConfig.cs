using System;
using System.Collections.Generic;
using Basanos.Editor.Features.Utilities;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Configuration for editing Point driver features.
    /// </summary>
    public class PointDriverEditorConfig : IDriverEditorConfig<PointDriverData> {
        public FeatureType DriverFeatureType => FeatureType.PointVelocityDriver;
        public string DriverTypeName => "Point Drivers";
        public string AddButtonLabel => "+ Add Point Driver";
        public string EmptyListHelpText => "No point drivers defined. Click 'Add Point Driver' to create one.";
        public Color[] DefaultColors => PointDriverData.DefaultColors;

        public List<Feature> GetOrCreateDriverList(Feature parentFeature, FeatureType driverType) {
            if (parentFeature.Children == null) parentFeature.Children = new List<Feature>();
            return parentFeature.Children.FindAll(c => c.Type == driverType);
        }

        public PointDriverData CreateDefaultDriverData(int colorIndex) {
            return new PointDriverData(
                Double3.forward, // Default anchor point
                1.0, // Default velocity (1 cm/y)
                DefaultColors[colorIndex % DefaultColors.Length],
                true,
                ForcePropagationDirection.Sideways
            );
        }

        public void SetVisibility(PointDriverData data, bool visible) => data.IsPreviewVisible = visible;
        public void SetColor(PointDriverData data, Color color) => data.Color = color;
        public bool GetVisibility(PointDriverData data) => data.IsPreviewVisible;
        public Color GetColor(PointDriverData data) => data.Color;

        public string GetEntryDisplayText(PointDriverData data, int index) {
            var (lat, lon) = Sphere.ToGeographic(data.AnchorPoint);
            return $"Point {index + 1}: ({lat:F1}°, {lon:F1}°) @ {data.Velocity:F1} cm/y";
        }
    }
}
