using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics;
using Basanos.Runtime.Features.Kinematics.Renderer.Drivers;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Projection;
using Basanos.Utilities.Spherical;
using Basanos.Utilities.Unity;
using Basanos.Utilities.Utilities.Unity;
using UnityEngine;
using UnityEngine.UIElements;

namespace Basanos.Runtime.Features.Kinematics.Renderer {
    public class VelocityArrowsBuilder : MeshBuilder {
        #region Constants
        
        private const float K_ARROW_HEAD_SIZE_MODIFIER = 0.75f;
        
        // Arc arrow parameters (relative to LineWidth)
        private const float K_ARC_ARROW_HEAD_LENGTH_FACTOR = 3.0f * K_ARROW_HEAD_SIZE_MODIFIER;
        private const float K_2D_ARROW_HEAD_WIDTH_FACTOR = 2.0f * K_ARROW_HEAD_SIZE_MODIFIER;
        
        // 3D Arrow head parameters (for BuildArrowHead, relative to LineWidth)
        private const float K_3D_ARROW_HEAD_LENGTH_FACTOR = 5.0f * K_ARROW_HEAD_SIZE_MODIFIER;
        private const float K_3D_ARROW_HEAD_WIDTH_FACTOR = 3.5f * K_ARROW_HEAD_SIZE_MODIFIER;

        #endregion

        private PlanetProjectionDefinition _planetProjectionDefinition;
        private List<ArcArrowDefinition> _arcArrowDefinitions;
        
        /// <summary>
        /// Builds velocity arrows from a list of arc definitions into a single mesh.
        /// </summary>
        public void Build(PlanetProjectionDefinition planetProjectionDefinition, List<ArcArrowDefinition> arcArrowDefinitions, Color color) {
            _planetProjectionDefinition = planetProjectionDefinition;
            _arcArrowDefinitions = arcArrowDefinitions;
            
            BuildMesh();
            AssignMaterials(color);
        }

        /// <summary>
        /// Legacy single-arrow build method for backwards compatibility.
        /// </summary>
        public void Build(PlanetProjectionDefinition planetProjectionDefinition, ArcArrowDefinition arcArrowDefinition, Color color) {
            Build(planetProjectionDefinition, new List<ArcArrowDefinition> { arcArrowDefinition }, color);
        }

        public void BuildMesh() {
            var meshFilter = gameObject.GetComponent<MeshFilter>();
            if (meshFilter == null) meshFilter = gameObject.AddComponent<MeshFilter>();
            
            var mesh = CreateMesh("VelocityArrows_Mesh");
            meshFilter.mesh = mesh;
            
            var indices = new MeshIndices {
                Vertices = new List<Vector3>(),
                Triangles = new List<int>(),
                Normals = new List<Vector3>()
            };

            // Build all arrows into the same mesh
            foreach (var definition in _arcArrowDefinitions) {
                if (_planetProjectionDefinition.Projection == SphereProjectionType.Orthographic3D) {
                    BuildMesh_3DArcArrow(indices, definition);
                } else {
                    BuildMesh_2DArcArrow(indices, definition);
                }
            }
            
            mesh.Clear();
            mesh.SetVertices(indices.Vertices);
            mesh.SetTriangles(indices.Triangles, 0);
            mesh.SetNormals(indices.Normals);
            mesh.RecalculateBounds();
        }

        public void AssignMaterials(Color color) {
            var meshRenderer = gameObject.GetComponent<MeshRenderer>();
            if (meshRenderer == null) meshRenderer = gameObject.AddComponent<MeshRenderer>();
            
            var mat = CreateMaterial("VelocityArrows_Material", MaterialUtils.GetUnlitMaterial());
            mat.color = color;
            
            // Enable transparency if alpha < 1
            if (color.a < 1.0f) MaterialUtils.EnableTransparency(mat);
            
            meshRenderer.sharedMaterial = mat;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.enabled = true;
        }

        private void BuildMesh_3DArcArrow(MeshIndices indices, ArcArrowDefinition definition) {
            CalculateArcPath(definition, out Double3 anchor, out Double3 endPoint, out Double3 pole, out float sphereAngle, definition.Length);
            
            // Calculate arrow head parameters
            float arrowHeadLength = definition.LineWidth * K_ARC_ARROW_HEAD_LENGTH_FACTOR;
            
            // Calculate the arrow head base position by pulling back from the tip along the tangent
            Vector3 tipPoint = endPoint.ToVector3() * definition.Radius;
            Vector3 tangentDirection = Double3.Cross(pole, endPoint).normalized.ToVector3();
            Vector3 baseCenter = tipPoint - tangentDirection * arrowHeadLength;
            
            // Project base center back to sphere to get the arc endpoint for the shaft
            Double3 shaftEndPoint = new Double3(baseCenter.normalized);
            
            // Calculate the arc distance from anchor to shaft end point
            // Use angle between anchor and shaftEndPoint around the pole
            double dotAnchorEnd = Double3.Dot(anchor.normalized, shaftEndPoint.normalized);
            dotAnchorEnd = Math.Clamp(dotAnchorEnd, -1.0, 1.0);
            double angleToShaftEnd = Math.Acos(dotAnchorEnd);
            
            // Account for direction (use cross product to determine sign)
            Double3 crossCheck = Double3.Cross(anchor, shaftEndPoint);
            if (Double3.Dot(crossCheck, pole) < 0)
                angleToShaftEnd = -angleToShaftEnd;
            
            // 1. Build shaft arc from anchor to arrow head base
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
            
            // 2. Build arrow head at the full end point
            BuildArrowHead(indices, definition, endPoint, tangentDirection, pole, projectToSphere: true);
        }

