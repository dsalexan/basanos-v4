# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

Basanos v4 is a Unity-based geological simulation framework for modeling planetary tectonics, geological features, and plate kinematics on a spherical planet. It uses a dual-primal icosahedral mesh system for representing planetary surfaces.

**Unity Version:** 6000.0.38f1 (Unity 6)
**Render Pipeline:** Universal Render Pipeline (URP) 17.0.3

## Architecture

### Assembly Structure (Dependency Order)

```
Basanos.Utilities          → Foundation (math, spherical geometry, projections)
Basanos.Topology.Runtime   → Icosahedral mesh topology (primal/dual)
Basanos.Runtime            → Core planet, features, rendering
Basanos.Interaction.Runtime → Mouse/keyboard input, selection
Basanos.Editor             → Editor windows and tools
Basanos.Topology.Editor    → Topology debugging tools
Basanos.Interaction.Editor → Interaction editor tools
Rendering                  → Isolated rendering layer
```

### Key Systems

**Topology System** (`Assets/Scripts/Topology/Runtime/`)
- Dual-primal icosahedral mesh: primal = triangular subdivision, dual = hexagonal/pentagonal cells
- `Builder.GetOrBuild(resolution)` - lazy-loads cached Dual mesh
- `Cell` = hexagonal/pentagonal cell, `CellCollection` = set of cells with boundary tracing
- Resolution determines mesh density: frequency = 2^resolution

**Features System** (`Assets/Scripts/Runtime/Features/`)
- Hierarchical tree of geological features
- **Geometry Features**: Craton, ContinentalCrust, OceanicCrust (have cell polygons)
- **Container Features**: Plate (groups features)
- **Kinematic Drivers**: RotationalAxisDriver, PointVelocityDriver, TrenchVelocityDriver, SubductionZoneDriver
- `FeaturesManager` - singleton managing all features, persistence
- `FeatureObject` - MonoBehaviour rendering feature geometry
- `Feature` - core data model with spherical polygons (normalized Double3 vectors)

**Kinematics System** (`Assets/Scripts/Runtime/Features/Kinematics/`)
- `VelocityResolver` - resolves driver velocities at sphere points
- `EdgeFailureAnalysis` - detects Rift/Thrust/Transform failures
- Force propagation: Upwards, Downwards, Sideways through hierarchy

**Planet Configuration** (`Assets/Scripts/Runtime/`)
- `PlanetSettings` - singleton ScriptableObject at `Assets/Settings/PlanetSettings.asset`
- GridMode: Triangular, Hexagonal, Mollweide projection
- ColorMode: CellIndex, Features, Plate, Clustering, etc.

### Coordinate Systems

- **Spherical**: Normalized cartesian vectors (Double3) on unit sphere
- **Cell-based**: Integer cell indices = primal vertex indices
- **Face coordinates**: (face, i, j) for precise vertex addressing

## Editor Windows

Access via Unity menu:
- `Tools > Features > Feature Tools` - Main feature editor (hierarchy, geometry, drivers, timeline)
- `Tools > Features > Kinematics Tools` - Driver configuration, edge failure analysis
- `Tools > Features > Tectonics Generator` - Tectonics configuration
- `Tools > Planet > Planet Settings` - Resolution, projection, coloring
- `Tools > Planet > Overlay Visualization` - Overlay controls
- `Tools > Basanos > Interaction` - Interaction settings
- `Tools > Basanos > Debug` - Topology debugging

## Data Storage

- **Editor mode**: `Assets/Settings/FeaturesData.asset` (ScriptableObject)
- **Runtime mode**: `Application.persistentDataPath/features.json`
- **Planet data CSV**: `Assets/Data/PlanetData/` with format `#RESOLUTION=N` header

## Code Conventions

- Use region blocks to organize code sections within classes
- Namespaces follow assembly structure: `Basanos.Runtime.*`, `Basanos.Topology.Runtime.*`, etc.
- Spherical geometry uses Double3 (double-precision) for accuracy
- Singletons: FeaturesManager, Timeline, KinematicsVisualization, PlanetSettings

## Key Patterns

- `Feature.ISerializationCallbackReceiver` handles polygon serialization
- `FeatureDataCache` provides granular caching with dirty flags per feature
- Events: `PlanetSettings.OnResolutionChanged`, `Timeline.OnTimeChanged` drive updates
- Editor reload: systems reconstruct state via `[InitializeOnLoadMethod]`

## Important Classes

| Class | Location | Purpose |
|-------|----------|---------|
| `Dual` | Topology/Runtime/DualSubdividedIcosahedron | Hexagonal mesh topology |
| `CellCollection` | Topology/Runtime/DualSubdividedIcosahedron | Set of cells with boundary |
| `Feature` | Runtime/Features/Data | Geological feature data |
| `FeaturesManager` | Runtime/Features | Feature lifecycle management |
| `FeatureObject` | Runtime/Features | Feature mesh rendering |
| `VelocityResolver` | Runtime/Features/Kinematics/Drivers | Resolves driver velocities |
| `PlanetSettings` | Runtime | Global planet configuration |
