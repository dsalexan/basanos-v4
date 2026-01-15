using System;
using System.Collections.Generic;
using Basanos.Editor.Features.Utilities;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Configuration for editing Trench driver features.
    /// </summary>
    public class TrenchDriverEditorConfig : IDriverEditorConfig<TrenchDriverData> {
        public FeatureType DriverFeatureType => FeatureType.TrenchVelocityDriver;
        public string DriverTypeName => "Trench Drivers";
        public string AddButtonLabel => "+ Add Trench Driver";
        public string EmptyListHelpText => "No trench drivers defined. Click 'Add Trench Driver' to create one.";
        public Color[] DefaultColors => TrenchDriverData.DefaultColors;

        public List<Feature> GetOrCreateDriverList(Feature parentFeature, FeatureType driverType) {
            if (parentFeature.Children == null) parentFeature.Children = new List<Feature>();
            return parentFeature.Children.FindAll(c => c.Type == driverType);
        }

        public TrenchDriverData CreateDefaultDriverData(int colorIndex) {
            // Default trench with two points on the equator
            var points = new List<Double3> {
                new Double3(1, 0, 0),
                new Double3(0.866, 0, 0.5)
            };
            return new TrenchDriverData(
                points,
                1.0, // Default velocity (1 cm/y)
                DefaultColors[colorIndex % DefaultColors.Length],
                true,
                ForcePropagationDirection.Sideways
            );
        }

        public void SetVisibility(TrenchDriverData data, bool visible) => data.IsPreviewVisible = visible;
        public void SetColor(TrenchDriverData data, Color color) => data.Color = color;
        public bool GetVisibility(TrenchDriverData data) => data.IsPreviewVisible;
        public Color GetColor(TrenchDriverData data) => data.Color;

        public string GetEntryDisplayText(TrenchDriverData data, int index) {
            return $"Trench {index + 1}: {data.Points.Count} pts, {data.TotalArcLengthRadians * Double3.Rad2Deg:F1}° @ {data.Velocity:F1} cm/y";
        }
    }
}
