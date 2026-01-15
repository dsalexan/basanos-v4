
using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics.Renderer.Drivers;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Projection;
using Basanos.Utilities.Unity;
using Basanos.Utilities.Utilities.Unity;
using UnityEditor;
using UnityEngine;
namespace Basanos.Runtime.Features.Kinematics.Renderer {
    public class RotationAxisBuilder : MeshBuilder {
        private PlanetProjectionDefinition _planetProjectionDefinition;
        private AxisDefinition _axisDefinition;

        // private GameObject _3d_arrow = null; /// NOTE: 3D arrow is this object itself
        
        private GameObject _2d_outerCircle = null;
        private GameObject _2d_innerCircle = null;
        
        public void Build(PlanetProjectionDefinition planetProjectionDefinition, AxisDefinition axisDefinition, float lineWidth, Color color) {
            _planetProjectionDefinition = planetProjectionDefinition;
            _axisDefinition = axisDefinition;
            
            BuildMesh(lineWidth);
            AssignMaterials(color);
        }

        public void BuildMesh(float lineWidth) {
            if (_planetProjectionDefinition.Projection == SphereProjectionType.Orthographic3D) {
                BuildMesh_3DArrow();
                return;
            }
            
            var meshFilter = gameObject.GetComponent<MeshFilter>();
            if (meshFilter) {
                if (meshFilter.mesh != null) UnityEngine.Object.DestroyImmediate(meshFilter.mesh);
            }
            
            // In Mollweide projection, render the axis as 2 concentric circles at the projected position
            // since a line between poles isn't very useful in 2D
            Vector2 projected = Mollweide.Project(_axisDefinition.Axis);
            
            BuildMesh_2DOuterCircle(projected, lineWidth);
            BuildMesh_2DInnerCircle(projected, lineWidth);
        }

        public void AssignMaterials(Color color) {
            if (_planetProjectionDefinition.Projection == SphereProjectionType.Orthographic3D) {
                // Ensure 2D objects are hidden if they exist
                if (_2d_outerCircle) _2d_outerCircle.SetActive(false);
                if (_2d_innerCircle) _2d_innerCircle.SetActive(false);

                var meshRenderer = gameObject.GetComponent<MeshRenderer>();
                if (meshRenderer == null) meshRenderer = gameObject.AddComponent<MeshRenderer>();
                
                meshRenderer.enabled = true;
                var mat = CreateMaterial("RotationAxis_3D_Arrow_Material", MaterialUtils.GetUnlitMaterial());
                mat.color = color;
                meshRenderer.sharedMaterial = mat;
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;

                return;
            }
            
            // In 2D mode, disable the 3D renderer on this object
            var renderer = gameObject.GetComponent<MeshRenderer>();
            if (renderer) renderer.enabled = false;

            if (_2d_outerCircle) {
                var outerRenderer = _2d_outerCircle.GetComponent<LineRenderer>();
                if (outerRenderer) {
                    var mat = CreateMaterial("RotationAxis_2D_Outer_Material", MaterialUtils.GetSpriteMaterial());
                    mat.color = color;
                    outerRenderer.sharedMaterial = mat;
                }
            }
            
            if (_2d_innerCircle) {
                var innerRenderer = _2d_innerCircle.GetComponent<LineRenderer>();
                if (innerRenderer) {
                    var mat = CreateMaterial("RotationAxis_2D_Inner_Material", MaterialUtils.GetSpriteMaterial());
                    mat.color = color;
                    innerRenderer.sharedMaterial = mat;
                }
            }
        }

        private void BuildMesh_3DArrow() {
            // 1. Create mesh
            var mesh = CreateMesh($"RotationAxis_3D_Arrow_Mesh");
                
            var meshFilter = gameObject.GetComponent<MeshFilter>();
            if (meshFilter == null) meshFilter = gameObject.AddComponent<MeshFilter>();
            
            meshFilter.mesh = mesh;
            
            // 2. Build mesh indices
            var indices = new MeshIndices() {
                Vertices = new List<Vector3>(),
                Triangles = new List<int>(),
                Normals = new List<Vector3>()
            };
            
            float extension = _planetProjectionDefinition.Radius * 1.15f;
            Vector3 northPole = (_axisDefinition.Axis * extension).ToVector3();
            Vector3 southPole = (-_axisDefinition.Axis * extension).ToVector3();

            Vector3 direction = _axisDefinition.Axis.ToVector3();
            float totalLength = Vector3.Distance(northPole, southPole);
            float shaftLength = totalLength - _axisDefinition.ConeLength * _planetProjectionDefinition.Radius;

            // Build shaft (cylinder)
            Vector3 shaftEnd = southPole + direction * shaftLength;
            MeshBuildingUtils.BuildCylinder(indices, southPole, shaftEnd, _axisDefinition.ShaftRadius * _planetProjectionDefinition.Radius, _axisDefinition.Segments);

            // Build cone head
            MeshBuildingUtils.BuildCone(indices, shaftEnd, northPole, _axisDefinition.ConeRadius * _planetProjectionDefinition.Radius, _axisDefinition.Segments);
                
            mesh.Clear();
            mesh.SetVertices(indices.Vertices);
            mesh.SetTriangles(indices.Triangles, 0);
            mesh.SetNormals(indices.Normals);
            mesh.RecalculateBounds();
        }

        private void BuildMesh_2DOuterCircle(Vector2 centre, float lineWidth) {
            float outerRadius = _axisDefinition.ConeRadius * 1.2f;

            if (!_2d_outerCircle) _2d_outerCircle = CreateChild("RotationAxis_2D_OuterCircle_Mesh");

            var outerRenderer = _2d_outerCircle.GetComponent<LineRenderer>() ??  _2d_outerCircle.AddComponent<LineRenderer>();
            MeshBuildingUtils.BuildCircle(outerRenderer, centre, outerRadius, lineWidth, _axisDefinition.Segments);
        }
        
        private void BuildMesh_2DInnerCircle(Vector2 centre, float lineWidth) {
            float innerRadius = _axisDefinition.ConeRadius * 0.6f;

            if (!_2d_innerCircle) _2d_innerCircle = CreateChild("RotationAxis_2D_InnerCircle_Mesh");

            var innerRenderer = _2d_innerCircle.GetComponent<LineRenderer>() ?? _2d_innerCircle.AddComponent<LineRenderer>();
            MeshBuildingUtils.BuildCircle(innerRenderer, centre, innerRadius, lineWidth, _axisDefinition.Segments);
        }
    }
}
