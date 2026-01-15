using System.Collections.Generic;
using Basanos.Editor.Features.Utilities;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Configuration for editing Subduction Zone driver features.
    /// </summary>
    public class SubductionZoneDriverEditorConfig : IDriverEditorConfig<SubductionZoneDriverData> {
        public FeatureType DriverFeatureType => FeatureType.SubductionZoneDriver;
        public string DriverTypeName => "Subduction Zone Drivers";
        public string AddButtonLabel => "+ Add Subduction Zone";
        public string EmptyListHelpText => "No subduction zones defined. Click 'Add Subduction Zone' to create one.";
        public Color[] DefaultColors => SubductionZoneDriverData.DefaultColors;

        public List<Feature> GetOrCreateDriverList(Feature parentFeature, FeatureType driverType) {
            if (parentFeature.Children == null) parentFeature.Children = new List<Feature>();
            return parentFeature.Children.FindAll(c => c.Type == driverType);
        }

        public SubductionZoneDriverData CreateDefaultDriverData(int colorIndex) {
            // Create a simple default trench line (short arc near equator)
            var defaultPoints = new List<Double3> {
                new Double3(1, 0, 0.2).normalized,
                new Double3(1, 0, -0.2).normalized
            };
            
            return new SubductionZoneDriverData(
                defaultPoints,
                isLeftSideSubducting: true,
                convergenceRate: 5.0,
                rollbackRate: 0.0,
                trenchParallelRate: 0.0,
                subductingShare: 0.7,
                influenceWidth: 0.15,
                maxInfluence: 0.5,
                closed: false,
                color: DefaultColors[colorIndex % DefaultColors.Length],
                isPreviewVisible: true
            );
        }

        public void SetVisibility(SubductionZoneDriverData data, bool visible) => data.IsPreviewVisible = visible;
        public void SetColor(SubductionZoneDriverData data, Color color) => data.Color = color;
        public bool GetVisibility(SubductionZoneDriverData data) => data.IsPreviewVisible;
        public Color GetColor(SubductionZoneDriverData data) => data.Color;

        public string GetEntryDisplayText(SubductionZoneDriverData data, int index) {
            string side = data.IsLeftSideSubducting ? "L" : "R";
            return $"Subduction {index + 1}: Conv={data.ConvergenceRate:F1} cm/y ({side}) [{data.TrenchPoints.Count} pts]";
        }
    }
}
