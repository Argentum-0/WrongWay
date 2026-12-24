using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WrongWay
{
    internal sealed partial class CrewVisuals
    {
        private readonly List<Transform> bodies = new();
        private readonly List<Transform> dirt = new();
        private readonly Transform[] blades = new Transform[2];
        // PoolOffset uses index parity for the road side. Append new locations to preserve existing ones.
        private readonly float[] pools = { 950, 2810, 4890, 6730, 1750, 3600, 5805 };
        private float lift, drop, sway, previousDistance, previousWiperAngle;
        private StageRain rain;
        private TMP_Text recover;
        private AudioSource paperSource;
        private AudioClip rustle, landing, pickup;
        private bool wasRaised, wasDown;
        private static readonly string[] Names = { "BARN", "MILL", "BUS", "TOWER", "FUEL", "BRIDGE" };
        internal static readonly float[] Stops = { 430, 1560, 2740, 4000, 5350, 6810 };

        private static TMP_Text Label(Transform parent, string text, Vector3 position, float size, Color color)
        {
            var label = new GameObject(text, typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            label.transform.SetParent(parent, false);
            label.transform.localPosition = position;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.sizeDelta = new Vector2(12, 2);
            return label;
        }

        private void BuildRoute(TrackPath path)
        {
            if (navigatorView)
            {
                paperSource = tablet.gameObject.AddComponent<AudioSource>();
                paperSource.playOnAwake = false;
                rustle = PaperSound("Unfold", .24f, 4);
                landing = PaperSound("Floor", .17f, 2, true);
                pickup = PaperSound("Grab", .34f, 7);
            }
            var paper = Material(new Color(.96f,.86f,.63f));
            var ink = Material(new Color(.13f,.24f,.21f));
            var red = Material(new Color(.78f,.24f,.12f));
            var gold = Material(new Color(1,.7f,.17f));
            var glass = Material(new Color(.16f,.38f,.46f));
            var backing = navigatorView ? Material(new Color(.07f,.12f,.15f)) : paper;
            Part("Paper", tablet, PrimitiveType.Cube, Vector3.zero, new(.54f,.36f,.004f), backing);
            for (int i = 0; i < Stops.Length; i++)
            {
                var place = new GameObject(Names[i]).transform;
                place.SetParent(path.transform, false);
                float distance = Stops[i];
                place.SetPositionAndRotation(path.Point(distance), Quaternion.LookRotation(path.Direction(distance)));
                int side = i % 2 == 0 ? 1 : -1;
                void Box(float x, float y, float z, float w, float h, float l, Material paint, float tilt = 0)
                {
                    var block = Part(Names[i], place, PrimitiveType.Cube, new(x*side,y,z), new(w,h,l), paint);
                    block.localRotation = Quaternion.Euler(0,0,tilt*side);
                    block.GetComponent<Collider>().enabled = true;
                }
                if (i == 0)
                {
                    Box(8,1.8f,0,5,3.6f,5,red);
                    Box(8,1.25f,-2.53f,2.4f,2.5f,.1f,ink);
                    for (int j=-1;j<=1;j+=2) Box(8+j*1.35f,4.2f,0,3.3f,.3f,5.6f,ink,-j*28);
                }
                if (i == 1)
                {
                    Box(7.5f,3,0,2.6f,6,2.6f,paper);
                    Box(7.5f,5,-1.5f,.48f,7,.2f,red,35);
                    Box(7.5f,5,-1.5f,.48f,7,.2f,red,-55);
                }
                if (i == 2)
                {
                    Box(7,1.6f,0,2.6f,2.3f,6,gold);
                    Box(7,2,0,2.65f,.92f,6.1f,glass);
                    for (int j=-2;j<=2;j++) Box(7,2,j,2.7f,1,.1f,gold);
                    for (int j=-1;j<=1;j+=2) Box(7,.47f,j*2,2.72f,.93f,.93f,ink);
                }
                if (i == 3)
                {
                    for (int j=-1;j<=1;j+=2) Box(7.5f+j,3,0,.32f,6,.45f,ink);
                    Part("Water tank", place, PrimitiveType.Cylinder, new(7.5f*side,6,0), new(4,1.6f,4), glass);
                    Box(7.5f,7.65f,0,4,.2f,4,red);
                }
                if (i == 4)
                {
                    Box(8,3.8f,0,5,.45f,6,red);
                    for (int j=-1;j<=1;j+=2)
                    {
                        Box(8,1.8f,j*1.6f,.28f,3.6f,.28f,paper);
                        Box(7,.9f,j*1.6f,1,1.8f,.8f,red);
                        Box(7,1.4f,j*1.6f,1.05f,.52f,.85f,ink);
                    }
                }
                if (i == 5)
                {
                    for (int j=-1;j<=1;j+=2)
                    {
                        Box((TrackPath.RoadHalfWidth+.5f)*j,1,0,.25f,.28f,8,red);
                        for (int k=-4;k<=4;k+=2) Box((TrackPath.RoadHalfWidth+.5f)*j,.6f,k,.25f,1.2f,.25f,paper);
                    }
                }
                Box(5.65f,1,-3.7f,.14f,2,.14f,ink);
                Box(5.65f,2,-3.7f,1.5f,1.5f,.12f,ink);
                Label(place,(i+1).ToString(),new(side*5.65f,2,-3.79f),9,Color.white);
            }

            var mud = Material(new Color(.315f,.156f,.063f));
            for (int i=0;i<pools.Length;i++)
            {
                float distance = pools[i];
                var rotation = Quaternion.LookRotation(path.Direction(distance));
                var center = path.Point(distance) + rotation * new Vector3(PoolOffset(i),.035f,0);
                Part("Mud puddle",path.transform,PrimitiveType.Sphere,center,new(3.6f,.05f,4),mud).rotation = rotation;
            }

            // The driver only gets the folded back of the sheet.
            if (!navigatorView)
            {
                for (int i=-1;i<=1;i+=2)
                    Part("Fold",tablet,PrimitiveType.Cube,new(.09f*i,0,-.003f),new(.003f,.35f,.001f),gold);
                return;
            }
            DrawMap(path);
            recover = Label(root,"E  /  PICK UP MAP",new(.43f,1.04f,.04f),.31f,new Color(1,.8f,.28f));
            recover.gameObject.SetActive(false);
        }

        private static float PoolOffset(int index) => index % 2 == 0 ? .9f : -.9f;

        private NavigatorRouteGraphic routeGraphic;
        private TextMeshProUGUI nextLandmark, landmarkRange, finishRange;
        private int currentStop = -1;

        private void DrawMap(TrackPath path)
        {
            var sheet = new GameObject("Navigator display",typeof(RectTransform),typeof(Canvas));
            sheet.transform.SetParent(tablet,false);
            sheet.transform.localPosition = new Vector3(0,0,-.004f);
            sheet.transform.localScale = Vector3.one*.00051f;
            sheet.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            sheet.GetComponent<RectTransform>().sizeDelta = new Vector2(1024,672);

            T Element<T>(string name, float x, float y, float w, float h) where T : Graphic
            {
                var item = new GameObject(name,typeof(RectTransform)).AddComponent<T>();
                item.transform.SetParent(sheet.transform,false);
                item.rectTransform.sizeDelta = new Vector2(w,h);
                item.rectTransform.anchoredPosition = new Vector2(x,y);
                item.raycastTarget = false;
                return item;
            }

            var background = Element<RawImage>("Terrain",0,0,1024,672);
            var texture = new Texture2D(512,336,TextureFormat.RGBA32,true);
            generated.Add(texture);
            var pixels = new Color32[512*336];
            for (int y=0;y<336;y++)
            for (int x=0;x<512;x++)
            {
                // Decorative contour lines stay faint so only the route reads as a road.
                float level = Mathf.PerlinNoise(x*.006f+3.1f,y*.006f+7.3f)*13;
                float contour = Mathf.Clamp01(1-Mathf.Abs(level-Mathf.Round(level))*14);
                float r = Mathf.Sqrt((x-256)*(x-256)+(y-105)*(y-105));
                float ring = Mathf.Clamp01(1-Mathf.Abs(r-100*NavigatorRouteGraphic.Scale)*.6f);
                int tone = Mathf.RoundToInt(9*contour+24*ring+12*Mathf.Clamp01(1-r/280));
                pixels[y*512+x] = new Color32((byte)(11+tone/2),(byte)(34+tone),(byte)(43+tone),255);
            }
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            background.texture = texture;

            var viewport = new GameObject("Route window",typeof(RectTransform),typeof(RectMask2D));
            viewport.transform.SetParent(sheet.transform,false);
            var rect = viewport.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(1024,570);
            rect.anchoredPosition = new Vector2(0,-39);
            routeGraphic = Element<NavigatorRouteGraphic>("Moving route",0,0,1024,570);
            routeGraphic.transform.SetParent(rect,false);
            routeGraphic.rectTransform.anchoredPosition = Vector2.zero;

            var mint = new Color32(103,241,207,255);
            var gold = new Color32(255,195,66,255);
            Element<Image>("Heading",0,291,1024,90).color = new Color32(6,23,32,255);
            Element<Image>("Divider",0,246,1024,3).color = new Color32(53,99,106,255);
            TextMeshProUGUI Caption(string name,float x,float y,float width,float size,Color tint)
            {
                var label = Element<TextMeshProUGUI>(name,x,y,width,72);
                label.alignment = TextAlignmentOptions.Center;
                label.fontSize = size;
                label.fontStyle = FontStyles.Bold;
                label.color = tint;
                return label;
            }
            nextLandmark = Caption("Next landmark",-320,292,370,46,mint);
            landmarkRange = Caption("Distance to landmark",-20,292,220,48,Color.white);
            finishRange = Caption("Distance to finish",299,292,410,40,gold);
            Caption("Scale",-369,-199,176,32,Color.white).text = "100 M";
            const float bar = 100 * NavigatorRouteGraphic.Scale;
            Element<Image>("Scale bar",-369,-226,bar,5).color = mint;
            for (int side=-1;side<=1;side+=2)
                Element<Image>("Tick",-369+side*bar*.5f,-220,5,16).color = mint;
            UpdateRoute(path,0);
        }

        private void UpdateRoute(TrackPath path,float metres)
        {
            int stop = 0;
            while (stop < Stops.Length && Stops[stop] < metres) stop++;
            bool finish = stop == Stops.Length;
            float target = finish ? path.length : Stops[stop];
            if (currentStop != stop)
            {
                currentStop = stop;
                nextLandmark.text = finish ? "FINISH" : (stop+1) + "  /  " + Names[stop];
                finishRange.gameObject.SetActive(!finish);
            }
            landmarkRange.SetText("{0} M",Mathf.Ceil(target-metres));
            if (!finish) finishRange.SetText("FINISH  {0} M",Mathf.Ceil(path.length-metres));
            routeGraphic.Follow(path,root,metres,target);
        }

        private readonly List<GameObject> fractures = new();
        private int displayedDamage;

        private void BuildFractures()
        {
            var edge = Material(new Color(.72f,.89f,.92f));
            edge.EnableKeyword("_EMISSION");
            edge.SetColor("_EmissionColor",new Color(.14f,.22f,.24f));
            var random = new System.Random(147);
            for (int i=0;i<4;i++)
            {
                var star = new GameObject("Glass fracture");
                fractures.Add(star);
                star.transform.SetParent(root,false);
                star.transform.localPosition = new Vector3(i%2==0 ? -.67f : .68f, i<2 ? 1.68f : 1.32f,.365f);
                for (int ray=0;ray<6;ray++)
                {
                    Vector3 start = Vector3.zero;
                    for (int segment=0;segment<3;segment++)
                    {
                        float angle = ray * 60 + (float)random.NextDouble()*39;
                        var rotation = Quaternion.Euler(0,0,angle);
                        float length = .018f + .035f*(float)random.NextDouble();
                        var delta = rotation * Vector3.right * length;
                        Part("Crack",star.transform,PrimitiveType.Cube,start+delta*.5f,
                            new(length,.004f-segment*.001f,.001f),edge).localRotation=rotation;
                        start += delta;
                    }
                }
                star.SetActive(false);
            }
        }

        private void BuildWindshield()
        {
            BuildFractures();
            var rubber = Material(new Color(.04f,.05f,.06f));
            var mud = Material(new Color(.24f,.105f,.048f));
            mud.SetFloat("_Smoothness",0);
            mud.SetFloat("_SpecularHighlights",0);
            var random = new System.Random(306);
            for (int i=0;i<2;i++)
            {
                var pivot = new GameObject("Wiper").transform;
                blades[i] = pivot;
                pivot.SetParent(root,false);
                pivot.localPosition = new Vector3(-.84f+i*.79f,1.193f,.32f);
                Part("Blade",pivot,PrimitiveType.Cube,new(.44f,0,0),new(.67f,.027f,.025f),rubber);
                Part("Arm",pivot,PrimitiveType.Cube,new(.14f,0,0),new(.28f,.015f,.018f),rubber);
            }
            for (int i=0;i<68;i++)
            {
                float x = (float)random.NextDouble()*1.45f-.85f;
                float y = (float)random.NextDouble()*.57f+1.24f;
                float r = .025f + (float)random.NextDouble()*.27f;
                var stain = Part("Mud",root,PrimitiveType.Quad,new(x,y,.37f+i*.0001f),new(r,r*.78f,1),mud);
                var mesh = new Mesh { name = "Splash" };
                generated.Add(mesh);
                const int points = 36;
                var vertices = new Vector3[points+1];
                var triangles = new int[points*3];
                float phase = (float)random.NextDouble()*6;
                for (int j=0;j<points;j++)
                {
                    float a = j*Mathf.PI*2/points;
                    float radius = .43f + .08f*Mathf.Sin(3*a+phase) + .05f*Mathf.Sin(8*a-phase);
                    if (random.Next(10)==0) radius += .16f;
                    vertices[j+1] = new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*radius;
                    triangles[j*3+1] = (j+1)%points+1;
                    triangles[j*3+2] = j+1;
                }
                mesh.vertices = vertices;
                mesh.triangles = triangles;
                mesh.RecalculateNormals();
                stain.GetComponent<MeshFilter>().sharedMesh = mesh;
                stain.gameObject.SetActive(false);
                dirt.Add(stain);
            }
        }

        private void UpdateWindshield(RaceSession race)
        {
            for (int i=0;i<pools.Length;i++)
            {
                float distance = pools[i];
                if ((previousDistance < distance) == (race.Travelled < distance)) continue;
                var across = Vector3.Cross(Vector3.up,race.path.Direction(distance));
                float lateral = Vector3.Dot(root.position-race.path.Point(distance),across);
                if (Mathf.Abs(lateral-PoolOffset(i)) <= 1.8f)
                {
                    race.car.Sound.Splash();
                    foreach (var stain in dirt) stain.gameObject.SetActive(true);
                }
            }
            previousDistance = race.Travelled;
            float angle = 93 * Mathf.SmoothStep(0, 1, race.WiperSweep);
            foreach (var blade in blades) blade.localRotation = Quaternion.Euler(0,0,angle);
            if (rain == null && race.RainIntensity > 0)
                rain = new StageRain(root, blades, generated);
            rain?.Draw(race, previousWiperAngle, angle);
            previousWiperAngle = angle;
            if (angle <= 0) return;
            foreach (var stain in dirt)
            {
                if (!stain.gameObject.activeSelf) continue;
                var pivot = blades[stain.localPosition.x < -.05f ? 0 : 1];
                var delta = stain.localPosition - pivot.localPosition;
                if (Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg <= angle)
                    stain.gameObject.SetActive(false);
            }
        }

        private AudioClip PaperSound(string name, float duration, int folds, bool impact = false)
        {
            const int rate = 24000;
            var samples = new float[(int)(rate * duration)];
            var random = new System.Random(folds);
            // Stagger the short, overlapping crackles of flexing paper.
            for (int fold = 0; fold < folds; fold++)
            {
                int start = (int)((fold + .3 * random.NextDouble()) * samples.Length / (folds + 1));
                float smooth = 0, decay = 1;
                float damping = .997f + .002f * (float)random.NextDouble();
                for (int i = start; i < samples.Length; i++)
                {
                    float noise = (float)random.NextDouble() * 2 - 1;
                    smooth += (noise - smooth) * .55f;
                    samples[i] += (noise - smooth) * decay * Mathf.Min(1, (i - start) / 64f);
                    decay *= damping;
                }
            }
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)rate;
                if (impact) samples[i] += .55f * Mathf.Sin(2 * Mathf.PI * 135 * t) * Mathf.Exp(-45 * t);
                samples[i] = Mathf.Clamp(samples[i], -1, 1) * Mathf.Min(1, (samples.Length - i - 1) / 128f);
            }
            var clip = AudioClip.Create("Map " + name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            generated.Add(clip);
            return clip;
        }

        private void UpdatePaper(bool down, bool raised, float previousDrop)
        {
            recover.gameObject.SetActive(down);
            AudioClip cue = null;
            if (down)
            {
                if (previousDrop < 1 && drop >= 1) cue = landing;
            }
            else if (wasDown) cue = pickup;
            else if (raised != wasRaised) cue = rustle;

            if (cue != null)
            {
                paperSource.clip = cue;
                paperSource.volume = (cue == landing ? .55f : .32f) * SoundLevels.Effects;
                paperSource.pitch = cue == rustle && !raised ? .83f : 1;
                paperSource.Play();
            }
            wasDown = down;
            wasRaised = raised;
        }

        private void UpdateStage(RaceSession race,float movement)
        {
            float dt = Time.deltaTime;
            lift = Mathf.MoveTowards(lift, race.Raised && !race.MapDown ? 1 : 0,dt*4);
            float previousDrop = drop;
            drop = Mathf.MoveTowards(drop, race.MapDown ? 1 : 0,dt*2.7f);
            var held = Vector3.Lerp(new(.43f,1.02f,.015f),new(.43f,1.33f,-.18f),lift);
            tablet.localPosition = Vector3.Lerp(held + Vector3.up*(movement*.005f),new(.43f,.57f,.23f),drop);
            tablet.localRotation = Quaternion.Euler(Mathf.Lerp(34,17,lift) + movement + drop*43,0,drop*9);
            if (navigatorView)
            {
                UpdatePaper(race.MapDown, race.Raised, previousDrop);
                float metres = Mathf.Clamp(race.Travelled, 0, race.path.length);
                UpdateRoute(race.path,metres);
            }
            UpdateWindshield(race);
            float load = cockpit.car.Steering * Mathf.Clamp01(cockpit.car.SpeedKph/65);
            sway = Mathf.Lerp(sway,load,1-Mathf.Exp(-7*dt));
            if (displayedDamage != race.Damage)
            {
                displayedDamage = race.Damage;
                for (int i=0;i<fractures.Count;i++) fractures[i].SetActive(displayedDamage > i*25);
            }
            for (int i=0;i<bodies.Count;i++)
            {
                var rest = new Vector3((i==0 ? -.38f : .43f)-sway*.075f,
                    1.46f + movement*.004f - Mathf.Abs(sway)*.022f, -.53f);
                bodies[i].localPosition = rest;
                bodies[i].localRotation = Quaternion.Euler(0,0,sway*7);
            }
        }
    }
}
