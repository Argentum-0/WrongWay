using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using WrongWay;

public static class UpgradeDriverTurn
{
    const string Root="Assets/WrongWay/";
    static Material road,grass,paint,ink,amber;
    static TMP_FontAsset font;
    public static string Apply()
    {
        var scene=EditorSceneManager.OpenScene(Root+"Scenes/StraightTrack.unity");
        if(GameObject.Find("TurnTrack")!=null) throw new Exception("Upgrade already applied; edit existing objects.");
        road=Load("Road");grass=Load("Grass");paint=Load("RoadPaint");ink=Load("Ink");amber=Load("Amber");
        font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        var legacy=new GameObject("LegacyStraightGeometry");
        foreach(var root in scene.GetRootGameObjects())
            if(root!=legacy && root.name!="PlayerCar" && root.name!="UI" && root.name!="RaceSession" && root.name!="DriverVision" && root.name!="AfternoonSun" && root.GetComponent<UnityEngine.EventSystems.EventSystem>()==null) root.transform.SetParent(legacy.transform,true);
        legacy.SetActive(false);
        var path=new GameObject("TurnTrack").AddComponent<TrackPath>();
        var race=UnityEngine.Object.FindFirstObjectByType<RaceSession>();race.path=path;race.finishDistance=path.length;
        var ground=Box("WideGround",new Vector3(-100,-.3f,300),new Vector3(720,.5f,850),grass,path.transform);ground.AddComponent<BoxCollider>();
        Ribbon(path,"RoadSurface",-6,6,0,road,true);
        Ribbon(path,"LeftEdge",-5.56f,-5.44f,.018f,paint,false);Ribbon(path,"RightEdge",5.44f,5.56f,.018f,paint,false);
        for(float s=-24;s<630;s+=12)
        {
            var dash=Box("CenterDash",path.Point(s)+Vector3.up*.025f,new Vector3(.13f,.02f,4),paint,path.transform);dash.transform.rotation=Quaternion.LookRotation(path.Direction(s));
        }
        for(float s=15;s<630;s+=25)
        {
            Vector3 right=Vector3.Cross(Vector3.up,path.Direction(s));
            foreach(int side in new[]{-1,1})
            {
                var p=path.Point(s)+right*(side*6.6f);
                Box("RoadPost",p+Vector3.up*.5f,new Vector3(.15f,1,.15f),paint,path.transform);
                var marker=Box("Reflector",p+Vector3.up*.84f-path.Direction(s)*.09f,new Vector3(.17f,.15f,.025f),amber,path.transform);marker.transform.rotation=Quaternion.LookRotation(path.Direction(s));
            }
        }
        // Three outside markers make the new bend readable without extra scenery.
        for(int i=0;i<3;i++)
        {
            float s=path.TurnStart+path.TurnLength*(.2f+i*.3f);var p=path.Point(s)+Vector3.Cross(Vector3.up,path.Direction(s))*7;
            var sign=Box("BendMarker",p+Vector3.up*1.1f,new Vector3(.6f,.8f,.12f),amber,path.transform);sign.transform.rotation=Quaternion.LookRotation(path.Direction(s));
        }
        var finish=new GameObject("FinishGate");finish.transform.SetParent(path.transform);finish.transform.position=path.Point(path.length);finish.transform.rotation=Quaternion.LookRotation(path.Direction(path.length));
        for(int x=-6;x<6;x++)for(int z=0;z<2;z++) Box("Checker",new Vector3(x+.5f,.035f,z),new Vector3(1,.025f,1),(x+z)%2==0?paint:ink,finish.transform);
        Box("LeftPost",new Vector3(-6.3f,3,1),new Vector3(.35f,6,.35f),amber,finish.transform);Box("RightPost",new Vector3(6.3f,3,1),new Vector3(.35f,6,.35f),amber,finish.transform);Box("Beam",new Vector3(0,6,1),new Vector3(13,.8f,.4f),ink,finish.transform);
        var finishText=new GameObject("FinishLabel",typeof(TextMeshPro));finishText.transform.SetParent(finish.transform,false);finishText.transform.localPosition=new Vector3(0,6,.76f);var ft=finishText.GetComponent<TextMeshPro>();ft.font=font;ft.text="FINISH";ft.fontSize=4;ft.alignment=TextAlignmentOptions.Center;ft.color=paint.color;ft.rectTransform.sizeDelta=new Vector2(6,.7f);
        Cockpit(race);
        Cue(race);
        race.ui.hudPanel.transform.Find("Stage").GetComponent<TMP_Text>().text="01  /  LEFT FORTY-FIVE";
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        EditorSceneManager.OpenScene(Root+"Scenes/MainMenu.unity");
        GameObject.Find("UI/Home/StageTag").GetComponent<TMP_Text>().text="01   /   LEFT FORTY-FIVE\n600 METRES  ·  45 SECONDS";
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();
        return "Driver cockpit, animated wheel, 600m track with 45-degree left bend, sliding pace note created.";
    }
    static Material Load(string n)=>AssetDatabase.LoadAssetAtPath<Material>(Root+"Materials/"+n+".mat");
    static GameObject Box(string n,Vector3 p,Vector3 scale,Material m,Transform parent)
    {
        var go=new GameObject(n,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(parent,false);go.transform.localPosition=p;go.transform.localScale=scale;go.GetComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Cube.fbx");go.GetComponent<MeshRenderer>().sharedMaterial=m;return go;
    }
    static void Ribbon(TrackPath path,string name,float left,float right,float y,Material mat,bool collider)
    {
        const int count=331;var vertices=new Vector3[count*2];var triangles=new int[(count-1)*6];
        for(int i=0;i<count;i++)
        {
            float s=-30+i*2;var p=path.Point(s)+Vector3.up*y;var side=Vector3.Cross(Vector3.up,path.Direction(s));vertices[i*2]=p+side*left;vertices[i*2+1]=p+side*right;
            if(i<count-1){int k=i*6,a=i*2;triangles[k]=a;triangles[k+1]=a+2;triangles[k+2]=a+1;triangles[k+3]=a+1;triangles[k+4]=a+2;triangles[k+5]=a+3;}
        }
        var mesh=new Mesh{name=name};mesh.vertices=vertices;mesh.triangles=triangles;mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,Root+"Art/"+name+"Turn.asset");
        var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(path.transform,false);go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterial=mat;if(collider)go.AddComponent<MeshCollider>().sharedMesh=mesh;
    }
    static void Cockpit(RaceSession race)
    {
        var player=race.car.transform;var camera=Camera.main.transform;camera.localPosition=new Vector3(-.38f,1.42f,-.6f);camera.localRotation=Quaternion.Euler(4,0,0);Camera.main.fieldOfView=65;
        var hood=player.Find("PrototypeHood");hood.localPosition=new Vector3(0,.92f,1.5f);hood.localScale=new Vector3(1.65f,.1f,1.1f);
        var dash=player.Find("Dashboard");dash.localPosition=new Vector3(0,1,.42f);dash.localScale=new Vector3(1.9f,.25f,.65f);
        var cockpit=new GameObject("DriverCockpit");cockpit.transform.SetParent(player,false);
        Box("LeftWindshieldPillar",new Vector3(-.96f,1.52f,.4f),new Vector3(.075f,1.1f,.08f),ink,cockpit.transform).transform.localRotation=Quaternion.Euler(-18,0,-4);
        Box("RightWindshieldPillar",new Vector3(.96f,1.52f,.4f),new Vector3(.075f,1.1f,.08f),ink,cockpit.transform).transform.localRotation=Quaternion.Euler(-18,0,4);
        Box("WindshieldTop",new Vector3(0,2.02f,.55f),new Vector3(2.05f,.08f,.1f),ink,cockpit.transform);
        var pivot=new GameObject("SteeringWheel");pivot.transform.SetParent(cockpit.transform,false);pivot.transform.localPosition=new Vector3(-.38f,1.14f,.08f);pivot.transform.localRotation=Quaternion.Euler(18,0,0);
        var rim=new GameObject("Rim",typeof(MeshFilter),typeof(MeshRenderer));rim.transform.SetParent(pivot.transform,false);rim.GetComponent<MeshFilter>().sharedMesh=WheelMesh();rim.GetComponent<MeshRenderer>().sharedMaterial=ink;
        for(int i=0;i<3;i++){float angle=i*120;var spoke=Box("Spoke",Quaternion.Euler(0,0,angle)*new Vector3(.105f,0,0),new Vector3(.21f,.035f,.025f),paint,pivot.transform);spoke.transform.localRotation=Quaternion.Euler(0,0,angle);}
        Box("Hub",Vector3.zero,new Vector3(.12f,.1f,.055f),ink,pivot.transform);Box("TopMarker",new Vector3(0,.22f,-.003f),new Vector3(.035f,.04f,.045f),amber,pivot.transform);
        var animation=cockpit.AddComponent<DriverCockpit>();animation.car=race.car;animation.steeringWheel=pivot.transform;
        var readouts=new GameObject("DashboardReadouts",typeof(RectTransform),typeof(Canvas));readouts.transform.SetParent(cockpit.transform,false);readouts.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;readouts.transform.localPosition=new Vector3(.28f,1.12f,.065f);readouts.transform.localScale=Vector3.one*.0016f;
        var panel=race.ui.hudPanel.transform.Find("InstrumentPanel");panel.SetParent(readouts.transform,false);panel.GetComponent<RectTransform>().anchoredPosition=Vector2.zero;
    }
    static Mesh WheelMesh()
    {
        const int segments=64,sides=10;var v=new Vector3[segments*sides];var t=new int[segments*sides*6];
        for(int i=0;i<segments;i++)for(int j=0;j<sides;j++)
        {
            float a=i*Mathf.PI*2/segments,b=j*Mathf.PI*2/sides;float r=.22f+.022f*Mathf.Cos(b);int k=i*sides+j;v[k]=new Vector3(r*Mathf.Cos(a),r*Mathf.Sin(a),.022f*Mathf.Sin(b));int next=((i+1)%segments)*sides+j,jnext=i*sides+(j+1)%sides,diag=((i+1)%segments)*sides+(j+1)%sides;int z=k*6;t[z]=k;t[z+1]=next;t[z+2]=jnext;t[z+3]=jnext;t[z+4]=next;t[z+5]=diag;
        }
        var m=new Mesh{name="SteeringWheelRim"};m.vertices=v;m.triangles=t;m.RecalculateNormals();m.RecalculateBounds();AssetDatabase.CreateAsset(m,Root+"Art/SteeringWheelRim.asset");return m;
    }
    static void Cue(RaceSession race)
    {
        var go=new GameObject("TurnPaceNote",typeof(RectTransform),typeof(UnityEngine.UI.Image));var rect=go.GetComponent<RectTransform>();rect.SetParent(race.ui.transform,false);rect.anchorMin=rect.anchorMax=new Vector2(.5f,1);rect.pivot=new Vector2(.5f,1);rect.sizeDelta=new Vector2(390,90);rect.anchoredPosition=new Vector2(0,120);go.GetComponent<UnityEngine.UI.Image>().color=ink.color;go.GetComponent<UnityEngine.UI.Image>().raycastTarget=false;
        var icon=new GameObject("LeftArrow",typeof(RectTransform),typeof(UnityEngine.UI.RawImage));var ir=icon.GetComponent<RectTransform>();ir.SetParent(rect,false);ir.anchoredPosition=new Vector2(-145,0);ir.sizeDelta=new Vector2(65,65);icon.GetComponent<RawImage>().texture=ArrowTexture();icon.GetComponent<RawImage>().raycastTarget=false;
        Text(rect,"Direction","LEFT 45°",new Vector2(35,15),27,paint.color);var label=Text(rect,"Distance","IN 110 M",new Vector2(35,-20),21,amber.color);
        var cue=go.AddComponent<TurnCue>();cue.race=race;cue.banner=rect;cue.distanceLabel=label;
    }
    static TMP_Text Text(Transform parent,string name,string text,Vector2 position,int size,Color color)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));var r=go.GetComponent<RectTransform>();r.SetParent(parent,false);r.anchoredPosition=position;r.sizeDelta=new Vector2(255,38);var label=go.GetComponent<TextMeshProUGUI>();label.font=font;label.fontStyle=FontStyles.Bold;label.fontSize=size;label.color=color;label.text=text;label.alignment=TextAlignmentOptions.Center;label.raycastTarget=false;return label;
    }
    static Texture2D ArrowTexture()
    {
        var points=new[]{new Vector2(70,12),new Vector2(88,12),new Vector2(88,59),new Vector2(55,92),new Vector2(72,92),new Vector2(72,110),new Vector2(25,110),new Vector2(25,63),new Vector2(43,63),new Vector2(43,80),new Vector2(70,53)};
        var texture=new Texture2D(128,128,TextureFormat.RGBA32,false);var pixels=new Color[128*128];
        for(int y=0;y<128;y++)for(int x=0;x<128;x++) {bool inside=false;for(int i=0,j=points.Length-1;i<points.Length;j=i++){var a=points[i];var b=points[j];if((a.y>y)!=(b.y>y)&&x<(b.x-a.x)*(y-a.y)/(b.y-a.y)+a.x)inside=!inside;}pixels[y*128+x]=inside?amber.color:Color.clear;}
        texture.SetPixels(pixels);texture.Apply();var path=Root+"Art/Left45Arrow.png";File.WriteAllBytes(path,texture.EncodeToPNG());AssetDatabase.ImportAsset(path);return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
