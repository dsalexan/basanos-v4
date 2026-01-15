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
    public class RotationCircleBuilder : MeshBuilder {
        private PlanetProjectionDefinition _planetProjectionDefinition;
        private GreatCircleDefinition _greatCircleDefinition;
        
        public void Build(PlanetProjectionDefinition planetProjectionDefinition, GreatCircleDefinition greatCircleDefinition, Color color) {
            _planetProjectionDefinition = planetProjectionDefinition;
            _greatCircleDefinition = greatCircleDefinition;
            
            BuildMesh();
            AssignMaterials(color);
        }

        public void BuildMesh() {
            if (_planetProjectionDefinition.Projection == SphereProjectionType.Orthographic3D) {
                BuildMesh_3DRotationCircle();
                return;
            }
            
            BuildMesh_2DRotationCircle();
        }

        public void AssignMaterials(Color color) {
            var lineRenderers = gameObject.GetComponents<LineRenderer>();
            Color halfOpaqueColor = color;
            halfOpaqueColor.a = 0.5f;

            foreach (var lineRenderer in lineRenderers) {
                if (lineRenderer == null) continue;
                
                var mat = CreateMaterial("RotationCircle_Line_Material", MaterialUtils.GetSpriteMaterial());
                MaterialUtils.EnableTransparency(mat);
                mat.color = halfOpaqueColor;
                lineRenderer.sharedMaterial = mat;
            
                lineRenderer.startColor = halfOpaqueColor;
                lineRenderer.endColor = halfOpaqueColor;
                lineRenderer.enabled = true;
            }
        }

        private void BuildMesh_3DRotationCircle() {
            var lineRenderer = gameObject.GetComponent<LineRenderer>();
            if (lineRenderer == null) lineRenderer = gameObject.AddComponent<LineRenderer>();
            
            MeshBuildingUtils.BuildGreatCircle(
                lineRenderer, 
                _greatCircleDefinition.Axis.ToVector3(), 
                _greatCircleDefinition.Point.ToVector3(), 
                _greatCircleDefinition.Radius, 
                _greatCircleDefinition.LineWidth, 
                _greatCircleDefinition.Segments);
        }

        private void BuildMesh_2DRotationCircle() {
            // TODO: Mollweide projection of a full rotation circle
            // For now, let's at least clear any 2D objects if they were here?

        }
    }
}
