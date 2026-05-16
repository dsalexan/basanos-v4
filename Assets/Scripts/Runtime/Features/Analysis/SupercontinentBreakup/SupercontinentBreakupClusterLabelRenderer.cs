using System.Collections.Generic;

using Basanos.Runtime.Visualization;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using Basanos.Utilities.Unity;

using UnityEngine;

namespace Basanos.Runtime.Features.Analysis.SupercontinentBreakup {
    /// <summary>
    /// Draws display-only cluster annotations: numeric ids and black metric-specific direction arrows.
    /// These annotations are separate from shared surface fills because text and glyph meshes have their
    /// own projection/layering needs, but they still live under the analysis visualizer so edit/play
    /// cleanup is identical.
    /// </summary>
    public sealed class SupercontinentBreakupClusterLabelRenderer : MonoBehaviour {
        public const int LabelReferenceResolution = 4;
        private const float ShadowOffsetFraction = 0.16f;
        private const float SphereLabelLiftFraction = 0.006f;
        private const float MapLabelDepthLiftMultiplier = 0.50f;
        public const double ClusterDirectionArrowReferenceCellLengths = 3.0d;
        private const float ClusterDirectionArrowWidthFractionOfGlyphHeight = 0.14f;

        private static readonly Color MainTextColor = Color.white;
        private static readonly Color ShadowTextColor = new(0f, 0f, 0f, 0.82f);
        private static readonly Color ClusterDirectionArrowColor = Color.black;

        private readonly List<Mesh> _ownedMeshes = new();
        private readonly List<Material> _ownedMaterials = new();

        public void Render(
            AnalysisRun<SupercontinentBreakupAnalysisSettings, SupercontinentBreakupAnalysisResult> run,
            SupercontinentBreakupVisualizationOptions options,
            AnalysisVisualizationContext context) {
            Clear();

            if ((options?.ShowClusterNumberLabels != true &&
                 options?.ShowClusterDirectionArrows != true) ||
                !HasAvailableClusterResult(run?.Result?.ClusterResult)) {
                return;
            }

            VisualizationContext visualization = context.Visualization;
            Dual dual = context.Resolution > 0 ? Builder.GetOrBuild(context.Resolution) : null;
            IReadOnlyList<SupercontinentBreakupClusterMembership> memberships = run.Result.ClusterResult.Memberships;
            if (dual?.Cells == null || memberships == null || memberships.Count == 0) {
                return;
            }

            float targetGlyphHeight = ResolveReferenceCellCharacterSize(visualization.SphereRadius);
            MeshIndices arrowIndices = new() {
                Vertices = new List<Vector3>(),
                Triangles = new List<int>(),
                Normals = new List<Vector3>()
            };
            List<Color> arrowColors = new();
            double arrowAngleRadians =
                Dual.ApproximateEdgeLength(LabelReferenceResolution) *
                ClusterDirectionArrowReferenceCellLengths;
            float arrowLineWidth =
                Mathf.Max(0.001f, targetGlyphHeight * ClusterDirectionArrowWidthFractionOfGlyphHeight);

            for (int index = 0; index < memberships.Count; index++) {
                SupercontinentBreakupClusterMembership membership = memberships[index];
                if (!TryResolveClusterAnchor(dual, membership, out Double3 anchor)) {
                    continue;
                }

                if (options.ShowClusterDirectionArrows &&
                    TryResolveClusterDirection(
                        dual,
                        membership,
                        anchor,
                        out Double3 clusterDirection)) {
                    SupercontinentBreakupArrowGlyphRenderer.AppendSurfaceArrow(
                        arrowIndices,
                        arrowColors,
                        visualization,
                        anchor,
                        clusterDirection,
                        arrowAngleRadians,
                        arrowLineWidth,
                        ClusterDirectionArrowColor);
                }

                if (options.ShowClusterNumberLabels) {
                    Vector3 position = ResolveLabelPosition(anchor, visualization);
                    Quaternion rotation = ResolveLabelRotation(position, visualization);
                    CreateClusterLabel(membership.ClusterId, position, rotation, visualization.SphereRadius);
                }
            }

            if (options.ShowClusterDirectionArrows) {
                CreateClusterDirectionArrowMesh(arrowIndices, arrowColors);
            }
        }

        public void Clear() {
            for (int index = transform.childCount - 1; index >= 0; index--) {
                Transform child = transform.GetChild(index);
                if (Application.isPlaying) {
                    Destroy(child.gameObject);
                } else {
                    DestroyImmediate(child.gameObject);
                }
            }

            DestroyOwnedObjects(_ownedMeshes);
            DestroyOwnedObjects(_ownedMaterials);
        }

        private static bool HasAvailableClusterResult(SupercontinentBreakupClusterResult clusterResult) {
            if (clusterResult?.Memberships == null || clusterResult.Memberships.Count == 0) {
                return false;
            }

            return clusterResult.Status == SupercontinentBreakupClusterDerivationStatus.Derived ||
                   clusterResult.Status == SupercontinentBreakupClusterDerivationStatus.DerivedFromCachedField;
        }

