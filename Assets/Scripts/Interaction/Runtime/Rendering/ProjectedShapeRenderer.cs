using System;
using Basanos.Runtime.Visualization;
using Basanos.Utilities.Mathematics;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Basanos.Interaction.Runtime.Rendering {
    /// <summary>
    /// Abstract base class for renderers that draw shapes on the sphere in Mollweide or 3D projection.
    /// Provides shared configuration, projection helpers, and lifecycle management.
    /// </summary>
    public abstract class ProjectedShapeRenderer : MonoBehaviour {
        #region Fields

        [Header("References")]
        [Tooltip("Interaction settings for interaction-specific configuration.")]
        [SerializeField] protected InteractionSettings settings;

        [Header("Appearance")]
        [Tooltip("Color of the shape outline.")]
        [SerializeField] protected Color color = new Color(1f, 1f, 1f, 0.85f);

        [Tooltip("Width of the line.")]
        [SerializeField] protected float lineWidth = 2f;

        [Tooltip("Legacy local 2D Z offset. Do not use this to define Mollweide facing; the projected map is treated as viewed from -Z, so viewer-facing lifts belong on negative Z.")]
        [SerializeField] protected float zOffset = -0.00125f;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the interaction settings.
        /// </summary>
        public InteractionSettings Settings {
            get => settings;
            set => settings = value;
        }

        /// <summary>
        /// Gets or sets the shape color.
        /// </summary>
        public Color Color {
            get => color;
            set {
                color = value;
                OnColorChanged();
            }
        }

        /// <summary>
        /// Gets or sets the line width.
        /// </summary>
        public float LineWidth {
            get => lineWidth;
            set {
                lineWidth = value;
                OnLineWidthChanged();
            }
        }

        #endregion

        #region Protected Helpers

        /// <summary>
        /// Gets the authoritative visualization context.
        /// </summary>
        protected VisualizationContext GetVisualizationContext() => VisualizationService.GetCurrentContext();

        /// <summary>
        /// Gets the authoritative base sphere radius from visualization state.
        /// </summary>
        protected float GetBaseSphereRadius() => GetVisualizationContext().SphereRadius;

        /// <summary>
        /// Gets the render radius for the interaction preview layer in Orthographic 3D.
        /// </summary>
        protected float GetLayerSphereRadius() => VisualizationService.GetLayerSphereRadius(VisualizationLayer.InteractionPreview);

        /// <summary>
        /// Gets the render depth for the interaction preview layer in Mollweide.
        /// </summary>
        protected float GetLayerMapDepth() => VisualizationService.GetLayerMapDepth(VisualizationLayer.InteractionPreview);

        /// <summary>
        /// Called when the color property changes. Override to update renderer state.
        /// </summary>
        protected virtual void OnColorChanged() { }

        /// <summary>
        /// Called when the line width property changes. Override to update renderer state.
        /// </summary>
        protected virtual void OnLineWidthChanged() { }

        /// <summary>
        /// Safely destroys a Unity object in editor or runtime.
        /// </summary>
        protected static void SafeDestroy(UnityEngine.Object obj) {
            if (obj == null) return;
#if UNITY_EDITOR
            if (!Application.isPlaying) {
                DestroyImmediate(obj);
                return;
            }
#endif
            Destroy(obj);
        }

        #endregion

        #region Abstract Methods

        /// <summary>
        /// Hides the rendered shape.
        /// </summary>
        public abstract void Hide();

        /// <summary>
        /// Cleans up any resources created by the renderer.
        /// </summary>
        protected abstract void Cleanup();

        #endregion

        #region Unity Lifecycle

        protected virtual void OnDestroy() => Cleanup();

        #endregion
    }
}
