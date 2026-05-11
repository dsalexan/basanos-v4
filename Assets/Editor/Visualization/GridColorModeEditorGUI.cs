using System;
using System.Collections.Generic;
using System.Linq;

using Basanos.Runtime.Planet;
using Basanos.Runtime.Planet.Coloring;

using UnityEditor;
using UnityEngine;

namespace Basanos.Editor {
    /// <summary>
    /// Shared editor popup for the authored shared-grid color modes that remain selectable after Phase 6 pruning.
    /// </summary>
    internal static class GridColorModeEditorGUI {
        private const string TectonicsAndFeaturesHeader = "Tectonics & Features";
        private const string CrustAndStructureHeader = "Crust & Structure";
        private const string StrengthAndRheologyHeader = "Strength & Rheology";
        private const string ThermalAndFluidsHeader = "Thermal & Fluids";
        private const string AnalysisAndDiagnosticsHeader = "Analysis & Diagnostics";
        private const string OtherHeader = "Other";

        static readonly SectionDefinition[] SectionDefinitions;
        static readonly Dictionary<PlanetMeshSettings.CellColorMode, string> ModeLabels = new();
        static readonly Dictionary<string, PlanetMeshSettings.CellColorMode> PendingSelections = new();

        static GridColorModeEditorGUI() {
            foreach (PlanetMeshSettings.CellColorMode mode in GridColorModeCatalog.SelectableModes) {
                ModeLabels[mode] = ObjectNames.NicifyVariableName(mode.ToString());
            }

            SectionDefinitions = BuildSectionDefinitions();
        }

        public static PlanetMeshSettings.CellColorMode DrawSelectablePopup(
            GUIContent label,
            PlanetMeshSettings.CellColorMode currentMode) {
            bool unsupported = !GridColorModeCatalog.IsUserFacingSelectable(currentMode);
            PlanetMeshSettings.CellColorMode displayedMode = unsupported
                ? GridColorModeCatalog.DefaultFallbackMode
                : currentMode;
            string selectionKey = BuildSelectionKey(label);
            if (TryConsumePendingSelection(selectionKey, out PlanetMeshSettings.CellColorMode pendingSelection) &&
                pendingSelection != displayedMode) {
                displayedMode = pendingSelection;
                GUI.changed = true;
            }

            Rect controlRect = EditorGUILayout.GetControlRect();
            controlRect = EditorGUI.PrefixLabel(controlRect, label);
            GUIContent buttonContent = new(GetModeLabel(displayedMode), label.tooltip);
            if (EditorGUI.DropdownButton(controlRect, buttonContent, FocusType.Keyboard, EditorStyles.popup)) {
                ShowGroupedMenu(controlRect, selectionKey, displayedMode);
            }

            if (unsupported) {
                EditorGUILayout.HelpBox(
                    GridColorModeCatalog.GetUnsupportedSelectionMessage(currentMode),
                    MessageType.Warning);
            }

            return displayedMode;
        }

        private static SectionDefinition[] BuildSectionDefinitions() {
            string[] orderedHeaders = {
                TectonicsAndFeaturesHeader,
                CrustAndStructureHeader,
                StrengthAndRheologyHeader,
                ThermalAndFluidsHeader,
                AnalysisAndDiagnosticsHeader,
                OtherHeader
            };

            Dictionary<string, List<PlanetMeshSettings.CellColorMode>> sectionModes = new();
            foreach (string header in orderedHeaders) {
                sectionModes[header] = new List<PlanetMeshSettings.CellColorMode>();
            }

            foreach (PlanetMeshSettings.CellColorMode mode in GetPreferredSectionOrder()) {
                if (!GridColorModeCatalog.IsUserFacingSelectable(mode)) {
                    continue;
                }

                sectionModes[ResolveSectionHeader(mode)].Add(mode);
            }

            foreach (PlanetMeshSettings.CellColorMode mode in GridColorModeCatalog.SelectableModes) {
                if (sectionModes.Values.Any(modes => modes.Contains(mode))) {
                    continue;
                }

                sectionModes[OtherHeader].Add(mode);
            }

            return orderedHeaders
                .Where(header => sectionModes[header].Count > 0)
                .Select(header => new SectionDefinition(header, sectionModes[header].ToArray()))
                .ToArray();
        }

        private static PlanetMeshSettings.CellColorMode[] GetPreferredSectionOrder() {
            return new[] {
                PlanetMeshSettings.CellColorMode.Plate,
                PlanetMeshSettings.CellColorMode.Features,
                PlanetMeshSettings.CellColorMode.Basement,
                PlanetMeshSettings.CellColorMode.ContinentalKind,
                PlanetMeshSettings.CellColorMode.CrustType,
                PlanetMeshSettings.CellColorMode.Thickness,
                PlanetMeshSettings.CellColorMode.LithosphereThickness,
                PlanetMeshSettings.CellColorMode.RigidUpperMantleThickness,
                PlanetMeshSettings.CellColorMode.Stiffness,
                PlanetMeshSettings.CellColorMode.NormalStiffness,
                PlanetMeshSettings.CellColorMode.TangentialStiffness,
                PlanetMeshSettings.CellColorMode.TensileStrength,
                PlanetMeshSettings.CellColorMode.Cohesion,
                PlanetMeshSettings.CellColorMode.FrictionCoeff,
                PlanetMeshSettings.CellColorMode.CompressYield,
                PlanetMeshSettings.CellColorMode.OceanicAge,
                PlanetMeshSettings.CellColorMode.SedimentThickness,
                PlanetMeshSettings.CellColorMode.Temperature,
                PlanetMeshSettings.CellColorMode.GeothermalGradient,
                PlanetMeshSettings.CellColorMode.Hydration,
                PlanetMeshSettings.CellColorMode.PorePressureRatio,
                PlanetMeshSettings.CellColorMode.SupercontinentBreakup,
                PlanetMeshSettings.CellColorMode.CellIndex,
                PlanetMeshSettings.CellColorMode.Debug
            };
        }

