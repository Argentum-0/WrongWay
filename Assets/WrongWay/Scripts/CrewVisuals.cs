using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace WrongWay
{
    internal sealed partial class CrewVisuals
    {
        private readonly Transform root;
        private readonly DriverCockpit cockpit;
        private readonly Transform partnerHead;
        private readonly Quaternion neutralHead;
        private readonly bool navigatorView;
        private Vector2? partnerLook;
        private readonly Transform tablet;
        private readonly Paw[] driver = new Paw[2];
        private readonly Paw[] navigatorPaws = new Paw[2];

        private readonly RectTransform marker;
        private readonly RawImage map;
        private readonly Vector2 mapMin;
        private readonly float mapSize;
        private const float MapWindow = 100f;
        private readonly System.Collections.Generic.List<Object> generated = new();

        public CrewVisuals(RaceSession race, bool navigator)
        {
            cockpit = race.car.GetComponentInChildren<DriverCockpit>();
            root = race.car.transform;
            navigatorView = navigator;
            var driverHead = Seat("Mole", -.38f, navigator, driver, .345f);
            var navigatorHead = Seat("Beaver", .43f, !navigator, navigatorPaws, .30f);
            partnerHead = navigator ? driverHead : navigatorHead;
            neutralHead = partnerHead.localRotation;
            var visor = Material(new Color(.07f, .12f, .16f));
            tablet = new GameObject("Navigator tablet").transform;
            tablet.SetParent(root, false);
            tablet.localPosition = new Vector3(.43f,1.11f,.02f);
            tablet.localRotation = Quaternion.Euler(23,0,0);
            Part("Tablet case", tablet, PrimitiveType.Cube, Vector3.zero, new Vector3(.55f,.39f,.035f), visor);
            BuildCabin(cockpit.transform);
            if (!navigator)
            {
                var cover = Material(new Color(.12f, .22f, .22f));
                var binding = Material(new Color(.86f, .54f, .19f));
                Part("Folio cover", tablet, PrimitiveType.Cube, new(0,0,-.024f), new(.54f,.38f,.016f), cover);
                Part("Folio spine", tablet, PrimitiveType.Cube, new(-.247f,0,-.033f), new(.022f,.38f,.008f), binding);
                Part("Folio clasp", tablet, PrimitiveType.Cube, new(.225f,0,-.034f), new(.09f,.055f,.01f), binding);
                return;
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
        }

        public void SetPartnerLook(Vector2 angles)
        {
            partnerLook = new Vector2(Mathf.Clamp(angles.x, -32, 56), Mathf.Clamp(angles.y, -100, 100));
        }

        private Material Fur(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var color);
            var paint = Material(color);
            paint.SetFloat("_Smoothness", .2f);
            return paint;
        }

        private Transform Seat(string animal, float x, bool showHead, Paw[] paws, float segmentLength)
        {
            var model = Object.Instantiate(Resources.Load<GameObject>(animal), root, false);
            model.transform.localPosition = new Vector3(x, 1.46f, -.53f);
            // The camera is inside the local character's head.
            var head = model.transform.Find("Head");
            head.gameObject.SetActive(showHead);
            var colors = new System.Collections.Generic.Dictionary<string, Material>();
            foreach (var mesh in model.GetComponentsInChildren<MeshRenderer>())
            {
                var slots = mesh.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var name = slots[i].name;
                    if (!name.StartsWith("Fur_") || name.Length < 10) continue;
                    if (!colors.TryGetValue(name, out var paint))
                        colors[name] = paint = Fur("#" + name.Substring(4, 6));
                    slots[i] = paint;
                }
                mesh.sharedMaterials = slots;
                mesh.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Both exported bodies use coat and belly as their first two slots.
            var body = model.transform.Find("Body").GetComponent<MeshRenderer>().sharedMaterials;
            for (int i = 0; i < paws.Length; i++)
                paws[i] = new Paw(root, x, i == 0 ? -1 : 1, segmentLength, body[0], body[1]);
            return head;
        }

        private sealed class Paw
        {
            private readonly Transform upper, forearm, hand;
            private readonly Vector3 shoulder;
            private readonly float side;
            private readonly float segmentLength;

            public Paw(Transform parent, float seat, float side, float segmentLength, Material fur, Material pad)
            {
                this.side = side;
                this.segmentLength = segmentLength;
                shoulder = new Vector3(seat + side * .184f, 1.104f, -.51f);
                upper = Part("Upper arm", parent, PrimitiveType.Capsule, shoulder, Vector3.one, fur);
                forearm = Part("Forearm", parent, PrimitiveType.Capsule, shoulder, Vector3.one, fur);
                hand = Part("Paw", parent, PrimitiveType.Sphere, shoulder, new(.114f,.15f,.12f), pad);
                Part("Thumb", hand, PrimitiveType.Sphere, new(-side*.36f,.15f,-.21f),
                    new(.54f,.50f,.56f), pad);
            }

            public void Reach(Vector3 grip, Quaternion rotation)
            {
                // Fold the elbow down and out as the grip approaches the shoulder.
                var reach = grip - shoulder;
                var bend = Vector3.ProjectOnPlane(new Vector3(side * .75f, -1, 0), reach).normalized;
                float offset = Mathf.Sqrt(Mathf.Max(0, segmentLength * segmentLength - reach.sqrMagnitude * .25f));
                var elbow = shoulder + reach*.5f + bend*offset;
                Segment(upper, shoulder, elbow, .134f);
                Segment(forearm, elbow, grip, .112f);
                hand.localPosition = grip;
                hand.localRotation = rotation;
            }

            private static void Segment(Transform segment, Vector3 start, Vector3 end, float width)
            {
                var axis = end - start;
                segment.localPosition = (start + end)*.5f;
                segment.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
                segment.localScale = new Vector3(width, (axis.magnitude + width)*.5f, width);
            }
        }

        public void Update()
        {
            float movement = Mathf.Sin(Time.time * 2.4f);
            tablet.localPosition = new Vector3(.43f,1.11f + movement * .005f,.02f);
            tablet.localRotation = Quaternion.Euler(23 + movement,0,0);
            float turn = cockpit.car.Steering;
            var angles = partnerLook ?? (navigatorView ? new Vector2(0, turn * 14) : new Vector2(16 + movement, 0));
            var gaze = Quaternion.Euler(angles.x, angles.y, -turn * 3);
            partnerHead.localRotation = Quaternion.Slerp(partnerHead.localRotation, gaze * neutralHead,
                1 - Mathf.Exp(-18 * Time.deltaTime));

            var wheel = cockpit.steeringWheel;
            // Slide the paws around the circular rim before the driver's arms cross.
            float steering = cockpit.WheelAngle;
            var slide = Quaternion.AngleAxis(Mathf.Clamp(steering, -62, 62) - steering, Vector3.forward);
            var gripRotation = Quaternion.Inverse(root.rotation) * wheel.rotation * slide;
            for(int i=0;i<2;i++)
            {
                float side = i == 0 ? -1 : 1;
                var point = wheel.TransformPoint(slide * new Vector3(side*.218f,.026f,-.025f));
                driver[i].Reach(root.InverseTransformPoint(point), gripRotation);
                var edge = tablet.TransformPoint(new Vector3(.26f*side,-.085f,-.022f));
                navigatorPaws[i].Reach(root.InverseTransformPoint(edge), tablet.localRotation);
            }
            if (navigatorView) UpdateMap();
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
    }
}