        private void BuildMesh_2DArcArrow(MeshIndices indices, ArcArrowDefinition definition) {
            CalculateArcPath(definition, out Double3 anchor, out Double3 endPoint, out Double3 pole, out float sphereAngle, definition.Length);
            
            float arrowHeadLength = definition.LineWidth * K_ARC_ARROW_HEAD_LENGTH_FACTOR;
            float arrowHeadWidth = definition.LineWidth * K_2D_ARROW_HEAD_WIDTH_FACTOR;
            
            // Calculate arrow head in 2D
            Vector2 fullEnd2D = Mollweide.Project(endPoint) * definition.Radius;
            Double3 justBefore = Rotation.RotateAroundAxis(anchor, pole, sphereAngle - 0.01 * Math.Sign(sphereAngle));
            Vector2 p1 = Mollweide.Project(justBefore) * definition.Radius;
            Vector2 p2 = fullEnd2D;
            Vector2 direction2D = (p2 - p1).normalized;
            Vector2 perp2D = new Vector2(-direction2D.y, direction2D.x);
            
            Vector3 tipPoint = new Vector3(fullEnd2D.x, fullEnd2D.y, 0);
            Vector3 baseCenter = tipPoint - new Vector3(direction2D.x, direction2D.y, 0) * arrowHeadLength;
            
            // Calculate shortened arc that ends at arrow head base
            // Find the 3D point that projects to the base center in 2D
            // Approximate by calculating the arc length reduction
            float baseCenterDistance = Vector2.Distance(new Vector2(baseCenter.x, baseCenter.y), fullEnd2D);
            float arcReduction = baseCenterDistance / definition.Radius;
            float shortenedSphereAngle = sphereAngle - arcReduction * Math.Sign(sphereAngle);
            
            // For 2D, we build the arc by sampling points along the trajectory
            int segments = definition.Segments;
            if (Math.Abs(shortenedSphereAngle) > 1e-6) {
                for (int i = 0; i < segments; i++) {
                    float t0 = (float)i / segments;
                    float t1 = (float)(i + 1) / segments;
                    
                    Double3 _p0 = Rotation.RotateAroundAxis(anchor, pole, shortenedSphereAngle * t0);
                    Double3 _p1 = Rotation.RotateAroundAxis(anchor, pole, shortenedSphereAngle * t1);
                    
                    Vector2 v0 = Mollweide.Project(_p0) * definition.Radius;
                    Vector2 v1 = Mollweide.Project(_p1) * definition.Radius;
                    
                    MeshBuildingUtils.BuildGreatArc(indices, v0, v1, 1f, definition.LineWidth, 1);
                }
            }

            // Build arrowhead
            Vector3 baseLeft = baseCenter + new Vector3(perp2D.x, perp2D.y, 0) * arrowHeadWidth * 0.5f;
            Vector3 baseRight = baseCenter - new Vector3(perp2D.x, perp2D.y, 0) * arrowHeadWidth * 0.5f;
            
            MeshBuildingUtils.BuildTriangle(indices, tipPoint, baseRight, baseLeft);
        }
        
        private void CalculateArcPath(ArcArrowDefinition definition, out Double3 anchor, out Double3 endPoint, out Double3 pole, out float sphereRotationAngle, double arcDistance) {
            pole = definition.Axis.normalized; // This is now expected to be the Euler Pole
            Double3 center = definition.Anchor.normalized;
            
            // Distance from pole to anchor (rho)
            double sinRho = Double3.Cross(pole, center).magnitude;
            
            if (sinRho < 0.001) {
                // Point is at the pole, no motion possible
                anchor = center;
                endPoint = center;
                sphereRotationAngle = 0;
                return;
            }
            
            // Determine start point (anchor) based on alignment
            if (definition.Alignment == Align.Center) {
                // If centered, we start "half-length" backwards
                // Note: definition.Length is the TOTAL length of the arrow
                float totalAngle = (float)(definition.Length / sinRho);
                anchor = Rotation.RotateAroundAxis(center, pole, -totalAngle * 0.5f);
            } else {
                // Default: Start at anchor
                anchor = center;
            }
            
            // Sphere rotation angle = arc distance / sin(rho)
            // Note: arcDistance might be shorter than definition.Length (e.g. for shaft only)
            sphereRotationAngle = (float)(arcDistance / sinRho);
            
            // End point is starting point rotated by accurate angle
            endPoint = Rotation.RotateAroundAxis(anchor, pole, sphereRotationAngle);
        }
        
        private void BuildArrowHead(MeshIndices indices, ArcArrowDefinition definition, Double3 endPoint, Vector3 tangentDirection, Double3 pole, bool projectToSphere) {
            // Calculate width direction (perpendicular to tangent and radius)
            Vector3 widthDir = Vector3.Cross(endPoint.ToVector3(), tangentDirection).normalized;
            
            // Arrow head parameters
            float arrowHeadLength = definition.LineWidth * K_3D_ARROW_HEAD_LENGTH_FACTOR;
            float arrowHeadWidth = definition.LineWidth * K_3D_ARROW_HEAD_WIDTH_FACTOR;
            
            Vector3 tipPoint = endPoint.ToVector3() * definition.Radius;
            Vector3 baseCenter = tipPoint - tangentDirection * arrowHeadLength;
            Vector3 baseLeft = baseCenter + widthDir * arrowHeadWidth * 0.5f;
            Vector3 baseRight = baseCenter - widthDir * arrowHeadWidth * 0.5f;
            
            // Project base points back onto sphere surface if needed
            if (projectToSphere) {
                baseLeft = baseLeft.normalized * definition.Radius;
                baseRight = baseRight.normalized * definition.Radius;
            }
            
            // CCW: Tip -> Right -> Left
            MeshBuildingUtils.BuildTriangle(indices, tipPoint, baseRight, baseLeft);
        }
    }
}
