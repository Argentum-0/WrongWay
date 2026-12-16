using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace WrongWay
{
    internal sealed partial class CrewVisuals
    {
        private readonly Transform root;
        private readonly Transform wheel;
        private readonly Transform[] arms = new Transform[2];
        private readonly Transform[] gloves = new Transform[2];
        private readonly Transform tablet;
        private readonly Transform[] navigatorArms = new Transform[2];
        private readonly Transform[] navigatorGloves = new Transform[2];
        private readonly RectTransform marker;
        private readonly RawImage map;
        private readonly Vector2 mapMin;
        private readonly float mapSize;
        private const float MapWindow = 100f;
        private readonly System.Collections.Generic.List<Object> generated = new();

        public CrewVisuals(RaceSession race, bool navigator)
        {
            var cockpit = race.car.GetComponentInChildren<DriverCockpit>();
            wheel = cockpit.steeringWheel;
            root = race.car.transform;
            var suit = Material(new Color(.18f, .40f, .42f));
            var passenger = Material(new Color(.65f, .29f, .13f));
            var helmet = Material(new Color(.86f, .8f, .65f));
            var visor = Material(new Color(.07f, .12f, .16f));
            Seat(-.38f, suit, helmet, visor, navigator);
            Seat(.43f, passenger, helmet, visor, !navigator);
            for (int i = 0; i < 2; i++)
            {
                arms[i] = Part("Driver sleeve", root, PrimitiveType.Cube, Vector3.zero, Vector3.one, suit);
                gloves[i] = Part("Driver glove", root, PrimitiveType.Sphere, Vector3.zero, new Vector3(.09f,.09f,.11f), visor);
            }
            tablet = new GameObject("Navigator tablet").transform;
            tablet.SetParent(root, false);
            tablet.localPosition = new Vector3(.43f,1.11f,.02f);
            tablet.localRotation = Quaternion.Euler(23,0,0);
            Part("Tablet case", tablet, PrimitiveType.Cube, Vector3.zero, new Vector3(.55f,.39f,.035f), visor);
            for (int i = 0; i < 2; i++)
            {
                navigatorArms[i] = Part("Navigator sleeve", root, PrimitiveType.Cube, Vector3.zero, Vector3.one, passenger);
                navigatorGloves[i] = Part("Navigator glove", root, PrimitiveType.Sphere, Vector3.zero, new Vector3(.085f,.11f,.09f), visor);
            }
            var screen = new GameObject("GPS map", typeof(RectTransform), typeof(Canvas), typeof(RawImage));
            screen.transform.SetParent(tablet,false);
            screen.transform.localPosition = new Vector3(0,0,-.021f);
            screen.transform.localScale = Vector3.one*.0014f;
            screen.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            screen.GetComponent<RectTransform>().sizeDelta = new Vector2(245,245);
            screen.GetComponent<RawImage>().raycastTarget = false;
            var min = Vector2.zero;
            var max = Vector2.zero;
            for (float s = -20; s <= race.path.length + 20; s += 1)
            {
                var point = race.path.Point(s);
                var flat = new Vector2(point.x, point.z);
                min = Vector2.Min(min, flat);
                max = Vector2.Max(max, flat);
            }
            mapMin = min - Vector2.one * 70;
            mapSize = Mathf.Max(max.x - min.x, max.y - min.y) + 140;
            map = screen.GetComponent<RawImage>();
            map.texture = MapTexture(race.path);
            UpdateMap();
            var arrow = new GameObject("GPS direction",typeof(RectTransform),typeof(RawImage));
            marker = arrow.GetComponent<RectTransform>();
            marker.SetParent(screen.transform,false);
            marker.sizeDelta = new Vector2(30,30);
            var icon = arrow.GetComponent<RawImage>();
            icon.raycastTarget = false;
            var pixels = new Color[32*32];
            for(int y=2;y<30;y++)
                for(int x=0;x<32;x++)
                    if(Mathf.Abs(x-16) < Mathf.Lerp(14,0,y/30f) && (y>8 || Mathf.Abs(x-16)>4))
                        pixels[y*32+x] = new Color(1,.67f,.2f);
            var arrowTexture = new Texture2D(32,32);
            generated.Add(arrowTexture);
            arrowTexture.SetPixels(pixels);
            arrowTexture.Apply();
            icon.texture = arrowTexture;

            BuildCabin(cockpit.transform);
        }

        private void Seat(float x, Material suit, Material helmet, Material visor, bool showHead)
        {
            for(int side=-1;side<=1;side+=2)
            {
                float leg=x+side*.108f;
                Part("Race suit thigh",root,PrimitiveType.Capsule,new(leg,.827f,-.245f),new(.165f,.297f,.165f),suit)
                    .localRotation=Quaternion.Euler(80,0,0);
                Part("Race suit shin",root,PrimitiveType.Capsule,new(leg,.717f,.118f),new(.132f,.205f,.132f),suit)
                    .localRotation=Quaternion.Euler(-38,0,0);
            }
            // Keep the local shoulders below the eye camera when looking down.
            if (!showHead)
            {
                Part("Lap",root,PrimitiveType.Sphere,new(x,.88f,-.585f),new(.415f,.296f,.358f),suit);
                for(int side=-1;side<=1;side+=2)
                    Part("Sleeve",root,PrimitiveType.Capsule,new(x+side*.164f,1.06f,-.576f),new(.11f,.155f,.11f),suit)
                        .localRotation=Quaternion.Euler(-72,0,0);
                return;
            }
            Part("Crew body",root,PrimitiveType.Capsule,new(x,1.02f,-.53f),new(.38f,.30f,.30f),suit);
            Part("Collar",root,PrimitiveType.Cylinder,new(x,1.302f,-.5f),new(.159f,.07f,.159f),visor);
            for(int side=-1;side<=1;side+=2)
            {
                Part("Upper sleeve",root,PrimitiveType.Capsule,new(x+side*.16f,1.11f,-.491f),new(.116f,.147f,.116f),suit)
                    .localRotation=Quaternion.Euler(-17,0,0);
                Part("Shoulder belt",root,PrimitiveType.Cube,new(x+side*.083f,1.08f,-.39f),new(.051f,.382f,.031f),visor)
                    .localRotation=Quaternion.Euler(-8,0,-side*7);
            }
            Part("Rally helmet",root,PrimitiveType.Sphere,new Vector3(x,1.47f,-.49f),new Vector3(.26f,.29f,.27f),helmet);
            Part("Helmet visor",root,PrimitiveType.Sphere,new(x,1.49f,-.416f),new(.26f,.112f,.171f),visor);
        }

        public void Update()
        {
            float movement = Mathf.Sin(Time.time * 2.4f);
            tablet.localPosition = new Vector3(.43f,1.11f + movement * .005f,.02f);
            tablet.localRotation = Quaternion.Euler(23 + movement,0,0);
            for(int i=0;i<2;i++)
            {
                float side = i == 0 ? -1 : 1;
                var grip = root.InverseTransformPoint(wheel.TransformPoint(new Vector3(side*.215f,.026f,-.025f)));
                gloves[i].localPosition = grip;
                PlaceArm(arms[i],new Vector3(-.38f+side*.15f,1.05f,-.48f),grip);
                var tabletGrip = root.InverseTransformPoint(tablet.TransformPoint(new Vector3(.26f*side,-.085f,-.022f)));
                navigatorGloves[i].localPosition = tabletGrip;
                PlaceArm(navigatorArms[i], new Vector3(.43f+side*.16f,1.03f,-.47f), tabletGrip);
            }
            UpdateMap();
        }

        private void UpdateMap()
        {
            Vector2 point = MapPoint(root.position);
            float span = MapWindow / mapSize;
            map.uvRect = new Rect(point - Vector2.one * (span * .5f), Vector2.one * span);
            if (marker == null) return;
            var direction = root.forward;
            marker.localRotation = Quaternion.Euler(0,0,-Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg);
        }

        private Vector2 MapPoint(Vector3 p) => new Vector2(
            (p.x-mapMin.x)/mapSize, (p.z-mapMin.y)/mapSize);

        private Texture2D MapTexture(TrackPath path)
        {
            const int w=1024,h=1024;
            var pixels = new Color[w*h];
            for(int i=0;i<pixels.Length;i++) pixels[i] = new Color(.06f,.14f,.17f);
            for(float s=0;s<=path.length;s+=.5f)
            {
                var point=MapPoint(path.Point(s));
                int x=Mathf.RoundToInt(point.x*(w-1)),y=Mathf.RoundToInt(point.y*(h-1));
                for(int dy=-4;dy<=4;dy++) for(int dx=-4;dx<=4;dx++)
                    if(dx*dx+dy*dy<=16 && x+dx>=0 && x+dx<w && y+dy>=0 && y+dy<h)
                        pixels[(y+dy)*w+x+dx]=new Color(.65f,.82f,.78f);
            }
            var texture=new Texture2D(w,h) { wrapMode = TextureWrapMode.Clamp };
            generated.Add(texture);
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        public void Dispose()
        {
            foreach (var resource in generated) Object.Destroy(resource);
        }

        private Material Material(Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color=color };
            generated.Add(material);
            return material;
        }

        private static Transform Part(string name, Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            var part=GameObject.CreatePrimitive(type);
            part.name=name;
            part.transform.SetParent(parent,false);
            part.transform.localPosition=position;
            part.transform.localScale=scale;
            part.GetComponent<Collider>().enabled=false;
            var renderer=part.GetComponent<Renderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            return part.transform;
        }

        private static void PlaceArm(Transform arm, Vector3 shoulder, Vector3 grip)
        {
            var delta=Vector3.MoveTowards(grip,shoulder,.035f)-shoulder;
            arm.localPosition=shoulder+delta*.5f;
            arm.localRotation=Quaternion.LookRotation(delta);
            arm.localScale=new Vector3(.085f,.09f,delta.magnitude);
        }
    }
}
