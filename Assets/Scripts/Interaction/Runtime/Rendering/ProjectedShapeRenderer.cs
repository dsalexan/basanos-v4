using System;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Projection;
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
        [Tooltip("Interaction settings for projection configuration.")]
        [SerializeField] protected InteractionSettings settings;

        [Header("Appearance")]
        [Tooltip("Color of the shape outline.")]
        [SerializeField] protected Color color = new Color(1f, 1f, 1f, 0.85f);

        [Tooltip("Width of the line.")]
        [SerializeField] protected float lineWidth = 2f;

        [Tooltip("2D Z offset for the rendered geometry (negative = in front).")]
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
        /// Gets the sphere radius from settings.
        /// </summary>
        protected float GetRadius() => settings != null ? settings.GetRadius() : 100f;

        /// <summary>
        /// Gets the projection type from settings.
        /// </summary>
        protected SphereProjectionType GetProjectionType() => settings != null ? settings.ProjectionType : SphereProjectionType.Mollweide;

        /// <summary>
        /// Gets the central meridian offset in degrees from settings.
        /// </summary>
        protected double GetCentralMeridianOffset() => settings != null ? settings.CentralMeridianOffset : 0d;

        /// <summary>
        /// Builds ProjectionOptions from current settings.
        /// </summary>
        protected ProjectionOptions GetProjectionOptions() => new ProjectionOptions {
            CentralMeridianOffset = GetCentralMeridianOffset() * Double3.Deg2Rad
        };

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

