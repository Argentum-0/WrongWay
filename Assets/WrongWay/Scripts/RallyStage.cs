using UnityEngine;

namespace WrongWay
{
    internal sealed class RallyStage
    {
        public readonly string Name;
        public readonly Conditions Weather;
        public readonly Vector2[] Route;
        public readonly (float distance, int side)[] Works;
        public readonly float[] Pools;
        public readonly float[] Stops;

        RallyStage(string name, Conditions weather, Vector2[] route,
            (float,int)[] works, float[] pools, float[] stops)
        {
            Name = name;
            Weather = weather;
            Route = route;
            Works = works;
            Pools = pools;
            Stops = stops;
        }

        // Sketch coordinates run forward, then right. TrackPath fits the smoothed line to 600 m.
        public static readonly RallyStage[] All =
        {
            new("FARM LANE", Conditions.Clear, new Vector2[]{
                new(0,0), new(115,0), new(205,29), new(318,29), new(435,-18), new(525,-18), new(610,6) },
                new (float,int)[]{(151,1),(425,-1)},
                new float[]{265}, new float[]{38,108,205,317,385,501}),
        };

        public static int Index { get; private set; }
        public static RallyStage Current => All[Index];
        public static void Select(int index) => Index = Mathf.Clamp(index,0,All.Length-1);
        public string Caption => Name+"   /   "+StageWeather.Title(Weather);
    }
}
