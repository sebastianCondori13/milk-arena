using System.Collections.Generic;
using UnityEngine;

namespace MilkArena
{
    // Superficies cerradas de revolución. Se construyen una vez para todos los
    // personajes; los polos usan un vértice, sin costura ni caras degeneradas.
    internal static class BearShapes
    {
        static readonly Dictionary<string,Mesh> cache = new Dictionary<string,Mesh>();
        static readonly Dictionary<Color32,Material> paints = new Dictionary<Color32,Material>();

        internal static Material Paint(Color32 tint)
        {
            if (paints.TryGetValue(tint, out var m) && m) return m;
            m = new Material(Shader.Find("MilkArena/Toon")) { name = "Osito " + ColorUtility.ToHtmlStringRGB(tint) };
            m.SetColor("_BaseColor",tint);
            m.SetFloat("_Rim", .13f);
            m.SetFloat("_Form",1.1f);
            paints[tint] = m;
            return m;
        }

        static Mesh Surface(string name, int n, int rows, System.Func<int,float,Vector3> point)
        {
            if (cache.TryGetValue(name, out var shared) && shared) return shared;
            var v = new List<Vector3>();
            var t = new List<int>();
            int prev = 0;
            for (int j=0;j<=rows;j++)
            {
                int row=v.Count;
                int count = (j==0 || j==rows) ? 1 : n;
                for (int i=0;i<count;i++) v.Add(point(j,i*2f*Mathf.PI/n));
                if (j>0)
                {
                    for (int i=0;i<n;i++)
                    {
                        int k=(i+1)%n;
                        if (j>1) { t.Add(prev+i); t.Add(prev+k); t.Add(j==rows?row:row+i); }
                        if (j<rows) { t.Add(j==1?prev:prev+k); t.Add(row+k); t.Add(row+i); }
                    }
                }
                prev=row;
            }
            var m = new Mesh { name="Osito / "+name };
            m.SetVertices(v); m.SetTriangles(t,0);
            m.RecalculateNormals(); m.RecalculateBounds();
            cache[name]=m;
            return m;
        }

        static float Power(float x,float p) => Mathf.Sign(x)*Mathf.Pow(Mathf.Abs(x),p);

        internal static Mesh Round(string key="bola",float exp=1f,float pear=0f)
        {
            bool face=key=="cara" || key=="cabeza";
            int rings=face ? 28:16;
            return Surface(key,face?40:24,rings,(j,a)=>{
                float f=Mathf.PI*(j/(float)rings-.5f);
                float y=Power(Mathf.Sin(f),exp);
                float r=j==0||j==rings ? 0 : Power(Mathf.Cos(f),exp)*(1-pear*y);
                if (key=="cara" && y>0) y*=.43f;
                return new Vector3(Mathf.Sin(a)*r,y,Mathf.Cos(a)*r);
            });
        }

        // Visera cerrada con curvatura al frente y canto redondeado.
        internal static Mesh Helmet(bool cream) => Surface(cream?"baño":"casco",64,22,(j,a)=>{
            if (j==0) return new Vector3(0,cream?.22f:0,0);
            float t=(j-1)/21f;
            float baseAngle=0;
            if(cream)
            {
                float drops=Mathf.Pow(.5f+.5f*Mathf.Cos(a*6f+.45f),3);
                baseAngle=.91f+.048f*Mathf.Sin(3*a)-drops*(.235f+.085f*Mathf.Sin(2*a+.78f));
            }
            float phi=Mathf.Lerp(baseAngle,.5f*Mathf.PI,t);
            float radius=j==22?0:Mathf.Cos(phi);
            float k=cream?(j==1?.982f:j==2?1.012f:1.016f):1;
            return new Vector3(.382f*k*radius*Mathf.Sin(a),.326f*k*Mathf.Sin(phi),.335f*k*radius*Mathf.Cos(a));
        });

