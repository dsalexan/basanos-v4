using System.Collections.Generic;
using System.Numerics;
using Basanos.Utilities.Mathematics;

namespace Basanos.Runtime.Tectonics {
    public sealed class GroupMotion {
        public int GroupID;
        
        public Dictionary<int, (Double3 position, Double3 velocity)> Velocities = new(); // timeIndex -> tangential velocity vector (cm/yr) applied to some anchor (position on a unit sphere)
    }
}
