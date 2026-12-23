using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace WrongWay
{
    // All positions are in track space (metres). Each patch is a single static draw.
    internal sealed class Forest : System.IDisposable
    {
        const int Patch = 16;
        const float Verge = TrackPath.RoadHalfWidth;
        readonly System.Random random = new(472901);
        // Only bare ground, substantial rocks and trunks participate in physics.
        readonly List<Vector3> solids = new();
        readonly List<int> triangles = new();
        readonly List<Mesh> patches = new();
        readonly List<Vector3> vertices = new(36000);
        readonly List<Vector3> normals = new(36000);
        readonly List<Color32> colors = new(36000);
        readonly List<int> indices = new(36000);
        readonly Material material;
        readonly int stage = -1;
        readonly List<Vector3> clearings = new();
        readonly Vector3 up = Vector3.up;
        readonly float[,] distance;
        readonly int startX, startZ;
        readonly Transform root;
        readonly Vector3[] a = new Vector3[12], b = new Vector3[12];

        float R(float lo=0, float hi=1) => lo + (hi-lo)*(float)random.NextDouble();
        static Vector3 Radial(float angle) => new(Mathf.Cos(angle),0,Mathf.Sin(angle));
        static Color Tint(int hex) => new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,255);
        static float Noise(float x,float z,float scale) => Mathf.PerlinNoise(120+x*scale,80+z*scale);

        // The menu camera faces the left verge of a straight section.
        // Build only its backdrop, without loading the racing scene.
        public Forest(Transform parent, float roadHalfWidth) : this(parent)
        {
            const int width = 4 * Patch, depth = 10 * Patch;
            startX = -width;
            startZ = -depth/2;
            distance = new float[width+1,depth+1];
            for (int x=0; x<=width; x++)
                for (int z=0; z<=depth; z++)
                    distance[x,z] = Mathf.Clamp(width-x-roadHalfWidth+Verge,0,48);
            for (int x=startX; x<0; x+=Patch)
                for (int z=startZ; z<startZ+depth; z+=Patch)
                    BuildPatch(x,z);
        }

        private Forest(Transform parent)
        {
            material = new Material(Resources.Load<Shader>("WrongWayForest")) { name = "Woodland" };
            root = new GameObject("Forest").transform;
            root.SetParent(parent,false);
        }

        public Forest(TrackPath path) : this(path.transform)
        {
            stage = RallyStage.Index;
            // Keep the approach to each landmark free of large trees and rocks.
            foreach (float stop in RallyStage.Current.Stops)
            {
                clearings.Add(path.Point(stop));
                clearings.Add(path.Point(stop-8));
            }
            var bounds = new Bounds(path.Point(0), Vector3.zero);
            var route = new List<Vector3>();
            for(int i=-20; i<=path.length+20; i++)
            {
                var p = path.Point(i);
                bounds.Encapsulate(p);
                route.Add(p);
            }
            startX = Mathf.FloorToInt(bounds.min.x)-64;
            startZ = Mathf.FloorToInt(bounds.min.z)-64;
            int width = Mathf.CeilToInt((bounds.size.x+130)/Patch)*Patch;
            int depth = Mathf.CeilToInt((bounds.size.z+130)/Patch)*Patch;
            // Build once from the whole route, including neighbouring bends and runoff.
            distance = new float[width+1,depth+1];
            for(int i=0;i<=width;i++)
                for(int j=0;j<=depth;j++) distance[i,j]=48*48;
            foreach(var p in route)
            {
                float x = p.x-startX, z = p.z-startZ;
                for(int i=(int)x-48;i<=(int)x+48;i++)
                    for(int j=(int)z-48;j<=(int)z+48;j++)
                    {
                        float d = (i-x)*(i-x)+(j-z)*(j-z);
                        if(d<distance[i,j]) distance[i,j]=d;
                    }
            }
            for(int i=0;i<=width;i++)
                for(int j=0;j<=depth;j++) distance[i,j]=Mathf.Sqrt(distance[i,j]);

            // Keep the existing physics surface, including the shoulders of the last bend.
            var ground = path.transform.Find("Ground");
            if(ground)
            {
                ground.GetComponent<MeshRenderer>().enabled=false;
                ground.localPosition = new Vector3(bounds.center.x,-.3f,bounds.center.z);
                ground.localScale = new Vector3(bounds.size.x+90,.5f,bounds.size.z+90);
            }
            for(int x=startX;x<startX+width;x+=Patch)
                for(int z=startZ;z<startZ+depth;z+=Patch)
                    BuildPatch(x,z);
        }

        float Clearance(float x,float z)
        {
            x-=startX; z-=startZ;
            int i=(int)x, j=(int)z;
            return Mathf.Lerp(Mathf.Lerp(distance[i,j],distance[i+1,j],x-i),
                Mathf.Lerp(distance[i,j+1],distance[i+1,j+1],x-i),z-j);
        }

        bool NearLandmark(Vector3 spot)
        {
            spot.y = 0;
            foreach (var center in clearings)
                if ((spot-center).sqrMagnitude < 13*13) return true;
            return false;
        }

        bool Marsh(float x,float z,float d) =>
            (stage==2 || stage==3) && d>8 && d<24 && Noise(x,z,.073f)>.51f;

        float Height(float x,float z,float d)
        {
            if (Marsh(x,z,d)) return -.13f;
            float hills = .22f + Noise(x,z,.046f)*.8f + Noise(x,z,.13f)*.16f;
            return -.043f + Mathf.Max(0,d-7.4f)*hills*(.14f+(stage>=4 ? .71f : .32f)*Mathf.SmoothStep(0,1,(d-15)/32));
        }

        void KeepSolid(int first)
        {
            if (stage < 0) return; // Menu backdrop
            for (int i=first; i<vertices.Count; i++)
            {
                triangles.Add(solids.Count);
                solids.Add(vertices[i]);
            }
        }

        void BuildPatch(int x,int z)
        {
            solids.Clear(); triangles.Clear();
            vertices.Clear(); normals.Clear(); colors.Clear(); indices.Clear();
            for(int i=x;i<x+Patch;i++)
                for(int j=z;j<z+Patch;j++)
                {
                    float d=distance[i-startX,j-startZ];
                    if(d<2.7f) continue;
                    var p=Ground(i,j); var q=Ground(i,j+1); var r=Ground(i+1,j+1); var s=Ground(i+1,j);
                    var moss=Color.Lerp(Tint(0x39734a),Tint(0xa8c95d),Noise(i,j,.14f));
                    var soil=Color.Lerp(Tint(0x997758),Tint(0xe7b879),R());
                    Color c=Color.Lerp(soil,moss,Mathf.Clamp01(d-4.8f+R(-.55f,.55f)));
                    c*=Mathf.Lerp(1,.65f,Mathf.InverseLerp(6,13,d));
                    Tri(p,q,r,c); Tri(p,r,s,c*R(.93f,1.06f));
                    if (d>=6) KeepSolid(vertices.Count-6);
                    if (Marsh(i+.5f,j+.5f,d))
                    {
                        // A level surface intersects the sloping bank at its edges.
                        var water = Color.Lerp(Tint(0x397978),Tint(0x8fd4d8),Noise(i,j,.22f));
                        var corner = new Vector3(i,.015f,j);
                        Tri(corner,corner+Vector3.forward,corner+Vector3.one-up,water);
                        Tri(corner,corner+Vector3.one-up,corner+Vector3.right,water*.96f);
                        if (R()<.28f)
                        {
                            var reed=corner+new Vector3(.5f,0,.5f);
                            Grass(reed,.67f);
                            Limb(reed,reed+up*.96f,.024f,.018f,Tint(0x39734a),4);
                            Limb(reed+up*.81f,reed+up*1.1f,.05f,.042f,Tint(0x884227),5);
                        }
                        continue;
                    }
                    if(d<4 || d>18) continue;
                    for(int k=0;k<3;k++)
                    {
                        float u=i+R(),v=j+R(),gap=Clearance(u,v);
                        if(gap<Verge+.28f || gap>16) continue;
                        var spot=new Vector3(u,Height(u,v,gap)-.035f,v);
                        float t=R();
                        float patch=Noise(u,v,.19f);
                        if(gap<5.65f)
                        {
                            if(t<.33f) Stone(spot,R(.07f,.21f));
                            else if(t<.53f) Grass(spot,.2f);
                        }
                        else if(t<.05f && gap>7.6f) Stone(spot,R(.4f,1.25f));
                        else if(t<.14f && gap>6.3f && patch>.44f) Shrub(spot,R(.3f,.85f));
                        else if(t<.64f)
                        {
                            float h=R(.22f,.58f);
                            Grass(spot,h);
                            if(t<.32f && patch<.39f) Flowers(spot,h);
                        }
                    }
                }

            for(int i=x;i<x+Patch;i+=4)
                for(int j=z;j<z+Patch;j+=4)
                {
                    float u=i+R(.55f,3.45f),v=j+R(.55f,3.45f),d=Clearance(u,v);
                    var spot=new Vector3(u,Height(u,v,d)-.18f,v);
                    if(d<7.6f || NearLandmark(spot) || Marsh(u,v,d)) continue;
                    if(stage==0 && d<28)
                    {
                        if (R()<.45f) continue;
                        int first = vertices.Count;
                        Limb(spot,spot+up*2.7f,.24f,.13f,Tint(0x804832));
                        KeepSolid(first);
                        var crown=spot+up*3;
                        Clump(crown,new Vector3(1.9f,1.8f,1.9f),Tint(0x87ae45));
                        for(int fruit=0;fruit<7;fruit++)
                            Clump(crown+Radial(fruit*.9f)*1.58f+up*R(-.44f,.56f),
                                Vector3.one*.17f,Tint(fruit%2==0?0xc86f45:0xf2c75c));
                        continue;
                    }
                    if(stage>=4 && d>13 && d<40 && Noise(u,v,.039f)>.49f)
                    {
                        float height=R(3,7)+.27f*(d-13);
                        Clump(spot+up*height*.22f,new Vector3(4,height,4),
                            Color.Lerp(Tint(0x536064),Tint(0x998375),R()));
                        continue;
                    }
                    float grove=Noise(u,v,.047f);
                    if(d<21 && R()<.19f)
                    {
                        if(d>9 && grove<.52f) Stone(spot,R(1.15f,2.35f));
                        else Pine(spot,R(2.3f,5.5f),false);
                        continue;
                    }
                    if(d<13 && grove<.31f) { Shrub(spot,.9f); continue; }
                    float h=R(7.2f,16.8f);
                    if(d>30) h*=1.24f;
                    if(d<26 && grove>.51f && R()<.62f) Birch(spot,h*.72f);
                    else Pine(spot,h,d>28);
                }
            if(vertices.Count==0) return;
            var mesh=new Mesh {name="Woodland patch"};
            if(vertices.Count>65535) mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.UploadMeshData(true);
            patches.Add(mesh);
            var obj=new GameObject("Grove",typeof(MeshFilter),typeof(MeshRenderer));
            obj.transform.SetParent(root,false);
            obj.GetComponent<MeshFilter>().sharedMesh=mesh;
            obj.GetComponent<MeshRenderer>().sharedMaterial=material;
            if (solids.Count == 0) return;
            var terrain = new Mesh { name = "Solid woodland" };
            terrain.SetVertices(solids);
            terrain.SetTriangles(triangles,0);
            patches.Add(terrain);
            obj.AddComponent<MeshCollider>().sharedMesh = terrain;
        }

        Vector3 Ground(int x,int z) => new(x, Height(x,z,distance[x-startX,z-startZ]),z);

        void Tri(Vector3 p,Vector3 q,Vector3 r,Color color)
        {
            var n=Vector3.Cross(q-p,r-p).normalized;
            int index=vertices.Count;
            vertices.Add(p); vertices.Add(q); vertices.Add(r);
            normals.Add(n); normals.Add(n); normals.Add(n);
            Color32 c=color;
            colors.Add(c); colors.Add(c); colors.Add(c);
            indices.Add(index); indices.Add(index+1); indices.Add(index+2);
        }

        void Limb(Vector3 p,Vector3 end,float width,float tip,Color color,int sides=6)
        {
            var axis=(end-p).normalized;
            var right=Vector3.Cross(axis,Vector3.forward).normalized;
            var across=Vector3.Cross(right,axis);
            for(int i=0;i<sides;i++)
            {
                float angle=i*2*Mathf.PI/sides;
                var dir=right*Mathf.Cos(angle)+across*Mathf.Sin(angle);
                a[i]=p+dir*width;
                b[i]=end+dir*tip;
            }
            for(int i=0;i<sides;i++)
            {
                int j=(i+1)%sides;
                Tri(a[i],b[i],a[j],color);
                Tri(a[j],b[i],b[j],color);
            }
        }

        void Pine(Vector3 p,float h,bool far)
        {
            float bare=R()<.45f?.35f:.18f;
            float radius=Mathf.Min(2.55f,h*R(.135f,.208f));
            var lean=Radial(R(0,6.28f))*R(0,.63f);
            var bark=Tint(0x6e4936)*R(.68f,1.14f);
            int first = vertices.Count;
            Limb(p,p+up*h*.76f+lean*.76f,h*.018f,h*.006f,bark,far?4:7);
            KeepSolid(first);
            var pine=Color.Lerp(Tint(0x25452f),Tint(0x39734a),R());
            int layers=far?4:random.Next(5,8);
            int count=far?7:12;
            for(int k=0;k<layers;k++)
            {
                float t=(float)k/layers;
                float fraction=bare+(1-bare)*t;
                var center=p+up*(h*fraction)+lean*fraction;
                float r=radius*(1-.76f*t)*R(.89f,1.1f);
                float phase=R(0,6.28f);
                var apex=center+up*(h*Mathf.Min(1-fraction,(1-bare)*2.35f/layers));
                var needles=pine*Mathf.Lerp(.67f,1.38f,t);
                for(int i=0;i<count;i++)
                {
                    var dir=Radial(phase+i*2*Mathf.PI/count);
                    float spread=far?R(.86f,1.05f):i%2==0?R(.96f,1.14f):R(.54f,.79f);
                    a[i]=center+dir*r*spread+up*r*(.82f-spread)*.76f;
                }
                for(int i=0;i<count;i++)
                {
                    int j=(i+1)%count;
                    Tri(a[i],apex,a[j],needles*R(.92f,1.09f));
                    if(!far) Tri(a[i],a[j],center+up*r*.16f,needles*.62f);
                }
            }
        }

        void Birch(Vector3 p,float h)
        {
            var delta=up*h+Radial(R(0,6.28f))*R(0,1.35f);
            float w=h*.015f;
            var bark=Tint(0xd8cfb4);
            int first = vertices.Count;
            Limb(p,p+delta*.91f,w,w*.34f,bark);
            KeepSolid(first);
            for(int i=0;i<12;i++)
            {
                var dir=Radial(R(0,6.28f));
                float t=R(.04f,.62f);
                var mark=p+delta*t+dir*w*(1-t*.68f);
                var side=Vector3.Cross(dir,up)*w*.91f;
                Tri(mark-side,mark+side,mark+up*R(.04f,.17f),Tint(0x423b33));
            }
            var leaf=Color.Lerp(Tint(0x629037),Tint(0xb0b544),R());
            for(int k=0;k<5;k++)
            {
                float t=.35f+k*.105f;
                var end=p+delta*(t+.17f)+Radial(k*2.4f)*R(.95f,1.58f);
                Limb(p+delta*t,end,w*.44f,w*.18f,bark*.75f,4);
                Clump(end,new Vector3(1.4f,1.72f,1.38f)*R(.74f,1.24f),leaf*R(.74f,1.08f));
            }
            Clump(p+delta*.95f,new Vector3(1.72f,2.1f,1.7f),leaf*1.12f);
        }

        void Clump(Vector3 p,Vector3 size,Color c)
        {
            const int n=7;
            float phase=R(0,6.28f);
            for(int i=0;i<n;i++)
            {
                var dir=Radial(phase+i*2*Mathf.PI/n);
                a[i]=p+Vector3.Scale(dir*R(.78f,1.15f)-up*R(.08f,.47f),size);
                b[i]=p+Vector3.Scale(dir*R(.52f,.91f)+up*R(.38f,.8f),size);
            }
            var top=p+up*size.y; var bottom=p-up*size.y*.74f;
            for(int i=0;i<n;i++)
            {
                int j=(i+1)%n;
                Tri(a[i],a[j],bottom,c*.74f);
                Tri(a[i],b[i],a[j],c*.86f);
                Tri(a[j],b[i],b[j],c);
                Tri(b[i],top,b[j],c*1.12f);
            }
        }

        void Stone(Vector3 p,float size)
        {
            var rock=Color.Lerp(Tint(0x666d73),Tint(0xb0a18b),R());
            if(size<.25f)
            {
                var edge=Radial(R(0,6.28f))*size;
                var tip=p+up*size*.68f;
                var side=Vector3.Cross(up,edge)*.65f;
                Tri(p+side,tip,p-edge,rock);
                Tri(p+edge,tip,p+side,rock*.91f);
                Tri(p-side,tip,p+edge,rock);
                Tri(p-edge,tip,p-side,rock*.75f);
                return;
            }
            int first = vertices.Count;
            Clump(p+up*size*.16f,new Vector3(1,R(.55f,1.11f),R(.57f,1.1f))*size,rock);
            KeepSolid(first);
        }

        void Shrub(Vector3 p,float size)
        {
            var leaves=Color.Lerp(Tint(0x356639),Tint(0x9ea937),R());
            for(int i=0;i<3;i++)
                Clump(p+Radial(i*2.1f)*size*.54f+up*size*.38f,
                    new Vector3(.76f,R(.56f,1.02f),.74f)*size,leaves*R(.78f,1.17f));
        }

        void Grass(Vector3 p,float h)
        {
            var c=Color.Lerp(Tint(0x688733),Tint(0xd2be62),R());
            for(int k=0;k<8;k++)
            {
                var d=Radial(k*2.4f);
                var start=p+d*h*.24f;
                var side=Vector3.Cross(up,d)*h*.14f;
                Tri(start+side,start+d*h*R(.25f,1)+up*h*R(.6f,1.5f),start-side,c*R(.77f,1.1f));
            }
        }

        void Flowers(Vector3 p,float h)
        {
            var petals=R()<.53f?Tint(0xf2c75c):Tint(0xfffbe2);
            for(int i=0;i<4;i++)
            {
                var tip=p+Radial(i*2.4f)*.23f+up*(h+R(.04f,.24f));
                Tri(p,tip,p+Vector3.right*.034f,Tint(0x677c34));
                var edge=Radial(i*2.4f)*.095f+up*.048f;
                var side=Vector3.Cross(edge,up);
                Tri(tip+side,tip+edge,tip-side,petals);
                Tri(tip-side,tip-edge,tip+side,petals);
            }
        }

        public void Dispose()
        {
            foreach(var mesh in patches) Object.Destroy(mesh);
            Object.Destroy(material);
        }
    }
}
