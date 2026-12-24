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
        System.Random random = new(472901);
        readonly List<Vector3> solids = new();
        readonly List<int> triangles = new();
        readonly List<Mesh> patches = new();
        readonly List<Vector3> vertices = new(36000);
        readonly List<Vector3> normals = new(36000);
        readonly List<Color32> colors = new(36000);
        readonly List<int> indices = new(36000);
        readonly Material material;
        readonly Vector3 up = Vector3.up;
        readonly float[,] distance;
        int startX, startZ;
        readonly TrackPath track;
        readonly float[,] levels;
        readonly Dictionary<Vector2Int,List<int>> nearby = new();
        readonly Dictionary<Vector2Int, (Vector3 center, Quaternion rotation, bool logs)> obstacles = new();
        readonly Dictionary<Vector2Int,GameObject> active = new();
        readonly List<Vector2Int> retired = new();
        bool initialized;
        Vector2Int last = new(int.MinValue,int.MinValue);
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
            track = path;
            distance = new float[Patch+1,Patch+1];
            levels = new float[Patch+1,Patch+1];
            // Index short road segments once. Only build terrain beside the current car.
            for(int i=-20;i<path.length+20;i+=5)
            {
                var cell = Cell(path.Point(i));
                for(int dx=-5;dx<=5;dx++)
                    for(int dz=-5;dz<=5;dz++)
                    {
                        var key = cell + new Vector2Int(dx,dz);
                        if (!nearby.TryGetValue(key,out var list)) nearby.Add(key,list=new List<int>());
                        list.Add(i);
                    }
            }
            PlaceObstacles();
            Follow(0);
            initialized=true;
        }

        void PlaceObstacles()
        {
            // Metres from the start. Negative marks select the left verge.
            // Leave room around landmarks, puddles, the bridge and the finish.
            int[] rocks = {
                -220, -530, 715, -1085, 1275, 1655, -2000, -2360, 2565,
                -2990, 3080, 3320, -3465, 3890, -4095, 4230, -4390, 4635,
                -4785, 5155, -5275, 5510, -5675, 6065, -6450, 6880, -7010
            };
            int[] timber = { 345, -880, 1475, -1825, 2210, -3675, 4975, 5895, -6265, 6635, -7190, 7375 };

            void Place(int mark, bool logs)
            {
                int metres = Mathf.Abs(mark);
                var rotation = Quaternion.LookRotation(track.Direction(metres));
                float offset = Verge + (logs ? .12f : .36f);
                var center = track.Point(metres) + rotation * Vector3.right * (Mathf.Sign(mark) * offset);
                obstacles.Add(Cell(center), (center, rotation, logs));
            }

            foreach (int mark in rocks) Place(mark, false);
            foreach (int mark in timber) Place(mark, true);
        }

        static Vector2Int Cell(Vector3 p) => new(Mathf.FloorToInt(p.x/Patch), Mathf.FloorToInt(p.z/Patch));

        public void Follow(float progress)
        {
            var cell = Cell(track.Point(progress));
            if (cell==last) return;
            int budget=3;
            retired.Clear();
            foreach(var pair in active)
                if(Mathf.Abs(pair.Key.x-cell.x)>8 || Mathf.Abs(pair.Key.y-cell.y)>8)
                    retired.Add(pair.Key);
            foreach(var key in retired)
            {
                var obj=active[key];
                var mesh=obj.GetComponent<MeshFilter>().sharedMesh;
                if (obj.TryGetComponent<MeshCollider>(out var collider))
                {
                    patches.Remove(collider.sharedMesh);
                    Object.Destroy(collider.sharedMesh);
                }
                patches.Remove(mesh);
                Object.Destroy(mesh);
                Object.Destroy(obj);
                active.Remove(key);
            }
            for(int dx=-7;dx<=7;dx++)
                for(int dz=-7;dz<=7;dz++)
                {
                    var key=cell+new Vector2Int(dx,dz);
                    if(active.ContainsKey(key)||!nearby.TryGetValue(key,out var list)) continue;
                    startX=key.x*Patch;
                    startZ=key.y*Patch;
                    random=new System.Random(unchecked(472901+startX*73856093+startZ*19349663));
                    for(int i=0;i<=Patch;i++)
                        for(int j=0;j<=Patch;j++) distance[i,j]=float.MaxValue;
                    foreach(int k in list)
                    {
                        var a=track.Point(k);
                        var v=track.Point(k+5)-a;
                        float inverse=1/(v.x*v.x+v.z*v.z);
                        for(int i=0;i<=Patch;i++)
                            for(int j=0;j<=Patch;j++)
                            {
                                float x=startX+i-a.x, z=startZ+j-a.z;
                                float t=Mathf.Clamp01((x*v.x+z*v.z)*inverse);
                                x-=t*v.x; z-=t*v.z;
                                float d=x*x+z*z;
                                if(d>=distance[i,j]) continue;
                                distance[i,j]=d;
                                levels[i,j]=a.y+t*v.y;
                            }
                    }
                    for(int i=0;i<=Patch;i++)
                        for(int j=0;j<=Patch;j++) distance[i,j]=Mathf.Sqrt(distance[i,j]);
                    BuildPatch(startX,startZ);
                    if(initialized && --budget==0) return;
                }
            last=cell;
        }

        float SampleGrid(float[,] grid, float x, float z)
        {
            // World coordinates can round to the last vertex. Use the final cell
            // with a weight of one there, keeping all four samples inside the grid.
            float u = x - startX;
            float v = z - startZ;
            int i = Mathf.Clamp((int)u, 0, grid.GetLength(0) - 2);
            int j = Mathf.Clamp((int)v, 0, grid.GetLength(1) - 2);
            return Mathf.Lerp(Mathf.Lerp(grid[i,j], grid[i+1,j], u-i),
                Mathf.Lerp(grid[i,j+1], grid[i+1,j+1], u-i), v-j);
        }

        float Clearance(float x, float z) => SampleGrid(distance, x, z);

        float Height(float x,float z,float d)
        {
            float hills = .22f + Noise(x,z,.046f)*.8f + Noise(x,z,.13f)*.16f;
            float baseY = levels == null ? 0 : SampleGrid(levels, x, z);
            return baseY - .065f + Mathf.Max(0,d-7.4f)*hills*(.14f+.32f*Mathf.SmoothStep(0,1,(d-15)/32));
        }

        void KeepSolid(int first)
        {
            if (track == null) return;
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
                    if(d<Verge-1.6f) continue;
                    var p=Ground(i,j); var q=Ground(i,j+1); var r=Ground(i+1,j+1); var s=Ground(i+1,j);
                    var moss=Color.Lerp(Tint(0x425539),Tint(0x9ba94d),Noise(i,j,.14f));
                    var soil=Color.Lerp(Tint(0x997758),Tint(0xc7a978),R());
                    Color c=Color.Lerp(soil,moss,Mathf.Clamp01(d-Verge-.3f+R(-.55f,.55f)));
                    c*=Mathf.Lerp(1,.65f,Mathf.InverseLerp(6,13,d));
                    Tri(p,q,r,c); Tri(p,r,s,c*R(.93f,1.06f));
                    if (d>=7) KeepSolid(vertices.Count-6);
                    if(d<Verge-.5f || d>18) continue;
                    for(int k=0;k<3;k++)
                    {
                        float u=i+R(),v=j+R(),gap=Clearance(u,v);
                        if(gap<Verge+.28f || gap>16) continue;
                        var spot=new Vector3(u,Height(u,v,gap)-.035f,v);
                        float t=R();
                        float patch=Noise(u,v,.19f);
                        if(gap<Verge+1.15f)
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
                    if(d<7.6f) continue;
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
            // Add these last so the seeded placement of the original forest stays identical.
            if (obstacles.TryGetValue(new Vector2Int(x / Patch, z / Patch), out var obstacle))
            {
                var forward = obstacle.rotation * Vector3.forward;
                if (obstacle.logs)
                {
                    LogPile(obstacle.center, obstacle.rotation);
                }
                else
                {
                    Stone(obstacle.center, R(.85f, 1.08f));
                    Stone(obstacle.center - forward * 1.25f, R(.40f, .58f));
                    Stone(obstacle.center + forward * 1.36f, R(.52f, .73f));
                }
            }
            if(vertices.Count==0) return;
            var mesh=new Mesh {name="Woodland patch"};
            if(vertices.Count>65535) mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.UploadMeshData(true);
            patches.Add(mesh);
            var obj=new GameObject("Grove",typeof(MeshFilter),typeof(MeshRenderer));
            if(track!=null) active.Add(new Vector2Int(x/Patch,z/Patch),obj);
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
            var pine=Color.Lerp(Tint(0x235d53),Tint(0x628336),R());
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

        void LogPile(Vector3 center, Quaternion rotation)
        {
            const int sides = 10;
            const float radius = .28f;
            int first = vertices.Count;
            var forward = rotation * Vector3.forward;
            var cut = Tint(0xe4b879);
            // Three logs on the ground, two above them and a single top log.
            for (int row = 0; row < 3; row++)
            {
                for (int log = 0; log < 3 - row; log++)
                {
                    float lateral = (2 * log + row - 2) * radius;
                    var middle = center + rotation * new Vector3(lateral, .22f + row * .485f, 0);
                    var start = middle - forward * R(1.7f, 2.1f);
                    var end = middle + forward * R(1.7f, 2.1f);
                    var bark = Color.Lerp(Tint(0x513627), Tint(0x906345), R());
                    for (int i = 0; i < sides; i++)
                    {
                        float angle = 2 * Mathf.PI * i / sides;
                        var radial = rotation * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                        a[i] = start + radial * radius;
                        b[i] = end + radial * radius;
                    }
                    for (int i = 0; i < sides; i++)
                    {
                        int j = (i + 1) % sides;
                        var strip = bark * R(.78f, 1.12f);
                        Tri(a[i], a[j], b[i], strip);
                        Tri(a[j], b[j], b[i], strip);
                        Tri(start, a[j], a[i], cut);
                        Tri(end, b[i], b[j], cut);
                    }
                }
            }
            KeepSolid(first);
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
            var petals=R()<.53f?Tint(0xff9929):Tint(0xfffbe2);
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
