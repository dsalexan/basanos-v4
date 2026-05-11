using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics.Renderer.Drivers;
using Basanos.Runtime.Visualization;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using Basanos.Utilities.Unity;
using Basanos.Utilities.Utilities.Unity;
using UnityEngine;
using UnityEngine.UIElements;

namespace Basanos.Runtime.Features.Kinematics.Renderer {
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class VelocityArrowsBuilder : MeshBuilder {
        private const float ArrowHeadSizeModifier = 0.52f;
        private const float ArcArrowHeadLengthFactor = 3.0f * ArrowHeadSizeModifier;
        private const float ArrowHeadWidthFactor2D = 2.0f * ArrowHeadSizeModifier;
        private const float ArrowHeadLengthFactor3D = 5.0f * ArrowHeadSizeModifier;
        private const float ArrowHeadWidthFactor3D = 3.5f * ArrowHeadSizeModifier;
        private const float MollweideArrowMapZ = -0.18f;

        private VisualizationContext _visualizationContext;
        private List<ArcArrowDefinition> _arcArrowDefinitions;

        public void Build(VisualizationContext visualizationContext, List<ArcArrowDefinition> arcArrowDefinitions, Color color) {
            _visualizationContext = visualizationContext;
            _arcArrowDefinitions = arcArrowDefinitions;

            BuildMesh();
            AssignMaterials(color);
        }

        public void Build(VisualizationContext visualizationContext, ArcArrowDefinition arcArrowDefinition, Color color) {
            Build(visualizationContext, new List<ArcArrowDefinition> { arcArrowDefinition }, color);
        }

        public void BuildMesh() {
            transform.localPosition = Vector3.zero;

            if (!TryEnsureRenderComponents(out MeshFilter meshFilter, out _)) {
                return;
            }

            var mesh = CreateMesh("VelocityArrows_Mesh");
            meshFilter.sharedMesh = mesh;

            var indices = new MeshIndices {
                Vertices = new List<Vector3>(),
                Triangles = new List<int>(),
                Normals = new List<Vector3>()
            };

            foreach (ArcArrowDefinition definition in _arcArrowDefinitions) {
                if (_visualizationContext.IsSphere) {
                    BuildMesh3DArcArrow(indices, definition);
                } else {
                    BuildMesh2DArcArrow(indices, definition);
                }
            }

            mesh.Clear();
            mesh.SetVertices(indices.Vertices);
            mesh.SetTriangles(indices.Triangles, 0);
            mesh.SetNormals(indices.Normals);
            mesh.RecalculateBounds();
        }

        public void AssignMaterials(Color color) {
            if (!TryEnsureRenderComponents(out _, out MeshRenderer meshRenderer)) {
                return;
            }

            var mat = CreateMaterial("VelocityArrows_Material", MaterialUtils.GetUnlitMaterial());
            mat.color = color;
            if (color.a < 1.0f) {
                MaterialUtils.EnableTransparency(mat);
            }

            meshRenderer.sharedMaterial = mat;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.enabled = true;
        }

        private bool TryEnsureRenderComponents(out MeshFilter meshFilter, out MeshRenderer meshRenderer) {
            meshFilter = null;
            meshRenderer = null;

            if (this == null || gameObject == null) {
                return false;
            }

            try {
                if (!TryGetComponent(out meshFilter) || meshFilter == null) {
                    meshFilter = gameObject.AddComponent<MeshFilter>();
                }

                if (!TryGetComponent(out meshRenderer) || meshRenderer == null) {
                    meshRenderer = gameObject.AddComponent<MeshRenderer>();
                }
            } catch (MissingComponentException) {
                return false;
            }

            return meshFilter != null && meshRenderer != null;
        }

        private void BuildMesh3DArcArrow(MeshIndices indices, ArcArrowDefinition definition) {
            CalculateArcPath(definition, out Double3 anchor, out Double3 endPoint, out Double3 pole, out float sphereAngle, definition.Length);

            float arrowHeadLength = ResolveArrowHeadLength(definition);

            Vector3 tipPoint = endPoint.ToVector3() * definition.Radius;
            Vector3 tangentDirection = Double3.Cross(pole, endPoint).normalized.ToVector3();
            Vector3 baseCenter = tipPoint - tangentDirection * arrowHeadLength;

            Double3 shaftEndPoint = new(baseCenter.normalized);
            double dotAnchorEnd = Double3.Dot(anchor.normalized, shaftEndPoint.normalized);
            dotAnchorEnd = Math.Clamp(dotAnchorEnd, -1.0, 1.0);
            double angleToShaftEnd = Math.Acos(dotAnchorEnd);

            Double3 crossCheck = Double3.Cross(anchor, shaftEndPoint);
            if (Double3.Dot(crossCheck, pole) < 0) {
                angleToShaftEnd = -angleToShaftEnd;
            }

            if (Math.Abs(angleToShaftEnd) > 1e-6) {
                MeshBuildingUtils.BuildArc(
                    indices,
                    anchor.ToVector3(),
                    pole.ToVector3(),
                    (float)angleToShaftEnd,
                    definition.Radius,
                    definition.LineWidth,
                    definition.Segments);
            }

            BuildArrowHead(indices, definition, endPoint, tangentDirection, projectToSphere: true);
        }

        private void BuildMesh2DArcArrow(MeshIndices indices, ArcArrowDefinition definition) {
            CalculateArcPath(definition, out Double3 anchor, out Double3 endPoint, out Double3 pole, out float sphereAngle, definition.Length);

            float arrowHeadLength = ResolveArrowHeadLength(definition);
            float arrowHeadWidth = definition.LineWidth * ArrowHeadWidthFactor2D;

            Vector2 fullEnd2D = VisualizationService.ProjectDirectionToMap(_visualizationContext, endPoint) * definition.Radius;
            Double3 justBefore = Rotation.RotateAroundAxis(anchor, pole, sphereAngle - (0.01 * Math.Sign(sphereAngle)));
            Vector2 p1 = VisualizationService.ProjectDirectionToMap(_visualizationContext, justBefore) * definition.Radius;
            Vector2 direction2D = (fullEnd2D - p1).normalized;
            Vector2 perp2D = new(-direction2D.y, direction2D.x);

            Vector3 tipPoint = ProjectMollweideArrowPoint(fullEnd2D);
            Vector3 baseCenter = tipPoint - new Vector3(direction2D.x, direction2D.y, 0f) * arrowHeadLength;

            float baseCenterDistance = Vector2.Distance(new Vector2(baseCenter.x, baseCenter.y), fullEnd2D);
            float arcReduction = baseCenterDistance / definition.Radius;
            float shortenedSphereAngle = sphereAngle - (arcReduction * Math.Sign(sphereAngle));

            int segments = definition.Segments;
            if (Math.Abs(shortenedSphereAngle) > 1e-6f) {
                for (int i = 0; i < segments; i++) {
                    float t0 = (float)i / segments;
                    float t1 = (float)(i + 1) / segments;

                    Double3 point0 = Rotation.RotateAroundAxis(anchor, pole, shortenedSphereAngle * t0);
                    Double3 point1 = Rotation.RotateAroundAxis(anchor, pole, shortenedSphereAngle * t1);

                    Vector3 world0 = ProjectMollweideArrowPoint(point0);
                    Vector3 world1 = ProjectMollweideArrowPoint(point1);
                    BuildFlatRibbon2D(indices, world0, world1, definition.LineWidth);
                }
            }

            Vector3 baseLeft = baseCenter + new Vector3(perp2D.x, perp2D.y, 0f) * arrowHeadWidth * 0.5f;
            Vector3 baseRight = baseCenter - new Vector3(perp2D.x, perp2D.y, 0f) * arrowHeadWidth * 0.5f;

            MeshBuildingUtils.BuildTriangle(indices, tipPoint, baseRight, baseLeft);
        }

        private static void CalculateArcPath(
            ArcArrowDefinition definition,
            out Double3 anchor,
            out Double3 endPoint,
            out Double3 pole,
            out float sphereRotationAngle,
            double arcDistance) {
            pole = definition.Axis.normalized;
            Double3 center = definition.Anchor.normalized;

            double sinRho = Double3.Cross(pole, center).magnitude;
            if (sinRho < 0.001) {
                anchor = center;
                endPoint = center;
                sphereRotationAngle = 0f;
                return;
            }

            if (definition.Alignment == Align.Center) {
                float totalAngle = (float)(definition.Length / sinRho);
                anchor = Rotation.RotateAroundAxis(center, pole, -totalAngle * 0.5f);
            } else {
                anchor = center;
            }

            sphereRotationAngle = (float)(arcDistance / sinRho);
            endPoint = Rotation.RotateAroundAxis(anchor, pole, sphereRotationAngle);
        }

        private static void BuildFlatRibbon2D(MeshIndices indices, Vector3 start, Vector3 end, float lineWidth) {
            Vector3 delta = end - start;
            if (delta.sqrMagnitude <= Mathf.Epsilon) {
                return;
            }

            Vector3 direction = delta.normalized;
            Vector3 perpendicular = new(-direction.y, direction.x, 0f);
            Vector3 offset = perpendicular * (lineWidth * 0.5f);
            Vector3 normal = Vector3.back;
            int baseIndex = indices.Vertices.Count;

            indices.Vertices.Add(start + offset);
            indices.Vertices.Add(start - offset);
            indices.Vertices.Add(end + offset);
            indices.Vertices.Add(end - offset);
            indices.Normals.Add(normal);
            indices.Normals.Add(normal);
            indices.Normals.Add(normal);
            indices.Normals.Add(normal);
            indices.Triangles.Add(baseIndex);
            indices.Triangles.Add(baseIndex + 2);
            indices.Triangles.Add(baseIndex + 1);
            indices.Triangles.Add(baseIndex + 1);
            indices.Triangles.Add(baseIndex + 2);
            indices.Triangles.Add(baseIndex + 3);
        }

        private static void BuildArrowHead(
            MeshIndices indices,
            ArcArrowDefinition definition,
            Double3 endPoint,
            Vector3 tangentDirection,
            bool projectToSphere) {
            Vector3 widthDir = Vector3.Cross(endPoint.ToVector3(), tangentDirection).normalized;

            float arrowHeadLength = ResolveArrowHeadLength(definition);
            float arrowHeadWidth = definition.LineWidth * ArrowHeadWidthFactor3D;

            Vector3 tipPoint = endPoint.ToVector3() * definition.Radius;
            Vector3 baseCenter = tipPoint - tangentDirection * arrowHeadLength;
            Vector3 baseLeft = baseCenter + widthDir * arrowHeadWidth * 0.5f;
            Vector3 baseRight = baseCenter - widthDir * arrowHeadWidth * 0.5f;

            if (projectToSphere) {
                baseLeft = baseLeft.normalized * definition.Radius;
                baseRight = baseRight.normalized * definition.Radius;
            }

            MeshBuildingUtils.BuildTriangle(indices, tipPoint, baseRight, baseLeft);
        }

        private static float ResolveArrowHeadLength(ArcArrowDefinition definition) {
            float requestedLength = definition.LineWidth * ArcArrowHeadLengthFactor;
            float totalArcLength = (float)(Math.Abs(definition.Length) * definition.Radius);
            if (totalArcLength <= Mathf.Epsilon) {
                return requestedLength;
            }

            return Mathf.Min(requestedLength, totalArcLength * 0.34f);
        }

        private Vector3 ProjectMollweideArrowPoint(Double3 direction) {
            Vector3 projected = VisualizationService.ProjectDirectionToWorld(
                _visualizationContext,
                direction,
                VisualizationLayer.Analysis);
            projected.z = MollweideArrowMapZ;
            return projected;
        }

        private static Vector3 ProjectMollweideArrowPoint(Vector2 mapPoint) {
            return new Vector3(mapPoint.x, mapPoint.y, MollweideArrowMapZ);
        }
    }
}
