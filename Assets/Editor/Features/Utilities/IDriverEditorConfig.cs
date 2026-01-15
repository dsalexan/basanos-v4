using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using UnityEngine;

namespace Basanos.Editor.Features.Utilities {
    /// <summary>
    /// Configuration interface for generic driver feature list editing.
    /// Each driver type implements this to customize list behavior.
    /// </summary>
    public interface IDriverEditorConfig<T> where T : DriverData {
        #region List Management
        
        /// <summary>Gets or creates the list of driver children from a parent feature.</summary>
        List<Feature> GetOrCreateDriverList(Feature parentFeature, FeatureType driverType);
        
        /// <summary>Creates a new default driver data with the given color index.</summary>
        T CreateDefaultDriverData(int colorIndex);
        
        /// <summary>The feature type for this driver.</summary>
        FeatureType DriverFeatureType { get; }
        
        /// <summary>Sets visibility on driver data.</summary>
        void SetVisibility(T data, bool visible);
        
        /// <summary>Sets color on driver data.</summary>
        void SetColor(T data, Color color);
        
        /// <summary>Gets visibility from driver data.</summary>
        bool GetVisibility(T data);
        
        /// <summary>Gets color from driver data.</summary>
        Color GetColor(T data);
        
        #endregion
        
        #region Display
        
        /// <summary>Display name for this driver type.</summary>
        string DriverTypeName { get; }
        
        /// <summary>Label for the add button.</summary>
        string AddButtonLabel { get; }
        
        /// <summary>Help text when no drivers exist.</summary>
        string EmptyListHelpText { get; }
        
        /// <summary>Gets display text for a driver in the list.</summary>
        string GetEntryDisplayText(T data, int index);
        
        /// <summary>Default color palette.</summary>
        Color[] DefaultColors { get; }
        
        #endregion
    }
}
