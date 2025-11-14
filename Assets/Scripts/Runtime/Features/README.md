# Features Infrastructure

This folder contains the geological features system for planet surface visualization.

## Structure

### Data Classes (`Data/`)
- **FeatureType.cs**: Enum defining feature types (Craton, ContinentalCrust, OceanicCrust)
- **Feature.cs**: Feature data with ID, type, BasePolygon (List<Double3>), timestamps, and color
- **SpherePolygon.cs**: (Deprecated) Legacy polygon structure with cartesian vertices

### Topology (`Topology/`)
- **BarycentricPolygon.cs**: Computational helper for topology-aware operations on hexagonal mesh

### Runtime Components
- **Timeline.cs**: Singleton managing global geological time (in Ma)
- **FeaturesManager.cs**: Singleton managing all features, creates/destroys GameObjects based on timeline
- **FeatureObject.cs**: MonoBehaviour component for rendering individual features as meshes

## Usage

1. **Create Timeline**: In scene, create a GameObject with Timeline component
2. **Create FeaturesManager**: Create a GameObject with FeaturesManager component
3. **Open Feature Tools**: Menu → Tools → Features → Feature Tools
4. **Create Features**: Use the editor window to create and manage features
5. **Control Timeline**: Adjust the timeline slider to see features appear/disappear

## PlanetSettings Integration

The system uses the global PlanetSettings asset for sphere radius:
- Location: `Assets/Settings/PlanetSettings.asset`
- Contains: Real radius (in meters) and visualization radius (Unity units)
- Features automatically use the visualization radius for mesh generation

## Timeline System

- Time is measured in millions of years ago (Ma)
- Features have StartTimestamp and EndTimestamp
- Features are only visible when current time is within their range
- Timeline changes trigger automatic feature GameObject creation/destruction

## Editor Tools

Access via **Tools → Features → Feature Tools**:

1. **Timeline Section**: Control current geological time
2. **Selected Feature Section**: Edit properties of selected feature
3. **Features by Type Section**: Filter and view features by type

## Technical Notes

### Architecture
- **Storage**: Features store `BasePolygon` as `List<Double3>` (normalized cartesian vectors)
- **Operations**: BasePolygon → BarycentricPolygon → operate on cells → ToCartesian() → update BasePolygon
- **Rendering**: BasePolygon → BarycentricPolygon → GetMeshVertices() → mesh generation

### BarycentricPolygon Helper
- Computational helper that stores both cell indices and boundary vertices
- Created from cartesian points via `FromCartesian(points, resolution)`
- Enables topology-aware operations like `Grow(cellRadius, randomness)`
- Converts back to cartesian via `ToCartesian()` or `GetMeshVertices(radius)`

### Other Details
- Mesh generation uses simple fan triangulation
- Materials use URP/Lit shader
- Assembly: Basanos.Runtime (runtime), Basanos.Editor (editor tools)

