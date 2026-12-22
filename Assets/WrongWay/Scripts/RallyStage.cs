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
            new("SWITCHBACKS", Conditions.Clear, TrackPath.Original,
                new (float,int)[]{(174,1),(255,-1),(583,1)},
                new float[]{88,247,414,535}, new float[]{13,49,84,133,160,196,236,270,300,335}),
            new("RIVER RUN", Conditions.Rain, new Vector2[]{
                new(-55,0), new(82,0), new(145,-64), new(220,-64), new(305,26),
                new(375,26), new(460,-53), new(530,-53), new(602,15), new(680,15) },
                new (float,int)[]{(105,-1),(310,1),(482,-1)},
                new float[]{51,186,258,375,455,555}, new float[]{18,74,139,213,263,343,399,448}),
            new("MIST VALLEY", Conditions.Fog, new Vector2[]{
                new(-48,0), new(95,0), new(95,91), new(186,91), new(186,-25),
                new(272,-25), new(348,48), new(348,147), new(251,147), new(251,234), new(361,234) },
                new (float,int)[]{(86,1),(283,-1),(565,-1)},
                new float[]{57,169,342,520}, new float[]{18,53,112,178,226,302,351,409,455}),
            new("MOON RIDGE", Conditions.Night, new Vector2[]{
                new(-48,0), new(95,0), new(157,-62), new(157,-150), new(238,-150),
                new(238,-48), new(316,30), new(409,30), new(409,-67), new(505,-67),
                new(572,0), new(664,0) },
                new (float,int)[]{(115,-1),(335,1),(441,-1)},
                new float[]{67,193,371,514}, new float[]{15,53,89,152,196,259,311,363,412,467}),
            new("STORM PASS", Conditions.NightRain, new Vector2[]{
                new(-90,0), new(104,0), new(104,106), new(201,106), new(201,13),
                new(298,13), new(298,176), new(400,176), new(400,81), new(488,81),
                new(562,155), new(562,244), new(466,244), new(466,330), new(590,330) },
                new (float,int)[]{(72,1),(242,-1),(390,1),(567,-1)},
                new float[]{44,105,183,273,345,443,535}, new float[]{17,43,90,106,155,210,270,306,330,363,415,444,466})
        };

        public static int Index { get; private set; }
        public static RallyStage Current => All[Index];
        public static void Select(int index) => Index = Mathf.Clamp(index,0,All.Length-1);
        public string Caption => Name+"   /   "+StageWeather.Title(Weather);
    }
}
