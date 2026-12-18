using System;
using System.Collections.Generic;

namespace Core.Simulation.Tests
{
    public delegate void TestFn();

    public sealed class TestEntry
    {
        public readonly string Name;
        public readonly TestFn Fn;

        public TestEntry(string name, TestFn fn)
        {
            Name = name;
            Fn = fn;
        }
    }

    public sealed class TestRegistry
    {
        public readonly List<TestEntry> Tests = new List<TestEntry>();

        public void Add(string name, TestFn fn)
        {
            Tests.Add(new TestEntry(name, fn));
        }
    }

    public static class Check
    {
        public static void True(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException("ASSERT TRUE FAILED: " + message);
            }
        }

        public static void Near(float actual, float expected, float tol, string message)
        {
            if (float.IsNaN(actual) || float.IsInfinity(actual) || Math.Abs(actual - expected) > tol)
            {
                throw new InvalidOperationException(
                    "ASSERT NEAR FAILED: " + message + " (actual=" + actual + ", expected=" + expected + ", tol=" + tol + ")");
            }
        }

        public static void Eq(long actual, long expected, string message)
        {
            if (actual != expected)
            {
                throw new InvalidOperationException(
                    "ASSERT EQ FAILED: " + message + " (actual=" + actual + ", expected=" + expected + ")");
            }
        }
    }
}
