# Planet Data Files

This folder contains CSV files with per-cell planetary data.

## CSV Format

Files should follow this format:

```csv
#RESOLUTION=5
CellIndex,Stiffness,Thickness
0,1.0,1.0
1,2.0,1.0
2,10.0,1.0
```

### Metadata Line

The first line must specify the mesh resolution:
- `#RESOLUTION=N` where N is the dual mesh subdivision level (0-15)

### Header Line

The header line defines the columns (order matters):
- `CellIndex` - Cell index in the dual mesh at the specified resolution
- `Stiffness` - Material stiffness (Young's modulus proxy), typical values: 1.0 (oceanic), 2.0 (continental), 10.0 (cratonic)
- `Thickness` - Layer thickness for plate modeling, default 1.0

## Generating Template Files

Use `PlanetDataIO.ExportTemplate()` to generate a template CSV with all cell indices for a given resolution:

```csharp
// Generate empty template at resolution 5
PlanetDataIO.ExportTemplate(5, "Assets/Data/PlanetData/MyPlanet.csv");

// Generate randomized template for testing
PlanetDataIO.ExportRandomizedTemplate(5, "Assets/Data/PlanetData/TestData.csv", oceanicRatio: 0.7f);
```

## Loading Data

```csharp
// Load from file
PlanetDataProvider.Instance.LoadFromCSV("Assets/Data/PlanetData/MyPlanet.csv");

// Or initialize a new store at runtime
PlanetDataProvider.Instance.InitializeNewStore(resolution: 5);
```

## Resolution Sampling

The data resolution can differ from the visualization resolution. When querying data, the system automatically samples to the appropriate resolution using nearest-cell matching.
