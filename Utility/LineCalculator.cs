using System.Collections.Generic;
using Unity.Mathematics;

namespace StraightLandscaper.Utility
{
    /// <summary>
    /// Pure math utility for computing evenly-spaced points along a straight line.
    /// Points follow the terrain surface when height sampling is available.
    /// </summary>
    public static class LineCalculator
    {
        /// <summary>
        /// Calculate evenly-spaced points along a straight line between start and end.
        /// </summary>
        /// <param name="start">Line start position (world space)</param>
        /// <param name="end">Line end position (world space)</param>
        /// <param name="spacing">Distance between consecutive points</param>
        /// <returns>List of world-space positions along the line</returns>
        public static List<float3> CalculatePointsAlongLine(float3 start, float3 end, float spacing)
        {
            var points = new List<float3>();

            // XZ distance (horizontal plane) determines point count
            float2 startXZ = new float2(start.x, start.z);
            float2 endXZ = new float2(end.x, end.z);
            float totalDistance = math.distance(startXZ, endXZ);

            // If start and end are essentially the same point, return just start
            if (totalDistance < 0.01f)
            {
                points.Add(start);
                return points;
            }

            // If line is shorter than spacing, return start and end
            if (spacing < 0.01f || totalDistance < spacing)
            {
                points.Add(start);
                points.Add(end);
                return points;
            }

            // Calculate number of segments
            int numSegments = math.max(1, (int)math.ceil(totalDistance / spacing));

            for (int i = 0; i <= numSegments; i++)
            {
                float t = (float)i / numSegments;
                float3 point = math.lerp(start, end, t);
                points.Add(point);
            }

            return points;
        }

        /// <summary>
        /// Calculate points along a line, sampling terrain height at each point.
        /// The Y coordinate of each point is replaced with the terrain height.
        /// </summary>
        /// <param name="start">Line start position (world space)</param>
        /// <param name="end">Line end position (world space)</param>
        /// <param name="spacing">Distance between consecutive points</param>
        /// <param name="terrainHeightSampler">Function that returns terrain height at a given XZ position</param>
        /// <returns>List of terrain-following world-space positions along the line</returns>
        public static List<float3> CalculatePointsAlongLineWithTerrain(
            float3 start,
            float3 end,
            float spacing,
            System.Func<float3, float> terrainHeightSampler)
        {
            var points = CalculatePointsAlongLine(start, end, spacing);

            if (terrainHeightSampler == null)
                return points;

            // Replace Y coordinate with sampled terrain height
            for (int i = 0; i < points.Count; i++)
            {
                float3 p = points[i];
                p.y = terrainHeightSampler(p);
                points[i] = p;
            }

            return points;
        }

        /// <summary>
        /// Calculate the direction vector from start to end on the XZ plane.
        /// </summary>
        public static float2 GetLineDirectionXZ(float3 start, float3 end)
        {
            float2 dir = new float2(end.x - start.x, end.z - start.z);
            float len = math.length(dir);
            return len > 0.001f ? dir / len : float2.zero;
        }

        /// <summary>
        /// Calculate the horizontal (XZ) distance between two points.
        /// </summary>
        public static float GetDistanceXZ(float3 a, float3 b)
        {
            return math.distance(new float2(a.x, a.z), new float2(b.x, b.z));
        }
    }
}
