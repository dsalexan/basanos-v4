using System;
using Basanos.ICS.Runtime.Core;
using Unity.Mathematics;
using UnityEngine;

namespace Basanos.ICS.Runtime.Base {
    public class Face {
        // CCW
        public readonly int ID;
        public readonly int IA, IB, IC;
        public readonly Double3 A, B, C;
        public readonly int N0, N1, N2; // AB, BC, CA
        public EdgeMapping E0, E1, E2;

        public readonly Double3 Centre;
        public readonly Double3 Normal;
        public readonly double SignedDistanceFromOrigin;

        public Face(int id, int ai, int bi, int ci, Double3 a, Double3 b, Double3 c, int n0, int n1, int n2) {
            ID = id;
            IA = ai;
            IB = bi;
            IC = ci;
            A = a;
            B = b;
            C = c;
            N0 = n0;
            N1 = n1;
            N2 = n2;
            
            Centre = ((A + B + C) / 3d).normalized;
            Normal = Double3.Cross(B - A, C - A).normalized;
            SignedDistanceFromOrigin = Double3.Dot(Normal, A);
        }

        public Double3 this[int idx] => idx == 0 ? A : (idx == 1 ? B : C);

        public EdgeMapping[] EdgeMappings() {
            return new EdgeMapping[] { E0, E1, E2 };
        }

        public void SetE(int e, EdgeMapping em) {
            switch (e) {
                case 0:
                    E0 = em;
                    break;
                case 1:
                    E1 = em;
                    break;
                default:
                    E2 = em;
                    break;
            }
        }

        public EdgeMapping E(int i) {
            return i switch {
                0 => E0,
                1 => E1,
                _ => E2
            };
        }

        public int N(int i) {
            return i switch {
                0 => N0,
                1 => N1,
                _ => N2
            };
        }

        public int IV(int i) {
            return i switch {
                0 => IA,
                1 => IB,
                _ => IC
            };
        }

        /// <summary>
        /// Projects a direction to the face plane.
        /// </summary>
        /// <param name="dir"></param>
        /// <returns></returns>
        private Double3 ProjectToFacePlane(Double3 dir) {
            double t = SignedDistanceFromOrigin / Double3.Dot(dir, Normal);
            return dir * t;
        }
        
        /// <summary>
        /// Projects a direction to the face plane and returns the barycentric coordinates.
        /// </summary>
        /// <param name="dir"></param>
        /// <returns></returns>
        public Double3 ToBarycentric(Double3 dir) {
            Double3 p = ProjectToFacePlane(dir);
            
            // Barycentric coordinates via areas
            Double3 v0 = B - A;
            Double3 v1 = C - A;
            Double3 v2 = p - A;
            
            double d00 = Double3.Dot(v0, v0);
            double d01 = Double3.Dot(v0, v1);
            double d11 = Double3.Dot(v1, v1);
            double d20 = Double3.Dot(v2, v0);
            double d21 = Double3.Dot(v2, v1);
            
            double denom = d00 * d11 - d01 * d01;
            
            double v = (d11 * d20 - d01 * d21) / denom;
            double w = (d00 * d21 - d01 * d20) / denom;
            double u = 1.0 - v - w;

            return new Double3(u, v, w);
        }
    }
}
