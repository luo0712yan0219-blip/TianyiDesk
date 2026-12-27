using UnityEngine;
using System.Collections.Generic;

// Metres in a neutral rig. Local +Y points from the hand towards the grille.
internal static class VocalMic
{
    struct Part {internal Mesh mesh;internal Material surface;}
    static readonly List<Part> parts=new List<Part>();
    static Material Surface(Shader shader,Color color,float metal,float gloss,bool mesh=false){
        var m=new Material(shader);
        if(shader.name=="Unlit/Texture"){
            // Painted highlights remain consistent with cel-shaded avatars
            // even on desktops with no reflection probes.
            var pixels=new Color32[256*96];
            for(int y=0;y<96;y++)for(int x=0;x<256;x++){
                float theta=x*6.2831853f/256;
                float light=.68f+.31f*Mathf.Cos(theta-1.41f);
                float glint=Mathf.Exp(27*(Mathf.Cos(theta-1.12f)-1))*.34f
                    +Mathf.Exp(54*(Mathf.Cos(theta-2.52f)-1))*.26f;
                if(mesh){
                    light*=.68f+.46f*y/95;
                    light*=((x+y)%6<2||(x-y+96)%6<2)?1.14f:.55f;
                }
                float shine=glint*gloss;
                Color c=new Color(color.r*light+shine,color.g*light+shine,color.b*light+shine,1);
                pixels[y*256+x]=c;
            }
            var tex=new Texture2D(256,96,TextureFormat.RGBA32,true);
            tex.SetPixels32(pixels);tex.Apply(true,true);m.mainTexture=tex;
            return m;
        }
        m.color=color;
        if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",metal);
        if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",gloss);
        return m;
    }
    static void Turn(Material surface,bool mesh,params float[] profile){
        int n=mesh?72:36,rows=profile.Length/2;
        int stride=n+1;
        var points=new Vector3[stride*rows];var triangles=new int[n*(rows-1)*6];
        var uv=new Vector2[points.Length];
        int k=0;
        for(int j=0;j<rows;j++){
            for(int i=0;i<=n;i++){
                float angle=6.2831853f*(i+(mesh&&(j&1)==1?.5f:0))/n;
                float radius=profile[j*2+1]*(mesh&&((j+i)&1)==1?.953f:1);
                int a=j*stride+i,b=a+1;
                uv[a]=new Vector2((float)i/n,(float)j/(rows-1));
                points[a]=new Vector3(radius*Mathf.Cos(angle),profile[j*2],radius*Mathf.Sin(angle))*.001f;
                if(j+1==rows||i==n)continue;
                triangles[k++]=a;triangles[k++]=a+stride;triangles[k++]=b;
                triangles[k++]=b;triangles[k++]=a+stride;triangles[k++]=b+stride;
            }
        }
        var shape=new Mesh();
        shape.name="Tianyi Mic";
        shape.vertices=points;shape.uv=uv;shape.triangles=triangles;shape.RecalculateNormals();shape.RecalculateBounds();
        parts.Add(new Part{mesh=shape,surface=surface});
    }
    static void Build(){
        var shader=Shader.Find("Unlit/Texture")??Shader.Find("Standard")??Shader.Find("Sprites/Default");
        if(!shader)throw new System.InvalidOperationException("Missing microphone shader");
        var navy=Surface(shader,new Color32(31,48,86,255),.3f,.56f);
        var silver=Surface(shader,new Color32(209,226,248,255),.45f,.68f);
        var teal=Surface(shader,new Color32(49,225,240,255),.16f,.45f);
        var steel=Surface(shader,new Color32(125,156,185,255),.38f,.52f,true);
        Turn(navy,false,-107,0,-107,10,-103,12,-70,13,38,15,51,17,59,15,68,11,70,0);
        Turn(silver,false,-102,12,-101,12.5f,-97,12.5f,-96,12);
        Turn(teal,false,-95,12.5f,-90,12.6f);
        Turn(silver,false,45,16,48,18,54,18,58,16);
        Turn(teal,false,49,18.4f,53,18.4f);
        var dome=new float[54];
        for(int i=0;i<=26;i++){
            float angle=(i-13)*1.5707963f/13;
            dome[2*i]=88+30*Mathf.Sin(angle);
            dome[2*i+1]=27*Mathf.Cos(angle);
        }
        Turn(steel,true,dome);
        Turn(silver,false,84,26,85,28,91,28,92,26);
        Turn(teal,false,87,28.2f,89,28.2f);
    }
    internal static Transform Create(Transform grip){
        if(parts.Count==0||!parts[0].mesh){parts.Clear();Build();}
        var mic=new GameObject("Tianyi Vocal Mic");
        mic.layer=grip.gameObject.layer;
        mic.transform.SetParent(grip,false);
        foreach(var part in parts){
            var item=new GameObject("Body");item.layer=mic.layer;
            item.transform.SetParent(mic.transform,false);
            item.AddComponent<MeshFilter>().sharedMesh=part.mesh;
            item.AddComponent<MeshRenderer>().sharedMaterial=part.surface;
        }
        return mic.transform;
    }
}