        internal static Mesh Rim() => Surface("visera",64,8,(j,a)=>{
            float u=Mathf.Sin(a),v=Mathf.Cos(a);
            float peak=Mathf.Pow(Mathf.Max(v,0f),5f);
            float r=j==0||j==8 ? 0 : j==1||j==7 ? .90f : j==2||j==6 ? .98f : j==3||j==5 ? .997f : 1;
            float y=j<=1 ? -.017f : j>=7 ? .017f : .017f*Mathf.Sin((j-4)*.63f);
            return new Vector3(.398f*r*u,y+r*(.012f*peak-.003f),r*v*(.349f+.055f*peak));
        });

        // El borde original varía por héroe. Adaptar cada corona a la
        // sección elíptica de la banda sin alterar los archivos de arte.
        internal static Mesh Fit(Mesh original, HeroId hero)
        {
            if(!original.isReadable) return original;
            var key="corona/"+hero;
            if(cache.TryGetValue(key,out var shared) && shared) return shared;
            var m=Object.Instantiate(original);
            m.name=key;
            var v=m.vertices;
            for(int i=0;i<v.Length;i++)
            {
                var p=v[i];
                float blend=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.975f,1.035f,p.y));
                if(blend<=0) continue;
                float radius=new Vector2(p.x/.379f,p.z/.333f).magnitude;
                if(radius<.8f) continue;
                float k=Mathf.Lerp(1,1/Mathf.Max(1,radius),blend);
                p.x*=k;
                p.z*=k;
                p.y+=.002f*blend;
                v[i]=p;
            }
            m.vertices=v;
            m.RecalculateBounds();
            cache[key]=m;
            return m;
        }

        // Tela con vuelta, tres pliegues y dobladillo. Mismo perfil para el ribete.
        internal static Mesh Cape(bool hem) => Surface(hem?"ribete":"manto",64,20,(j,a)=>{
            float f=Mathf.Clamp01((j-1)/18f);
            float t=hem ? Mathf.Lerp(.05f,.092f,f):f;
            float u=j==0||j==20 ? 0 : Mathf.Sin(a);
            float z=j==0||j==20 ? 0 : Mathf.Cos(a);
            float w=Mathf.Lerp(.239f,.115f,t);
            float pleat=.018f*Mathf.Cos(u*3f*Mathf.PI)*(1-.75f*t);
            return new Vector3(u*w,-.427f*(1-t)+u*u*.048f*(1-t),
                -.159f*(1-t)-.038f*Mathf.Sin(Mathf.PI*t)+.065f*u*u+pleat+z*(hem?.016f:.011f));
        });

        internal static Mesh Sole()
        {
            // altura, semiancho, fondo, punta
            Vector4[] profile = {
                new Vector4(0,0,0,.034f),new Vector4(.001f,.078f,.096f,.034f),
                new Vector4(.007f,.111f,.137f,.039f),new Vector4(.022f,.122f,.151f,.042f),
                new Vector4(.051f,.127f,.159f,.043f),new Vector4(.084f,.124f,.155f,.042f),
                new Vector4(.119f,.118f,.144f,.04f),new Vector4(.15f,.099f,.118f,.03f),
                new Vector4(.18f,.073f,.084f,.017f),new Vector4(.195f,.047f,.056f,.01f),
                new Vector4(.203f,0,0,0)
            };
            return Surface("botita",28,profile.Length-1,(j,a)=>{
                var q=profile[j];
                return new Vector3(q.y*Mathf.Sin(a),q.x,q.w+q.z*Mathf.Cos(a));
            });
        }

        internal static Mesh Smile() => Surface("sonrisa",12,22,(j,a)=>{
            float t=Mathf.Lerp(-1.12f,1.12f,j/22f);
            float r=(j==0||j==22)?0f:(j==1||j==21)?.006f:.010f;
            return new Vector3((.056f+r*Mathf.Cos(a))*Mathf.Sin(t),
                .024f-(.056f+r*Mathf.Cos(a))*Mathf.Cos(t),
                -.009f*Mathf.Cos(t)-r*Mathf.Sin(a));
        });
    }
}
