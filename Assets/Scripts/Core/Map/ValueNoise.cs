using System;

namespace SparkAge.Core.Map
{
    /// <summary>
    /// 纯 C# 值噪声：先在几个"随机控制点"上撒随机值，
    /// 再在它们之间平滑插值 → 相邻格子得到接近的数值 → 地形成片。
    /// </summary>
    public static class ValueNoise
    {
        static float[,] grid;
        static int n;

        public static void Generate(int seed, int gridSize)
        {
            n = Math.Max(2, gridSize);
            grid = new float[n, n];
            var rng = new Random(seed);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    grid[x, y] = (float)rng.NextDouble();
        }

        public static float Sample(int q, int r, int width, int height)
        {
            if (grid == null)
                return 0f;

            int w = Math.Max(2, width);
            int h = Math.Max(2, height);

            float fx = (float)q / (w - 1) * (n - 1);
            float fy = (float)r / (h - 1) * (n - 1);

            int x0 = (int)fx, y0 = (int)fy;
            int x1 = Math.Min(x0 + 1, n - 1);
            int y1 = Math.Min(y0 + 1, n - 1);
            float tx = fx - x0, ty = fy - y0;
            tx = tx * tx * (3 - 2 * tx);
            ty = ty * ty * (3 - 2 * ty);

            float v00 = grid[x0, y0], v10 = grid[x1, y0];
            float v01 = grid[x0, y1], v11 = grid[x1, y1];
            float top = v00 + (v10 - v00) * tx;
            float bottom = v01 + (v11 - v01) * tx;
            return top + (bottom - top) * ty;
        }
    }
}