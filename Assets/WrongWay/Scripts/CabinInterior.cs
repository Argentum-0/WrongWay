using UnityEngine;

namespace WrongWay
{
    internal sealed partial class CrewVisuals
    {
        private void BuildCabin(Transform cockpit, RaceSession race)
        {
            var shell = Material(new Color(.075f,.105f,.12f));
            var panel = Material(new Color(.16f,.21f,.23f));
            var inset = Material(new Color(.105f,.145f,.16f));
            var gold = Material(new Color(.98f,.68f,.09f));
            var metal = Material(new Color(.63f,.68f,.68f));
            var lining = Material(new Color(.22f,.26f,.27f));
            var strap = Material(new Color(.83f,.20f,.095f));
            var mirror = Material(new Color(.36f,.51f,.55f));

            Transform Box(string name, Vector3 position, Vector3 size, Material paint)
                => Part(name,cockpit,PrimitiveType.Cube,position,size,paint);
            void Tube(string name, Vector3 a, Vector3 b, float width, Material paint)
            {
                var axis = b-a;
                var tube = Part(name,cockpit,PrimitiveType.Cylinder,(a+b)*.5f,
                    new Vector3(width,axis.magnitude*.5f,width),paint);
                tube.localRotation = Quaternion.FromToRotation(Vector3.up,axis);
            }

            Box("Stereo",new(0,1.027f,.073f),new(.34f,.106f,.064f),shell);
            Box("Stereo display",new(0,1.03f,.039f),new(.23f,.067f,.007f),inset);
            for (int side = -1; side <= 1; side += 2)
                Tube("Tuner",new(side*.14f,1.03f,.044f),new(side*.14f,1.03f,.018f),.042f,gold);
            var screen = Label(cockpit,"FM",new(0,1.03f,.033f),.29f,new Color(1,.79f,.25f));
            screen.gameObject.AddComponent<CarStereo>().Setup(race,screen);

            Box("Floor",new(0,.47f,-.25f),new(2,.11f,2.5f),shell);
            Box("Footwell",new(0,.77f,.64f),new(2,.61f,.15f),inset);
            Box("Headlining",new(0,2.044f,-.55f),new(1.94f,.08f,2.28f),lining);
            Box("Windshield header",new(0,2.005f,.36f),new(1.93f,.082f,.45f),shell);
            Box("Rear bulkhead",new(0,1.24f,-1.41f),new(1.99f,1.56f,.13f),inset);
            Box("Transmission tunnel",new(0,.662f,-.32f),new(.23f,.32f,1.44f),panel);
            Box("Shifter boot",new(0,.84f,-.18f),new(.156f,.06f,.19f),shell);
            Tube("Shift lever",new(0,.86f,-.18f),new(0,1.04f,-.21f),.024f,metal);
            Part("Gearknob",cockpit,PrimitiveType.Sphere,new(0,1.05f,-.21f),new(.078f,.09f,.078f),shell);

            for (int i=0;i<2;i++)
            {
                float side=i==0?-1:1;
                float seat=i==0?-.38f:.43f;
                Transform Trim(string name,float x,float y,float z,float w,float h,float length,Material paint)
                    => Box(name,new(side*x,y,z),new(w,h,length),paint);

                // Solid lower half, padded sill and a separate window opening on both sides.
                Trim(i==0?"Left door":"Right door",.956f,.81f,-.42f,.112f,.73f,1.96f,panel);
                Trim("Window sill",.944f,1.153f,-.412f,.157f,.102f,1.93f,shell);
                Trim("Painted window lip",1.01f,1.197f,-.408f,.061f,.042f,1.92f,gold);
                Trim("Beltline",.868f,1.112f,-.416f,.015f,.018f,1.89f,gold);
                Trim("Window seal",.962f,1.211f,-.418f,.034f,.036f,1.91f,inset);
                Trim("Rear pillar",.947f,1.586f,-1.064f,.115f,.86f,.145f,shell);
                Trim("Rear quarter trim",.957f,1.574f,-1.248f,.094f,.91f,.285f,panel);
                Trim("Roof rail",.935f,1.988f,-.566f,.14f,.113f,1.92f,shell);
                Trim("Door insert",.893f,.94f,-.498f,.031f,.292f,1.098f,inset);
                Trim("Armrest",.841f,.898f,-.562f,.148f,.066f,.658f,shell);
                Trim("Armrest pad",.84f,.936f,-.562f,.151f,.021f,.65f,lining);
                Trim("Latch recess",.87f,1.029f,-.237f,.044f,.102f,.235f,shell);
                Trim("Latch",.839f,1.042f,-.24f,.029f,.03f,.15f,metal).localRotation=Quaternion.Euler(0,-side*9,0);
                Trim("Pull tab",.845f,.971f,-.414f,.032f,.173f,.044f,strap).localRotation=Quaternion.Euler(0,0,-side*22);
                Trim("Tab anchor",.868f,1.056f,-.414f,.045f,.048f,.064f,metal);
                Trim("Door pocket",.851f,.645f,-.463f,.123f,.153f,.856f,shell);
                Trim("Pocket rim",.853f,.731f,-.463f,.132f,.022f,.857f,lining);
                Trim("Mirror mount",1.039f,1.235f,.295f,.223f,.066f,.117f,shell);
                var housing=Trim("Mirror housing",1.195f,1.307f,.298f,.304f,.177f,.088f,shell);
                housing.localRotation=Quaternion.Euler(0,side*23,0);
                var glass=Trim("Tinted mirror",1.195f,1.307f,.298f,.265f,.139f,.012f,mirror);
                glass.localRotation=housing.localRotation;
                glass.localPosition-=glass.localRotation*Vector3.forward*.045f;

                Box("Seat back",new(seat,1.016f,-.862f),new(.564f,.77f,.12f),shell);
                Box("Headrest",new(seat,1.47f,-.882f),new(.325f,.318f,.127f),panel);
                Box("Seat cushion",new(seat,.664f,-.483f),new(.57f,.161f,.703f),inset);
                Tube("Roll cage",new(side*.809f,.56f,-1.116f),new(side*.809f,1.94f,-1.116f),.061f,metal);
                Tube("Side brace",new(side*.81f,1.936f,-1.119f),new(side*.85f,1.936f,.247f),.058f,metal);
            }
        }
    }
}
