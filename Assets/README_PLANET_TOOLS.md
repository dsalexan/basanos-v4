# Planet Visualization Tools - Step 1

## Overview

This package provides editor-first planet visualization tools for Unity 6 URP, including:
- Icosphere mesh generation with configurable subdivision
- Scene placement and material management
- Built-in ICS (Icosphere Cell System) grid overlay for hexagonal cell visualization

## Quick Start

### 1. Basic Setup

1. Open **Tools → Planet → Planet Tools** window
2. Click **Generate Icosphere** to create the mesh (default: radius 1000, 3 subdivisions)
3. Click **Place Planet In Scene** to add the planet GameObject
4. Adjust camera to view the planet in Scene view

### 2. ICS Grid Overlay

The ICS grid overlay is built-in and requires no additional setup:

#### Use ICS Overlay:
1. Open **Planet Tools** window
2. Expand **Settings** foldout
3. Adjust **Grid Sample Lat/Lon** and **Grid Sample Res** as desired (resolution 0-8)
4. Click **Enable ICS Grid Overlay** button
5. View the hexagonal cell boundaries in Scene view

The ICS system provides H3-like hexagonal cells based on subdivided icosahedron faces.

**Note**: There are two overlay systems:
- **PlanetGridOverlayDrawer**: Integrated with Planet Tools (this window)
- **ICSOverlayDrawer**: Standalone ICS testing tool at `Tools → Basanos → ICS Tools`

## File Structure

```
Assets/
├── Basanos.ICS/                   # ICS (Icosphere Cell System)
│   ├── Runtime/
│   │   ├── ICS.cs                 # Core ICS API
│   │   └── ICSDualBuilder.cs      # Grid builder
│   └── Editor/
│       ├── ICSToolsWindow.cs      # ICS tools window
│       └── ICSOverlayDrawer.cs    # ICS visualization
├── Editor/
│   ├── Basanos.Editor.asmdef
│   ├── PlanetToolsWindow.cs       # Main editor window
│   └── PlanetGridOverlayDrawer.cs # Scene view ICS overlay
└── Scripts/
    └── Runtime/
        ├── Basanos.Runtime.asmdef
        ├── PlanetRenderer.cs      # ExecuteAlways component
        ├── Authoring/
        │   └── PlanetMeshSettings.cs  # Configuration ScriptableObject
        ├── Geometry/
        │   └── IcosphereGenerator.cs
        └── EditorInterop/
            └── PlanetToolsState.cs
├── Generated/
│   └── Planet/
│       ├── Icosphere.asset        # Generated mesh (auto-created)
│       └── DefaultPlanet.mat      # Default URP material (auto-created)
└── Settings/
    └── PlanetMeshSettings.asset   # Settings (auto-created)
```

## Settings Reference

### Mesh Generation
- **Radius**: Sphere radius in Unity units (100-10000)
- **Subdivisions**: Detail level (0-8, higher = more vertices)

### Material
- **Planet Material**: URP material to apply (creates default if null)

### Display
- **Mode**: Choose between `MeshOnly` or `ICSOverlay`

### ICS Grid Preview
- **Grid Sample Lat Deg**: Latitude for sample point (-90 to 90)
- **Grid Sample Lon Deg**: Longitude for sample point (-180 to 180)
- **Grid Sample Res**: ICS resolution level (0-8, higher = smaller cells)

## Technical Notes

- All operations run **in Editor mode** (no Play mode required)
- Uses `[ExecuteAlways]` for editor-time behavior
- ICS (Icosphere Cell System) provides H3-like hexagonal cells without external dependencies
- Mesh assets are automatically updated when regenerated
- Assembly definitions provided for clean separation
- ICS resolution range is 0-8 (higher resolutions require more memory)

## Vertex Counts by Subdivision Level

| Subdivisions | Vertices | Triangles |
|--------------|----------|-----------|
| 0            | 12       | 20        |
| 1            | 42       | 80        |
| 2            | 162      | 320       |
| 3            | 642      | 1,280     |
| 4            | 2,562    | 5,120     |
| 5            | 10,242   | 20,480    |
| 6            | 40,962   | 81,920    |
| 7            | 163,842  | 327,680   |
| 8            | 655,362  | 1,310,720 |

## Troubleshooting

**Problem**: ICS grid overlay doesn't show cells
- **Solution**: Ensure resolution is set between 0-8 and the overlay is enabled

**Problem**: Planet appears black
- **Solution**: Ensure URP is properly configured and a valid URP material is assigned

**Problem**: Can't see the planet
- **Solution**: Use Scene view controls to frame the planet (select it and press F)

**Problem**: Compilation errors
- **Solution**: Ensure Unity 6 and URP package are installed. Check that assembly definitions compiled correctly.

## Next Steps

This is Step 1 of the planet visualization system. Future steps will add:
- Real-time planet deformation
- Procedural terrain generation
- Dynamic LOD system
- Planet atmosphere rendering