        private static bool TryResolveClusterAnchor(
            Dual dual,
            SupercontinentBreakupClusterMembership membership,
            out Double3 anchor) {
            anchor = Double3.zero;
            if (dual?.Cells == null || membership?.CellIndices == null || membership.CellIndices.Count == 0) {
                return false;
            }

            // Cluster ids can represent many cells, so the label anchor uses a normalized mean direction
            // as a stable representative point. If a cluster wraps far enough for the mean to cancel, the
            // first valid member cell gives a deterministic fallback instead of inventing a flat centroid.
            Double3 sum = Double3.zero;
            int validCount = 0;
            int fallbackCellIndex = -1;
            for (int index = 0; index < membership.CellIndices.Count; index++) {
                int cellIndex = membership.CellIndices[index];
                if (cellIndex < 0 || cellIndex >= dual.Cells.Length) {
                    continue;
                }

                Double3 centre = dual.Cells[cellIndex].Centre.normalized;
                sum += centre;
                validCount++;
                if (fallbackCellIndex < 0) {
                    fallbackCellIndex = cellIndex;
                }
            }

            if (validCount == 0 || fallbackCellIndex < 0) {
                return false;
            }

            anchor = sum.sqrMagnitude > Double3.kEpsilon
                ? sum.normalized
                : dual.Cells[fallbackCellIndex].Centre.normalized;
            return anchor.sqrMagnitude > Double3.kEpsilon;
        }

        private static bool TryResolveClusterDirection(
            Dual dual,
            SupercontinentBreakupClusterMembership membership,
            Double3 anchor,
            out Double3 tangentDirection) {
            tangentDirection = Double3.zero;
            if (dual?.Cells == null ||
                membership?.CellIndices == null ||
                membership.CellIndices.Count == 0 ||
                anchor.sqrMagnitude <= Double3.kEpsilon) {
                return false;
            }

            Double3 normalizedAnchor = anchor.normalized;
            Double3 direction;
            if (membership.HasFittedEulerPole &&
                membership.FittedEulerPoleDirection.sqrMagnitude > Double3.kEpsilon) {
                // Fitted-pole clusters sample the same angular-velocity model at the rendered label
                // anchor, so the glyph reads as the expected local direction from Omega x anchor.
                direction = Double3.Cross(membership.FittedEulerPoleDirection.normalized, normalizedAnchor);
            } else {
                // Spherical Flow Coherence clusters have no rigid-motion pole. Their arrow uses the
                // representative direction already transported into the cluster anchor tangent frame by
                // the derivation, preserving the smooth direction-field interpretation.
                direction = membership.RepresentativeMotionDirection;
            }

            direction = Rotation.ProjectOntoTangent(direction, normalizedAnchor);
            if (direction.sqrMagnitude <= Double3.kEpsilon) {
                return false;
            }

            tangentDirection = direction.normalized;
            return true;
        }

        private static Vector3 ResolveLabelPosition(Double3 anchor, VisualizationContext visualization) {
            Vector3 position = VisualizationService.ProjectDirectionToWorld(
                visualization,
                anchor,
                VisualizationLayer.Analysis);
            if (visualization.IsMollweide) {
                // In Mollweide map space the viewer-facing side is negative Z, so labels move slightly
                // more negative than the shared analysis layer to stay above fills and border bands.
                position.z -= visualization.MapLayerDepthStep * MapLabelDepthLiftMultiplier;
                return position;
            }

            return position.normalized *
                   (position.magnitude + (visualization.SphereRadius * SphereLabelLiftFraction));
        }

        private static Quaternion ResolveLabelRotation(Vector3 position, VisualizationContext visualization) {
            if (visualization.IsMollweide) {
                return Quaternion.identity;
            }

            Vector3 outward = position.sqrMagnitude > Mathf.Epsilon
                ? position.normalized
                : Vector3.forward;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, outward);
            if (up.sqrMagnitude <= Mathf.Epsilon) {
                up = Vector3.ProjectOnPlane(Vector3.right, outward);
            }

            // Unity TextMesh front faces local -Z in the default scene-camera convention, so local +Z
            // points inward on the sphere and the visible text face points outward from the surface.
            return Quaternion.LookRotation(-outward, up.normalized);
        }

        private void CreateClusterLabel(int clusterId, Vector3 position, Quaternion rotation, float sphereRadius) {
            string label = clusterId.ToString();
            float targetGlyphHeight = ResolveReferenceCellCharacterSize(sphereRadius);
            GameObject labelObject = new($"ClusterLabel_{clusterId}");
            labelObject.transform.SetParent(transform, false);
            labelObject.transform.SetPositionAndRotation(position, rotation);

            TextMesh shadow = CreateTextLayer(
                labelObject.transform,
                label,
                targetGlyphHeight,
                new Vector3(targetGlyphHeight * ShadowOffsetFraction, -targetGlyphHeight * ShadowOffsetFraction, 0f),
                ShadowTextColor,
                $"ClusterLabelShadow_{clusterId}",
                0);
            TextMesh main = CreateTextLayer(
                labelObject.transform,
                label,
                targetGlyphHeight,
                Vector3.zero,
                MainTextColor,
                $"ClusterLabelText_{clusterId}",
                1);
            FitTextLayerHeight(shadow, targetGlyphHeight);
            FitTextLayerHeight(main, targetGlyphHeight);
        }

