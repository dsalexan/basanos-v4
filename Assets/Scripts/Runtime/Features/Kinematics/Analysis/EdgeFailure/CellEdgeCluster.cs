using System;
using System.Collections.Generic;
using Basanos.Utilities.Mathematics;

namespace Basanos.Runtime.Features.Kinematics.Analysis.EdgeFailure {
    /// <summary>
    /// Represents a group of cells that share similar kinematic behavior.
    /// Cells within a cluster have residual velocities that are more similar to each other
    /// than to cells in other clusters.
    /// </summary>
    [Serializable]
    public class CellEdgeCluster {
        /// <summary>Unique identifier for this cluster.</summary>
        public int ClusterId;
        
        /// <summary>Cell indices belonging to this cluster.</summary>
        public HashSet<int> Cells = new();
        
        /// <summary>Mean residual velocity of all cells in the cluster.</summary>
        public Double3 MeanResidualVelocity;
        
        /// <summary>Variance of residual velocity magnitudes within the cluster.</summary>
        public double VelocityVariance;
        
        /// <summary>Number of cells in this cluster.</summary>
        public int CellCount => Cells.Count;
        
        /// <summary>
        /// Computes statistics for a cluster (mean velocity, variance).
        /// </summary>
        public void ComputeStatistics(Dictionary<int, Double3> residuals) {
            Double3 sumVelocity = Double3.zero;
            int count = 0;
            
            foreach (int cell in Cells) {
                if (!residuals.TryGetValue(cell, out Double3 v)) continue;
                
                sumVelocity += v;
                count++;
            }

            if (count <= 0) return;
            
            MeanResidualVelocity = sumVelocity / count;
            
            // Compute variance
            double sumSqDiff = 0;
            double meanMag = MeanResidualVelocity.magnitude;
            foreach (int cell in Cells) {
                if (!residuals.TryGetValue(cell, out Double3 v)) continue;
                
                double diff = v.magnitude - meanMag;
                sumSqDiff += diff * diff;
            }
            
            VelocityVariance = sumSqDiff / count;
        }
    }
    
    /// <summary>
    /// Results from cell clustering analysis.
    /// </summary>
    [Serializable]
    public class CellClusteringResult {
        /// <summary>Whether clustering was successful.</summary>
        public bool Success;
        
        /// <summary>Error message if clustering failed.</summary>
        public string ErrorMessage;
        
        /// <summary>All computed clusters.</summary>
        public List<CellEdgeCluster> Clusters = new();
        
        /// <summary>Maps cell index -> cluster index in Clusters list.</summary>
        public Dictionary<int, int> CellToClusterIndex = new();
        
        /// <summary>Number of clusters found.</summary>
        public int ClusterCount => Clusters.Count;
        
        /// <summary>
        /// Gets the cluster containing the specified cell.
        /// </summary>
        public CellEdgeCluster GetClusterForCell(int cellIndex) {
            if (CellToClusterIndex.TryGetValue(cellIndex, out int clusterIdx)) {
                return Clusters[clusterIdx];
            }
            return null;
        }
    }
}
