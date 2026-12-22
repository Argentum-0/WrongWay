using UnityEngine;
using UnityEngine.UI;

namespace WrongWay
{
    // Draw the farm in one UI mesh. New beds and fruit trees remain visible after purchase.
    public class FarmView : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            void V(float x,float y,int c) => mesh.AddVert(new Vector3(x-187,y-58),
                new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255),Vector2.zero);
            void Tri(float x,float y,float x2,float y2,float x3,float y3,int c)
            {
                int i=mesh.currentVertCount;
                V(x,y,c); V(x2,y2,c); V(x3,y3,c);
                mesh.AddTriangle(i,i+1,i+2);
            }
            void Box(float x,float y,float w,float h,int c)
            {
                int i=mesh.currentVertCount;
                V(x,y,c); V(x,y+h,c); V(x+w,y+h,c); V(x+w,y,c);
                mesh.AddTriangle(i,i+1,i+2); mesh.AddTriangle(i,i+2,i+3);
            }
            void Disc(float x,float y,float r,int c)
            {
                for(int i=0;i<16;i++)
                {
                    float a=i*Mathf.PI/8, b=(i+1)*Mathf.PI/8;
                    Tri(x,y,x+Mathf.Cos(a)*r,y+Mathf.Sin(a)*r,x+Mathf.Cos(b)*r,y+Mathf.Sin(b)*r,c);
                }
            }

            Box(0,0,374,116,0xF5C47B);
            Disc(294,87,21,0xFFEEB4);
            Tri(0,49,74,99,194,44,0x729589);
            Tri(107,40,205,88,339,41,0x679286);
            Tri(238,42,374,88,374,35,0x527E76);
            Box(0,0,374,51,0x799154);
            for(int i=0;i<28;i++)
            {
                float x=8+i*13, y=57+Mathf.Sin(i*.53f)*10;
                Tri(x-8,43,x,y+14,x+8,43,0x305D54);
            }
            Tri(0,0,0,50,374,15,0x9FB364);
            Tri(94,0,156,39,180,0,0xD5B475);
            Box(104,35,92,37,0xAD4931);
            Box(104,35,48,37,0xDC6943);
            Box(151,70,48,19,0x653930);
            Tri(104,72,128,95,152,72,0xDC6943);
            Tri(128,95,180,95,201,70,0x453A37);
            Tri(128,95,153,70,201,70,0x453A37);
            Tri(98,69,128,98,105,69,0x473B37);
            Box(115,35,26,27,0xFFE0A4);
            Box(118,35,20,24,0x643A30);
            Box(124,71,8,8,0xFFE0A4);
            Box(170,48,11,11,0xFAC473);
            for(int i=0;i<6;i++) Box(11+i*14,28,4,16,0xF5DAA1);
            Box(7,33,83,4,0xF5DAA1);
            if(Career.Farm>=1)
                for(int j=0;j<3;j++)
                {
                    Box(9+j*10,3+j*8,68,6,0x925935);
                    for(int i=0;i<7;i++) Disc(14+j*10+i*10,8+j*8,3,0x395E32);
                }
            if(Career.Farm>=2)
                for(int j=0;j<4;j++)
                {
                    int x=224+38*j, y=23-j*4;
                    Box(x-3,y,6,28,0x603E28);
                    Disc(x,y+30,17,0x26583A);
                    Disc(x-4,y+36,13,0x468046);
                    for(int i=-1;i<=1;i++) Disc(x+i*8,y+28+((i+1)%2)*10,3,0xF47749);
                }
        }
    }
}
