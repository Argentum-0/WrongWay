using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using TMPro;
using WrongWay;

public static class BuildPrototype
{
    const string Root = "Assets/WrongWay/";
    static Color Ink = Hex("172B32"), Cream = Hex("F3EBDD"), Gold = Hex("EBA442");
    static Material road, grass, paint, dark, orange, cream, carMat;
    static TMP_FontAsset font;
    static Color Hex(string s) { ColorUtility.TryParseHtmlString("#" + s, out var c); return c; }
    public static string All()
    {
        if (File.Exists(Root + "Scenes/MainMenu.unity")) throw new Exception("Scenes already exist; use a targeted edit instead.");
        TMP_PackageResourceImporter.ImportResources(true, false, false);
        AssetDatabase.Refresh();
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        road = Mat("Road", Hex("535D60")); grass = Mat("Grass", Hex("718568"));
        paint = Mat("RoadPaint", Cream); dark = Mat("Ink", Ink); orange = Mat("Amber", Gold); cream = Mat("Cream", Cream);
        carMat = Mat("KenneyCar", Color.white);
        carMat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Art/Kenney/Textures/colormap.png");
        MakeMenu(); MakeTrack();
        EditorBuildSettings.scenes = new[] {new EditorBuildSettingsScene(Root + "Scenes/MainMenu.unity", true), new EditorBuildSettingsScene(Root + "Scenes/StraightTrack.unity", true)};
        PlayerSettings.productName = "Wrong Way!"; PlayerSettings.companyName = "WrongWay Prototype";
        PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.runInBackground = true;
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene(Root + "Scenes/MainMenu.unity");
        return "Created MainMenu and StraightTrack, car prefab, materials, UI, volume profile and build settings.";
    }
    static Material Mat(string name, Color c)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.name = name; m.color = c; m.SetFloat("_Smoothness", 0.16f);
        AssetDatabase.CreateAsset(m, Root + "Materials/" + name + ".mat"); return m;
    }
    static GameObject Box(string n, Vector3 p, Vector3 scale, Material m, Transform parent = null)
    {
        var go = new GameObject(n); go.transform.SetParent(parent, false); go.transform.localPosition = p; go.transform.localScale = scale;
        var mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        var filter = go.AddComponent<MeshFilter>(); filter.sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = m; return go;
    }
    static void Ground(string name, Vector3 p, Vector3 size, Material m)
    { var go = Box(name,p,size,m); go.AddComponent<BoxCollider>(); }
    static void Environment(bool track)
    {
        RenderSettings.skybox = null; RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Hex("B8C7C5");
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = Hex("B8D6D8"); RenderSettings.fogStartDistance = 110; RenderSettings.fogEndDistance = 290;
        var light = new GameObject("AfternoonSun").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.5f; light.color = Hex("FFF0D5"); light.shadows = LightShadows.Soft; light.transform.rotation = Quaternion.Euler(40,-35,0);
        Ground("Ground", new Vector3(0,-.3f,300), new Vector3(160,.5f,760), grass);
        Ground("StraightRoad", new Vector3(0,-.075f,300), new Vector3(12,.15f,720), road);
        Box("LeftEdge",new Vector3(-5.5f,.012f,300),new Vector3(.12f,.015f,720),paint);
        Box("RightEdge",new Vector3(5.5f,.012f,300),new Vector3(.12f,.015f,720),paint);
        for(int z=-20; z<650; z+=12) Box("CenterDash",new Vector3(0,.015f,z),new Vector3(.13f,.02f,4),paint);
        for(int z=15; z<650; z+=25)
            foreach(int side in new[]{-1,1})
            {
                Box("RoadPost", new Vector3(side*6.6f,.5f,z), new Vector3(.15f,1,.15f),cream);
                Box("Reflector", new Vector3(side*6.6f,.84f,z-.09f), new Vector3(.17f,.15f,.025f),orange);
            }
        if(track)
        {
            for(int x=-6;x<6;x++) for(int z=0;z<2;z++) Box("FinishChecker",new Vector3(x+.5f,.025f,600+z),new Vector3(1,.02f,1),(x+z)%2==0?cream:dark);
            Box("FinishLeft",new Vector3(-6.3f,3,601),new Vector3(.35f,6,.35f),orange);
            Box("FinishRight",new Vector3(6.3f,3,601),new Vector3(.35f,6,.35f),orange);
            Box("FinishBeam",new Vector3(0,6,601),new Vector3(13,.8f,.4f),dark);
            WorldText("FINISH",new Vector3(0,6,600.76f),3.5f,.55f);
        }
    }
    static Camera CameraAt(Vector3 p, Vector3 look)
    {
        var c = new GameObject("Main Camera").AddComponent<Camera>(); c.tag="MainCamera"; c.transform.position=p; c.transform.LookAt(look);
        c.clearFlags=CameraClearFlags.SolidColor; c.backgroundColor=Hex("B8D6D8"); c.fieldOfView=65; c.nearClipPlane=.05f; c.farClipPlane=500;
        c.gameObject.AddComponent<AudioListener>(); c.GetUniversalAdditionalCameraData().renderPostProcessing=true; return c;
    }
    static GameObject CarModel(Transform parent)
    {
        var source=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Art/Kenney/hatchback-sports.fbx");
        var model=(GameObject)PrefabUtility.InstantiatePrefab(source); model.name="KenneyHatchback"; model.transform.SetParent(parent,false); model.transform.localScale=Vector3.one*1.5f;
        foreach(var r in model.GetComponentsInChildren<Renderer>()) r.sharedMaterial=carMat;
        return model;
    }
    static void MakeMenu()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        Environment(false); var car=CarModel(null); car.transform.position=new Vector3(-3,.02f,1); car.transform.rotation=Quaternion.Euler(0,-28,0);
        CameraAt(new Vector3(-5.5f,3.4f,7.4f),new Vector3(-.7f,.65f,0));
        var ui=CanvasUI(true); ui.homePanel=Panel(ui.transform,"Home",new Vector2(0,0),new Vector2(1280,720),new Color(0,0,0,0));
        var left=Panel(ui.homePanel.transform,"MenuCard",new Vector2(-365,0),new Vector2(470,650),new Color(Ink.r,Ink.g,Ink.b,.96f));
        Label(left.transform,"Eyebrow","RALLY / FIRST PROTOTYPE",new Vector2(0,256),new Vector2(390,32),17,Gold);
        Label(left.transform,"Title","WRONG\nWAY!",new Vector2(0,158),new Vector2(390,170),76,Cream);
        Label(left.transform,"Subtitle","ONE CAR. ONE STRAIGHT. LET'S GO.",new Vector2(0,48),new Vector2(390,32),15,Cream);
        var host=ButtonAt(left.transform,"HostGame","HOST GAME  /  COMING LATER",new Vector2(0,-24)); host.interactable=false;
        ui.play=ButtonAt(left.transform,"PlayOffline","PLAY OFFLINE",new Vector2(0,-94),true);
        ui.settings=ButtonAt(left.transform,"Settings","SETTINGS",new Vector2(0,-164)); ui.quit=ButtonAt(left.transform,"Quit","EXIT GAME",new Vector2(0,-234));
        Label(ui.homePanel.transform,"StageTag","01   /   THE STRAIGHT\n600 METRES  ·  45 SECONDS",new Vector2(330,-275),new Vector2(420,75),23,Ink);
        ui.settingsPanel=Panel(ui.transform,"SettingsPanel",Vector2.zero,new Vector2(1280,720),new Color(Ink.r,Ink.g,Ink.b,.97f));
        Label(ui.settingsPanel.transform,"Heading","SETTINGS",new Vector2(0,225),new Vector2(600,80),52,Gold);
        Label(ui.settingsPanel.transform,"VolumeTitle","MASTER VOLUME",new Vector2(0,130),new Vector2(500,40),23,Cream);
        ui.volume=SliderAt(ui.settingsPanel.transform,"Volume",new Vector2(0,80),new Vector2(430,24),true);
        ui.vision=ButtonAt(ui.settingsPanel.transform,"Vision","LIMITED VISION: OFF",new Vector2(0,-5)); ui.visionLabel=ui.vision.GetComponentInChildren<TMP_Text>();
        ui.fullscreen=ButtonAt(ui.settingsPanel.transform,"Fullscreen","FULLSCREEN: OFF",new Vector2(0,-85)); ui.fullscreenLabel=ui.fullscreen.GetComponentInChildren<TMP_Text>();
        ui.settingsBack=ButtonAt(ui.settingsPanel.transform,"Back","BACK",new Vector2(0,-205),true); ui.settingsPanel.SetActive(false);
        EditorSceneManager.SaveScene(scene,Root+"Scenes/MainMenu.unity");
    }
    static void MakeTrack()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single); Environment(true);
        var player=new GameObject("PlayerCar"); player.transform.position=new Vector3(0,.35f,0);
        var rb=player.AddComponent<Rigidbody>(); rb.mass=1100; rb.interpolation=RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic; rb.angularDamping=1.2f;
        var col=player.AddComponent<BoxCollider>(); col.center=new Vector3(0,.78f,0); col.size=new Vector3(1.7f,.8f,3.8f);
        var car=player.AddComponent<ArcadeCar>(); var model=CarModel(player.transform); foreach(var t in model.GetComponentsInChildren<Transform>()) t.gameObject.layer=8;
        car.wheels=new WheelCollider[4];
        for(int i=0;i<4;i++)
        {
            var w=new GameObject("WheelCollider"+i); w.transform.SetParent(player.transform,false); w.transform.localPosition=new Vector3(i%2==0?-.66f:.66f,.52f,i<2?1.215f:-1.215f);
            var wc=w.AddComponent<WheelCollider>(); wc.radius=.45f; wc.mass=25; wc.suspensionDistance=.2f;
            var spring=wc.suspensionSpring; spring.spring=35000; spring.damper=4500; spring.targetPosition=.5f; wc.suspensionSpring=spring;
            var friction=wc.sidewaysFriction; friction.stiffness=1.8f; wc.sidewaysFriction=friction;
            wc.ConfigureVehicleSubsteps(5,12,15); car.wheels[i]=wc;
        }
        var audio=player.AddComponent<AudioSource>(); audio.clip=EngineClip(); audio.loop=true; audio.playOnAwake=true; audio.spatialBlend=0;
        var camera=CameraAt(new Vector3(-.34f,1.45f,.3f),new Vector3(-.34f,1.4f,20)); camera.transform.SetParent(player.transform,false); camera.transform.localPosition=new Vector3(-.34f,1.45f,.3f); camera.transform.localRotation=Quaternion.Euler(3,0,0); camera.cullingMask &= ~(1<<8);
        Box("PrototypeHood",new Vector3(0,.92f,1.4f),new Vector3(1.55f,.15f,1.3f),orange,player.transform);
        Box("Dashboard",new Vector3(0,1.02f,.78f),new Vector3(1.65f,.26f,.22f),dark,player.transform);
        PrefabUtility.SaveAsPrefabAsset(player,Root+"Art/PlayerCar.prefab");
        var race=new GameObject("RaceSession").AddComponent<RaceSession>(); race.car=car;
        var vol=new GameObject("DriverVision").AddComponent<Volume>(); vol.isGlobal=true;
        var profile=ScriptableObject.CreateInstance<VolumeProfile>(); var dof=profile.Add<DepthOfField>(true); dof.mode.Override(DepthOfFieldMode.Gaussian); dof.gaussianStart.Override(15); dof.gaussianEnd.Override(35); dof.gaussianMaxRadius.Override(1.5f); dof.highQualitySampling.Override(true); dof.active=false;
        AssetDatabase.CreateAsset(profile,Root+"Materials/DriverVision.asset"); AssetDatabase.AddObjectToAsset(dof,profile); EditorUtility.SetDirty(profile); vol.sharedProfile=profile; race.visionVolume=vol;
        var ui=CanvasUI(false); race.ui=ui;
        ui.hudPanel=Panel(ui.transform,"HUD",Vector2.zero,new Vector2(1280,720),Color.clear);
        Label(ui.hudPanel.transform,"Stage","01  /  THE STRAIGHT",new Vector2(0,310),new Vector2(600,40),23,Ink);
        ui.distance=Label(ui.hudPanel.transform,"Distance","600 M TO FINISH",new Vector2(0,270),new Vector2(500,36),18,Ink);
        ui.progress=SliderAt(ui.hudPanel.transform,"Progress",new Vector2(0,240),new Vector2(450,7),false);
        var dash=Panel(ui.hudPanel.transform,"InstrumentPanel",new Vector2(0,-284),new Vector2(530,112),Ink);
        ui.speed=Label(dash.transform,"Speed","000 KM/H",new Vector2(-125,0),new Vector2(235,80),46,Cream);
        ui.timer=Label(dash.transform,"Timer","45.0 SEC",new Vector2(130,0),new Vector2(235,80),46,Gold);
        Label(ui.hudPanel.transform,"Controls","WASD / ARROWS   DRIVE     SPACE   BRAKE     ESC   PAUSE",new Vector2(0,-350),new Vector2(1000,24),14,Cream);
        ui.countdown=Label(ui.hudPanel.transform,"Countdown","3",new Vector2(0,35),new Vector2(300,180),120,Gold);
        ui.warning=Label(ui.hudPanel.transform,"Warning","",new Vector2(0,170),new Vector2(700,50),28,Gold);
        ui.resultPanel=Panel(ui.transform,"Results",Vector2.zero,new Vector2(1280,720),new Color(Ink.r,Ink.g,Ink.b,.94f));
        ui.resultTitle=Label(ui.resultPanel.transform,"ResultTitle","FINISH!",new Vector2(0,170),new Vector2(800,100),76,Gold);
        ui.resultDetail=Label(ui.resultPanel.transform,"ResultDetail","",new Vector2(0,45),new Vector2(800,100),28,Cream);
        ui.restart=ButtonAt(ui.resultPanel.transform,"Restart","RACE AGAIN",new Vector2(0,-95),true); ui.menu=ButtonAt(ui.resultPanel.transform,"Menu","MAIN MENU",new Vector2(0,-175)); ui.resultPanel.SetActive(false);
        ui.pausePanel=Panel(ui.transform,"Pause",Vector2.zero,new Vector2(1280,720),new Color(Ink.r,Ink.g,Ink.b,.94f));
        Label(ui.pausePanel.transform,"PauseTitle","PAUSED",new Vector2(0,180),new Vector2(800,100),68,Gold);
        ui.resume=ButtonAt(ui.pausePanel.transform,"Resume","RESUME",new Vector2(0,40),true); ui.pauseRestart=ButtonAt(ui.pausePanel.transform,"Restart","RESTART",new Vector2(0,-40)); ui.pauseMenu=ButtonAt(ui.pausePanel.transform,"Menu","MAIN MENU",new Vector2(0,-120)); ui.pausePanel.SetActive(false);
        EditorSceneManager.SaveScene(scene,Root+"Scenes/StraightTrack.unity");
    }
    static AudioClip EngineClip()
    {
        const int rate=22050; var samples=new float[rate];
        for(int i=0;i<rate;i++){ float t=(float)i/rate; samples[i]=.22f*Mathf.Sin(2*Mathf.PI*65*t)+.1f*Mathf.Sin(2*Mathf.PI*130*t)+.04f*Mathf.Sin(2*Mathf.PI*195*t); }
        var clip=AudioClip.Create("PrototypeEngine",rate,1,rate,false); clip.SetData(samples,0); AssetDatabase.CreateAsset(clip,Root+"Art/PrototypeEngine.asset"); return clip;
    }
    static PrototypeUI CanvasUI(bool menu)
    {
        var go=new GameObject("UI",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        go.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay; var scaler=go.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution=new Vector2(1280,720); scaler.matchWidthOrHeight=.5f;
        var ui=go.AddComponent<PrototypeUI>(); ui.isMenu=menu;
        new GameObject("EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule)); return ui;
    }
    static GameObject Panel(Transform parent,string name,Vector2 p,Vector2 size,Color color)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(UnityEngine.UI.Image)); var r=go.GetComponent<RectTransform>(); r.SetParent(parent,false); r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f); r.anchoredPosition=p; r.sizeDelta=size;
        var image=go.GetComponent<UnityEngine.UI.Image>(); image.color=color; image.raycastTarget=color.a>.5f; return go;
    }
    static TMP_Text Label(Transform parent,string name,string text,Vector2 p,Vector2 size,int pt,Color color)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI)); var r=go.GetComponent<RectTransform>(); r.SetParent(parent,false); r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f); r.anchoredPosition=p; r.sizeDelta=size;
        var t=go.GetComponent<TextMeshProUGUI>(); t.font=font; t.text=text; t.fontSize=pt; t.color=color; t.alignment=TextAlignmentOptions.Center; t.fontStyle=FontStyles.Bold; t.characterSpacing=1; t.raycastTarget=false; return t;
    }
    static UnityEngine.UI.Button ButtonAt(Transform parent,string name,string text,Vector2 p,bool primary=false)
    {
        var go=Panel(parent,name,p,new Vector2(390,56),primary?Gold:Hex("304850")); var b=go.AddComponent<UnityEngine.UI.Button>(); b.targetGraphic=go.GetComponent<UnityEngine.UI.Image>();
        var colors=b.colors; colors.highlightedColor=Hex("F6CE86"); colors.pressedColor=Hex("C78C3B"); colors.disabledColor=new Color(.5f,.5f,.5f,.45f); b.colors=colors;
        Label(go.transform,"Label",text,Vector2.zero,new Vector2(375,52),20,primary?Ink:Cream); return b;
    }
    static Slider SliderAt(Transform parent,string name,Vector2 p,Vector2 size,bool interactive)
    {
        var go=Panel(parent,name,p,size,Hex("304850")); var slider=go.AddComponent<Slider>(); var fill=Panel(go.transform,"Fill",Vector2.zero,size,Gold); var rect=fill.GetComponent<RectTransform>(); rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero; slider.fillRect=rect;
        if(interactive) { var handle=Panel(go.transform,"Handle",Vector2.zero,new Vector2(20,36),Cream); slider.handleRect=handle.GetComponent<RectTransform>(); slider.targetGraphic=handle.GetComponent<UnityEngine.UI.Image>(); }
        slider.minValue=0;slider.maxValue=1;slider.value=0;slider.interactable=interactive; return slider;
    }
    static void WorldText(string text,Vector3 position,float width,float height)
    {
        var go=new GameObject("FinishSign",typeof(RectTransform),typeof(Canvas)); go.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace; go.transform.position=position; go.transform.localScale=Vector3.one*.01f;
        Label(go.transform,"Text",text,Vector2.zero,new Vector2(width*100,height*100),42,Cream);
    }
}
