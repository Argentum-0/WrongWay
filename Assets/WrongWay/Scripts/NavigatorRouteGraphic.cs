using UnityEngine;
using UnityEngine.UI;

namespace WrongWay
{
    // Geometry is rebuilt in tablet coordinates, without uploading a new texture each frame.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class NavigatorRouteGraphic : MaskableGraphic
    {
        const int LookAheadMetres = 300;
        // The viewport extends 285 units above centre, with the car 87 units below it.
        internal const float Scale = (285f + 87f) / LookAheadMetres;
        const int Behind = 80, Ahead = LookAheadMetres / 2;
        readonly Vector2[] points = new Vector2[Behind+Ahead+1];
        readonly Vector2[] normals = new Vector2[Behind+Ahead+1];
        static readonly Vector2 Anchor = new Vector2(0,-87);
        static readonly Color32 Ink = new Color32(5,24,33,255);
        static readonly Color32 Gold = new Color32(255,191,48,255);
        static readonly Color32 Mint = new Color32(104,246,209,255);
        TrackPath path;
        float distance, target;
        Vector3 origin, up, right;
        Vector2 heading;

        internal void Follow(TrackPath track,Transform car,float metres,float next)
        {
            path = track;
            distance = metres;
            target = next;
            origin = car.position;
            // Keep the road ahead visible even when the car slides or reverses.
            up = path.Point(metres+12) - path.Point(metres-8);
            up.y = 0;
            up.Normalize();
            right = Vector3.Cross(Vector3.up,up);
            heading = Project(car.forward).normalized;
            SetVerticesDirty();
        }

        Vector2 Project(Vector3 v) => new Vector2(Vector3.Dot(v,right),Vector3.Dot(v,up));
        Vector2 Point(float metres) => Anchor + Scale*Project(path.Point(metres)-origin);

        static void Quad(VertexHelper mesh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 tint)
        {
            int n = mesh.currentVertCount;
            mesh.AddVert(a,tint,Vector2.zero);
            mesh.AddVert(b,tint,Vector2.zero);
            mesh.AddVert(c,tint,Vector2.zero);
            mesh.AddVert(d,tint,Vector2.zero);
            mesh.AddTriangle(n,n+1,n+2);
            mesh.AddTriangle(n,n+2,n+3);
        }

        static void Disc(VertexHelper mesh,Vector2 center,float radius,Color32 tint)
        {
            int n = mesh.currentVertCount;
            mesh.AddVert(center,tint,Vector2.zero);
            for (int i=0;i<=32;i++)
            {
                float angle = i*Mathf.PI/16;
                mesh.AddVert(center+radius*new Vector2(Mathf.Sin(angle),Mathf.Cos(angle)),tint,Vector2.zero);
                if (i>0) mesh.AddTriangle(n,n+i,n+i+1);
            }
        }

        void Ribbon(VertexHelper mesh,int first,int last,float width,Color32 tint)
        {
            for (int i=first;i<last;i++)
            {
                var a = points[i];
                var b = points[i+1];
                var u = normals[i]*width;
                var v = normals[i+1]*width;
                Quad(mesh,a-u,b-v,b+v,a+u,tint);
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!path) return;
            int first = Behind-Mathf.Min(Behind,Mathf.CeilToInt(distance/2));
            int last = Behind+Mathf.Min(Ahead,Mathf.CeilToInt((path.length-distance)/2));
            for (int i=first;i<=last;i++)
                points[i] = Point(Mathf.Clamp(distance+2*(i-Behind),0,path.length));
            for (int i=first;i<=last;i++)
            {
                var delta = points[Mathf.Min(last,i+1)]-points[Mathf.Max(first,i-1)];
                normals[i] = new Vector2(delta.y,-delta.x).normalized;
            }
            Ribbon(mesh,first,last,22,Ink);
            Ribbon(mesh,first,Behind,12,new Color32(83,131,144,255));
            Ribbon(mesh,Behind,last,16,Mint);
            Ribbon(mesh,Behind,last,10,new Color32(225,255,247,255));
            // Dashes are tied to fixed distances along the stage.
            for (float d=Mathf.Ceil((distance+12)/20)*20;d+7<Mathf.Min(distance+LookAheadMetres,path.length);d+=20)
            {
                Vector2 a = Point(d), b = Point(d+7);
                Vector2 side = Vector2.Perpendicular(b-a).normalized*3;
                Quad(mesh,a+side,b+side,b-side,a-side,new Color32(22,119,123,255));
            }
            if (target-distance<=LookAheadMetres)
            {
                Vector2 mark = Point(target);
                Disc(mesh,mark,29,Ink);
                Disc(mesh,mark,22,Gold);
                Disc(mesh,mark,10,Ink);
            }
            Disc(mesh,Anchor,57,new Color32(255,187,45,38));
            Vector2 across = new Vector2(heading.y,-heading.x);
            void Arrow(float size,Color32 tint)
            {
                Vector2 tip = Anchor+heading*size;
                Vector2 tail = Anchor-heading*(size*.74f);
                Vector2 notch = Anchor-heading*(size*.39f);
                Vector2 wing = across*(size*.68f);
                Quad(mesh,tip,tail+wing,notch,tail-wing,tint);
            }
            Arrow(54,Ink);
            Arrow(42,Gold);
        }
    }
}