        private static string ResolveSectionHeader(PlanetMeshSettings.CellColorMode mode) {
            if (mode == PlanetMeshSettings.CellColorMode.Plate ||
                mode == PlanetMeshSettings.CellColorMode.Features ||
                mode == PlanetMeshSettings.CellColorMode.Basement ||
                mode == PlanetMeshSettings.CellColorMode.ContinentalKind ||
                mode == PlanetMeshSettings.CellColorMode.CrustType) {
                return TectonicsAndFeaturesHeader;
            }

            if (mode == PlanetMeshSettings.CellColorMode.Thickness ||
                mode == PlanetMeshSettings.CellColorMode.LithosphereThickness ||
                mode == PlanetMeshSettings.CellColorMode.RigidUpperMantleThickness ||
                mode == PlanetMeshSettings.CellColorMode.Stiffness ||
                mode == PlanetMeshSettings.CellColorMode.NormalStiffness ||
                mode == PlanetMeshSettings.CellColorMode.TangentialStiffness) {
                return CrustAndStructureHeader;
            }

            if (mode == PlanetMeshSettings.CellColorMode.TensileStrength ||
                mode == PlanetMeshSettings.CellColorMode.Cohesion ||
                mode == PlanetMeshSettings.CellColorMode.FrictionCoeff ||
                mode == PlanetMeshSettings.CellColorMode.CompressYield) {
                return StrengthAndRheologyHeader;
            }

            if (mode == PlanetMeshSettings.CellColorMode.OceanicAge ||
                mode == PlanetMeshSettings.CellColorMode.SedimentThickness ||
                mode == PlanetMeshSettings.CellColorMode.Temperature ||
                mode == PlanetMeshSettings.CellColorMode.GeothermalGradient ||
                mode == PlanetMeshSettings.CellColorMode.Hydration ||
                mode == PlanetMeshSettings.CellColorMode.PorePressureRatio) {
                return ThermalAndFluidsHeader;
            }

            if (mode == PlanetMeshSettings.CellColorMode.SupercontinentBreakup ||
                mode == PlanetMeshSettings.CellColorMode.CellIndex ||
                mode == PlanetMeshSettings.CellColorMode.Debug) {
                return AnalysisAndDiagnosticsHeader;
            }

            return OtherHeader;
        }

        private static string BuildSelectionKey(GUIContent label) {
            int windowId = EditorWindow.focusedWindow != null
                ? EditorWindow.focusedWindow.GetInstanceID()
                : 0;
            return $"{windowId}:{label.text}";
        }

        private static bool TryConsumePendingSelection(
            string selectionKey,
            out PlanetMeshSettings.CellColorMode selectedMode) {
            if (PendingSelections.TryGetValue(selectionKey, out selectedMode)) {
                PendingSelections.Remove(selectionKey);
                return true;
            }

            selectedMode = default;
            return false;
        }

        private static void ShowGroupedMenu(
            Rect buttonRect,
            string selectionKey,
            PlanetMeshSettings.CellColorMode currentMode) {
            GenericMenu menu = new();
            for (int sectionIndex = 0; sectionIndex < SectionDefinitions.Length; sectionIndex++) {
                SectionDefinition section = SectionDefinitions[sectionIndex];
                menu.AddDisabledItem(new GUIContent(section.Header));
                foreach (PlanetMeshSettings.CellColorMode mode in section.Modes) {
                    PlanetMeshSettings.CellColorMode capturedMode = mode;
                    menu.AddItem(
                        new GUIContent($"  {GetModeLabel(capturedMode)}"),
                        currentMode == capturedMode,
                        () => PendingSelections[selectionKey] = capturedMode);
                }

                if (sectionIndex < SectionDefinitions.Length - 1) {
                    menu.AddSeparator(string.Empty);
                }
            }

            Vector2 screenPosition = GUIUtility.GUIToScreenPoint(new Vector2(buttonRect.x, buttonRect.y));
            menu.DropDown(new Rect(screenPosition, buttonRect.size));
        }

        private static string GetModeLabel(PlanetMeshSettings.CellColorMode mode) {
            return ModeLabels.TryGetValue(mode, out string label)
                ? label
                : ObjectNames.NicifyVariableName(mode.ToString());
        }

        private readonly struct SectionDefinition {
            public SectionDefinition(string header, PlanetMeshSettings.CellColorMode[] modes) {
                Header = header;
                Modes = modes;
            }

            public string Header { get; }

            public PlanetMeshSettings.CellColorMode[] Modes { get; }
        }
    }
}
