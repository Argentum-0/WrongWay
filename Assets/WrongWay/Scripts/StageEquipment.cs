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
            Part("Paper", tablet, PrimitiveType.Cube, Vector3.zero, new(.54f,.36f,.004f), paper);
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

        private RectTransform crewPin;
        private Vector3 mapRight, mapUp;
        private Vector2 mapOrigin;

        private Vector2 SheetPoint(Vector3 position)
        {
            return mapOrigin + new Vector2(Vector3.Dot(position, mapRight), Vector3.Dot(position, mapUp));
        }

        private void DrawMap(TrackPath path)
        {
            const int width = 1024, height = 672;
            var pixels = new Color32[width * height];
            var random = new System.Random(611);
            for (int i = 0; i < pixels.Length; i++)
            {
                int x = i % width, y = i / width;
                int shade = random.Next(9) + (x%340 < 4 || y%336 < 3 ? 22 : 0);
                pixels[i] = new Color32((byte)(249-shade),(byte)(230-shade),(byte)(183-shade),255);
            }
            var forward = path.Point(path.length);
            forward.y=0;
            forward.Normalize();
            var across=Vector3.Cross(Vector3.up,forward);
            Vector2 Flat(float d) => new(Vector3.Dot(path.Point(d),forward),-Vector3.Dot(path.Point(d),across));
            Vector2 min=Vector2.zero,max=Vector2.zero;
            for(int i=0;i<=path.length;i++) {var v=Flat(i); min=Vector2.Min(min,v); max=Vector2.Max(max,v);}
            float scale=Mathf.Min(844/(max.x-min.x),468/(max.y-min.y));
            mapRight = forward * scale;
            mapUp = -across * scale;
            mapOrigin = new Vector2(512,316) - (min + max) * (.5f * scale);
            Vector2 Point(float distance) => SheetPoint(path.Point(distance));
            void Dot(Vector2 p, int radius, Color32 color)
            {
                for (int y=-radius;y<=radius;y++)
                    for (int x=-radius;x<=radius;x++)
                        if (x*x+y*y<=radius*radius)
                            pixels[(Mathf.RoundToInt(p.y)+y)*width+Mathf.RoundToInt(p.x)+x] = color;
            }
            var ink = new Color32(42,72,61,255);
            var rust = new Color32(184,61,33,255);
            for (float d=0;d<path.length;d+=.28f)
            {
                var p = Point(d);
                p.y += 1.6f*Mathf.Sin(d*.75f);
                Dot(p,random.Next(5,8),ink);
            }
            foreach (float stop in Stops) Dot(Point(stop),24,rust);
            var texture = new Texture2D(width,height,TextureFormat.RGBA32,true);
            generated.Add(texture);
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            var sheet = new GameObject("Route ink",typeof(RectTransform),typeof(Canvas),typeof(RawImage));
            sheet.transform.SetParent(tablet,false);
            sheet.transform.localPosition = new Vector3(0,0,-.004f);
            sheet.transform.localScale = Vector3.one*.00052f;
            sheet.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            sheet.GetComponent<RectTransform>().sizeDelta = new Vector2(width,height);
            var image = sheet.GetComponent<RawImage>();
            image.raycastTarget = false;
            image.texture = texture;
            void Caption(string value, Vector2 p, float size, Color color)
            {
                var label = new GameObject(value,typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                label.transform.SetParent(sheet.transform,false);
                label.rectTransform.anchoredPosition = p - new Vector2(512,336);
                label.rectTransform.sizeDelta = new Vector2(width,60);
                label.alignment = TextAlignmentOptions.Center;
                label.fontSize = size;
                label.text = value;
                label.color = color;
                label.raycastTarget = false;
            }
            for (int i=0;i<Stops.Length;i++)
            {
                var p = Point(Stops[i]);
                Caption((i+1).ToString(),p,36,Color.white);
            }
            Caption("START",Point(0)+Vector2.down*45,28,ink);
            Caption("FINISH",Point(path.length)+Vector2.down*38,28,ink);
            Caption("1 BARN    2 MILL    3 BUS    4 TOWER    5 FUEL    6 BRIDGE",new(512,635),27,ink);
            CreateCrewPin(sheet.transform);
        }

        private void CreateCrewPin(Transform sheet)
        {
            // The narrow tip marks the route while the blue head sits above the landmark numbers.
            const int width = 72, height = 106;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true);
            generated.Add(texture);
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[width * height];
            Color32 blue = new Color32(0, 110, 255, 255);
            Color32 outline = new Color32(9, 39, 86, 255);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = Mathf.Abs(x + .5f - width * .5f);
                    float radius = Mathf.Sqrt(dx * dx + (y - 70) * (y - 70));
                    float edge = 32 - radius;
                    if (y < 58) edge = Mathf.Max(edge, y * .48f + 2 - dx);
                    if (edge < 0) continue;
                    pixels[y * width + x] = edge < 3 ? outline :
                        edge < 8 || radius < 10 ? new Color32(255, 255, 255, 255) : blue;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            var pin = new GameObject("Crew position", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            pin.transform.SetParent(sheet, false);
            pin.raycastTarget = false;
            pin.texture = texture;
            crewPin = pin.rectTransform;
            crewPin.anchorMin = crewPin.anchorMax = Vector2.zero;
            crewPin.pivot = new Vector2(.5f, 0);
            crewPin.sizeDelta = new Vector2(width, height);
            crewPin.anchoredPosition = mapOrigin;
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
                crewPin.anchoredPosition = SheetPoint(race.path.Point(metres));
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
