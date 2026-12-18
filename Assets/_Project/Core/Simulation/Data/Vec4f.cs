using System;

namespace Core.Simulation
{
    public struct Vec4f
    {
        public float X;
        public float Y;
        public float Z;
        public float W;

        public Vec4f(float x, float y, float z, float w)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }

        public float this[int i]
        {
            get
            {
                switch (i)
                {
                    case 0: return X;
                    case 1: return Y;
                    case 2: return Z;
                    case 3: return W;
                    default: throw new IndexOutOfRangeException("Vec4f index out of range.");
                }
            }
            set
            {
                switch (i)
                {
                    case 0: X = value; break;
                    case 1: Y = value; break;
                    case 2: Z = value; break;
                    case 3: W = value; break;
                    default: throw new IndexOutOfRangeException("Vec4f index out of range.");
                }
            }
        }

        public static float Dot(in Vec4f a, in Vec4f b)
        {
            return a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W;
        }

        public float SqrMagnitude()
        {
            return X * X + Y * Y + Z * Z + W * W;
        }
    }
}
