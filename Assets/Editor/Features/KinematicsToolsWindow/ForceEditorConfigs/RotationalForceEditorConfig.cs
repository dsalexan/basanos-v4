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
    /// Configuration for editing Rotational Axis driver features.
    /// </summary>
    public class RotationalDriverEditorConfig : IDriverEditorConfig<RotationalAxisDriverData> {
        public FeatureType DriverFeatureType => FeatureType.RotationalAxisDriver;
        public string DriverTypeName => "Rotational Axis Drivers";
        public string AddButtonLabel => "+ Add Rotational Driver";
        public string EmptyListHelpText => "No rotational drivers defined. Click 'Add Rotational Driver' to create one.";
        public Color[] DefaultColors => RotationalAxisDriverData.DefaultColors;

        public List<Feature> GetOrCreateDriverList(Feature parentFeature, FeatureType driverType) {
            if (parentFeature.Children == null) parentFeature.Children = new List<Feature>();
            return parentFeature.Children.FindAll(c => c.Type == driverType);
        }

        public RotationalAxisDriverData CreateDefaultDriverData(int colorIndex) {
            return new RotationalAxisDriverData(
                Double3.up, // Default axis (north pole)
                1.0, // Default velocity (1 cm/y)
                DefaultColors[colorIndex % DefaultColors.Length],
                true,
                ForcePropagationDirection.Sideways
            );
        }

        public void SetVisibility(RotationalAxisDriverData data, bool visible) => data.IsPreviewVisible = visible;
        public void SetColor(RotationalAxisDriverData data, Color color) => data.Color = color;
        public bool GetVisibility(RotationalAxisDriverData data) => data.IsPreviewVisible;
        public Color GetColor(RotationalAxisDriverData data) => data.Color;

        public string GetEntryDisplayText(RotationalAxisDriverData data, int index) {
            var (lat, lon) = Sphere.ToGeographic(data.Axis);
            return $"Rotational {index + 1}: Pole ({lat:F1}°, {lon:F1}°) @ {data.Velocity:F1} cm/y";
        }
    }
}
