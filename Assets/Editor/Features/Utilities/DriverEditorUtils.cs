using System;
using Basanos.Editor.Features;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;

namespace Basanos.Editor.Features.Utilities {
    /// <summary>
    /// Facade class that delegates to the specialized drawer utilities.
    /// Maintained for backward compatibility - new code should use the specific utility classes directly.
    /// </summary>
    public static class DriverEditorUtils {
        #region Coordinate Input Helpers (delegates to CoordinateInputDrawers)
        
        public static bool DrawGeographicInput(ref double latitude, ref double longitude) =>
            CoordinateInputDrawers.DrawGeographicInput(ref latitude, ref longitude);
        
        public static bool DrawCartesianInput(ref Double3 value) =>
            CoordinateInputDrawers.DrawCartesianInput(ref value);
        
        public static bool DrawPositionInput(
            string label,
            ref Double3 position,
            ref bool useGeographic,
            ref double cachedLat,
            ref double cachedLon) =>
            CoordinateInputDrawers.DrawPositionInput(label, ref position, ref useGeographic, ref cachedLat, ref cachedLon);
        
        public static void DrawPositionPresets(string label, Action<Double3> onPresetSelected) =>
            CoordinateInputDrawers.DrawPositionPresets(label, onPresetSelected);
        
        #endregion
        
        #region Velocity Input Helpers (delegates to VelocityInputDrawers)
        
        public static bool DrawVelocityInputWithUnits(
            string label, 
            DriverData driverData, 
            string helpText,
            ref Rotation.AngularVelocityUnit selectedUnit) =>
            VelocityInputDrawers.DrawVelocityInputWithUnits(label, driverData, helpText, ref selectedUnit);

        public static void SetDriverVelocity(DriverData data, double velocity) =>
            VelocityInputDrawers.SetDriverVelocity(data, velocity);
        
        public static double DrawVelocityInput(string label, string fieldLabel, double velocity, string helpText) =>
            VelocityInputDrawers.DrawVelocityInput(label, fieldLabel, velocity, helpText);
        
        #endregion
        
        #region Propagation Direction Input (delegates to PropagationDirectionDrawers)
        
        public static bool DrawPropagationDirection(DriverData driverData) =>
            PropagationDirectionDrawers.DrawPropagationDirection(driverData);
        
        public static string GetPropagationHelpText(ForcePropagationDirection dir) =>
            PropagationDirectionDrawers.GetPropagationHelpText(dir);
        
        #endregion
        
        #region Driver List Drawing (delegates to DriverListDrawer)
        
        public static Feature DrawDriverList<T>(
            Feature parentFeature,
            IDriverEditorConfig<T> config,
            DriverEditorState state,
            Action onSelectionChanged = null,
            Action onDriverAdded = null,
            Action onListModified = null) where T : DriverData =>
            DriverListDrawer.DrawDriverList(parentFeature, config, state, onSelectionChanged, onDriverAdded, onListModified);
        
        #endregion
        
        #region Driver Type Editors (delegates to DriverTypeEditors)
        
        public static bool DrawDriverEditor(
            Feature driverFeature,
            ref DriverEditorUIState uiState,
            Action onModified = null) =>
            DriverTypeEditors.DrawDriverEditor(driverFeature, ref uiState, onModified);
        
        public static bool DrawPointDriverEditor(
            PointDriverData data,
            ref DriverEditorUIState uiState,
            Action onModified = null) =>
            DriverTypeEditors.DrawPointDriverEditor(data, ref uiState, onModified);
        
        public static bool DrawTrenchDriverEditor(
            TrenchDriverData data,
            ref DriverEditorUIState uiState,
            Action onModified = null) =>
            DriverTypeEditors.DrawTrenchDriverEditor(data, ref uiState, onModified);
        
        public static bool DrawRotationalDriverEditor(
            RotationalAxisDriverData data,
            ref DriverEditorUIState uiState,
            Action onModified = null) =>
            DriverTypeEditors.DrawRotationalDriverEditor(data, ref uiState, onModified);
        
        public static bool DrawSubductionZoneDriverEditor(
            SubductionZoneDriverData data,
            ref DriverEditorUIState uiState,
            Action onModified = null) =>
            DriverTypeEditors.DrawSubductionZoneDriverEditor(data, ref uiState, onModified);
        
        #endregion
    }
}
