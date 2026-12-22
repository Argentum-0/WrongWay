using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WrongWay
{
    public sealed class DriverMap : MonoBehaviour
    {
        RaceSession race;
        Texture2D route, dot;
        RectTransform marker;
        TextMeshProUGUI sector, remaining;
        Vector3 forward, across;
        Vector2 centre;
        float scale;
        int previous = -1;
        const int W=256,H=94;

        Vector2 Flat(float distance)
        {
            var v = race.path.Point(distance);
            return new Vector2(Vector3.Dot(v,forward), -Vector3.Dot(v,across));
        }
        Vector2 Point(float distance) => (Flat(distance)-centre)*scale;

        T Element<T>(string title, Vector2 size, Vector2 offset) where T:Graphic
        {
            var go = new GameObject(title,typeof(RectTransform));
            go.layer = gameObject.layer;
            var graphic = go.AddComponent<T>();
            graphic.raycastTarget = false;
            var rect = graphic.rectTransform;
            rect.SetParent(transform,false);
            rect.sizeDelta = size;
            rect.anchoredPosition = offset;
            return graphic;
        }
        TextMeshProUGUI Label(string title, int x, int y, int size, TextAlignmentOptions alignment)
        {
            var label = Element<TextMeshProUGUI>(title,new(120,24),new(x,y));
            label.font = race.ui.distance.font;
            label.fontSize = size;
            label.fontStyle = FontStyles.Bold;
            label.alignment = alignment;
            label.text = title;
            return label;
        }

        public static void Create(RaceSession session)
        {
            var panel = new GameObject("Driver overview",typeof(RectTransform),typeof(Image));
            panel.layer = session.ui.hudPanel.layer;
            var rect = (RectTransform)panel.transform;
            rect.SetParent(session.ui.hudPanel.transform,false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(24,-24);
            rect.sizeDelta = new Vector2(W,144);
            var bg = panel.GetComponent<Image>();
            bg.color = new Color(.035f,.063f,.082f,.87f);
            bg.raycastTarget = false;
            var map = panel.AddComponent<DriverMap>();
            map.race = session;
            map.Draw();
        }

        void Draw()
        {
            float end = race.path.length;
            forward = Vector3.ProjectOnPlane(race.path.Point(end),Vector3.up).normalized;
            across = Vector3.Cross(Vector3.up,forward);
            Vector2 min=Vector2.zero,max=Vector2.zero;
            for(int i=0;i<=end;i++)
            {
                var v=Flat(i);
                min=Vector2.Min(min,v);
                max=Vector2.Max(max,v);
            }
            centre=(min+max)*.5f;
            scale=Mathf.Min((W-40)/(max.x-min.x),(H-16)/(max.y-min.y));
            // Supersample the fixed route once. Only the marker moves during the race.
            var pixels = new Color32[W*H*16];
            void Stamp(Vector2 p,int radius,Color32 colour)
            {
                int cx=Mathf.RoundToInt(W*2+p.x*4),cy=Mathf.RoundToInt(H*2+p.y*4);
                for(int y=-radius;y<=radius;y++)
                    for(int x=-radius;x<=radius;x++)
                        if(x*x+y*y<=radius*radius) pixels[(cy+y)*W*4+cx+x]=colour;
            }
            for(int i=0;i<=end;i+=3) Stamp(Point(i),6,Color.white);
            foreach(float d in CrewVisuals.Stops) Stamp(Point(d),11,new Color32(255,191,47,255));
            Stamp(Point(0),18,new Color32(69,234,170,255));
            Stamp(Point(end),18,new Color32(255,104,89,255));
            route = new Texture2D(W*4,H*4,TextureFormat.RGBA32,true);
            route.SetPixels32(pixels);
            route.Apply(true,true);
            Element<RawImage>("Route",new(W,H),Vector2.zero).texture=route;
            sector=Label("Sector",-55,54,16,TextAlignmentOptions.Left);
            sector.color=new Color32(255,193,51,255);
            remaining=Label("Remaining",55,54,16,TextAlignmentOptions.Right);
            Label("START",-55,-56,13,TextAlignmentOptions.Left).color=new Color32(69,234,170,255);
            Label("FINISH",55,-56,13,TextAlignmentOptions.Right).color=new Color32(255,104,89,255);
            dot = new Texture2D(64,64,TextureFormat.RGBA32,true);
            for(int y=0;y<64;y++)
                for(int x=0;x<64;x++)
                {
                    float r=Vector2.Distance(new(x,y),new(31.5f,31.5f));
                    dot.SetPixel(x,y,r>31 ? Color.clear : r>25 ? Color.black : r>17 ? Color.white : new Color(1,.52f,0));
                }
            dot.Apply(true,true);
            var car = Element<RawImage>("You",new(16,16),Vector2.zero);
            car.texture=dot;
            marker=car.rectTransform;
            LateUpdate();
        }

        void LateUpdate()
        {
            float d=Mathf.Clamp(race.Travelled,0,race.path.length);
            marker.anchoredPosition=Point(d);
            int metres=Mathf.CeilToInt(race.path.length-d);
            if(previous==metres) return;
            previous=metres;
            int index=1;
            foreach(float stop in CrewVisuals.Stops) if(d>=stop) index++;
            sector.SetText("SECTOR {0} / {1}",index,CrewVisuals.Stops.Length+1);
            remaining.SetText("{0} M LEFT",metres);
        }

        void OnDestroy()
        {
            if(route) Destroy(route);
            if(dot) Destroy(dot);
        }
    }
}