        private void CreateClusterDirectionArrowMesh(MeshIndices indices, List<Color> colors) {
            if (indices.Vertices == null ||
                indices.Vertices.Count == 0 ||
                indices.Triangles == null ||
                indices.Triangles.Count == 0) {
                return;
            }

            GameObject arrowObject = new("ClusterDirectionArrows");
            arrowObject.transform.SetParent(transform, false);

            Mesh mesh = new() {
                name = "SupercontinentBreakupClusterDirectionArrows_Mesh"
            };
            _ownedMeshes.Add(mesh);
            if (indices.Vertices.Count > ushort.MaxValue) {
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }

            mesh.SetVertices(indices.Vertices);
            mesh.SetTriangles(indices.Triangles, 0);
            mesh.SetNormals(indices.Normals);
            mesh.SetColors(colors);
            mesh.RecalculateBounds();

            MeshFilter meshFilter = arrowObject.AddComponent<MeshFilter>();
            MeshRenderer meshRenderer = arrowObject.AddComponent<MeshRenderer>();
            meshFilter.sharedMesh = mesh;

            Material material = new(MaterialUtils.GetSpriteMaterial()) {
                name = "SupercontinentBreakupClusterDirectionArrows_Material",
                color = Color.white
            };
            _ownedMaterials.Add(material);
            MaterialUtils.EnableTransparency(material);
            meshRenderer.sharedMaterial = material;
            meshRenderer.sortingOrder = -1;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }

        private static float ResolveReferenceCellCharacterSize(float sphereRadius) {
            int totalCellCount = Dual.NumberOfCells(LabelReferenceResolution);
            if (totalCellCount <= 0 || sphereRadius <= Mathf.Epsilon) {
                return 0.01f;
            }

            // The measured glyph height is later fitted to this target; TextMesh.characterSize alone is
            // font-dependent and can make numeric labels much larger than the intended resolution-4 cell
            // reference.
            return Mathf.Max(0.01f, (float)(Dual.ApproximateEdgeLength(LabelReferenceResolution) * sphereRadius));
        }

        private static TextMesh CreateTextLayer(
            Transform parent,
            string label,
            float characterSize,
            Vector3 localOffset,
            Color color,
            string objectName,
            int sortingOrder) {
            GameObject textObject = new(objectName);
            textObject.transform.SetParent(parent, false);
            textObject.transform.localPosition = localOffset;
            textObject.transform.localRotation = Quaternion.identity;

            TextMesh textMesh = textObject.AddComponent<TextMesh>();
            textMesh.text = label;
            textMesh.anchor = TextAnchor.MiddleCenter;
            textMesh.alignment = TextAlignment.Center;
            textMesh.characterSize = characterSize;
            textMesh.fontSize = 96;
            textMesh.color = color;

            if (!textObject.TryGetComponent(out MeshRenderer meshRenderer) || meshRenderer == null) {
                meshRenderer = textObject.AddComponent<MeshRenderer>();
            }

            if (textMesh.font != null && meshRenderer.sharedMaterial == null) {
                meshRenderer.sharedMaterial = textMesh.font.material;
            }

            meshRenderer.sortingOrder = sortingOrder;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            return textMesh;
        }

        private static void FitTextLayerHeight(TextMesh textMesh, float targetGlyphHeight) {
            if (textMesh == null || targetGlyphHeight <= Mathf.Epsilon) {
                return;
            }

            MeshRenderer meshRenderer = textMesh.GetComponent<MeshRenderer>();
            float measuredHeight = meshRenderer != null ? meshRenderer.bounds.size.y : 0f;

            if (measuredHeight <= Mathf.Epsilon) {
                return;
            }

            // Fit the actual rendered glyph height, not the font's abstract character size. This keeps a
            // single digit visually comparable to one resolution-4 cell in both edit and play overlays.
            float scale = targetGlyphHeight / measuredHeight;
            textMesh.transform.localScale = new Vector3(scale, scale, scale);
        }

        private static void DestroyOwnedObjects<T>(List<T> objects) where T : Object {
            if (objects == null) {
                return;
            }

            for (int index = objects.Count - 1; index >= 0; index--) {
                T ownedObject = objects[index];
                if (ownedObject == null) {
                    continue;
                }

                if (Application.isPlaying) {
                    Destroy(ownedObject);
                } else {
                    DestroyImmediate(ownedObject);
                }
            }

            objects.Clear();
        }
    }
}
