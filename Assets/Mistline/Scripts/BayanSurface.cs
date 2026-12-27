using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Mistline
{
    // Triangles inside the road corridor are indexed once. Collision and graphics use the
    // same vertices, down to the sharp fold where the shoulder ends. No PhysX scene query.
    public sealed class BayanSurface
    {
        public delegate void Tile(int band,Vector3[] positions,byte[] attributes,int[] faces);
        readonly Dictionary<int,List<Face>> bins=new Dictionary<int,List<Face>>(14000);
        const float InvSize=1f/9;
        static int Bucket(float p)=>(int)Math.Floor(p*InvSize);
        static int Key(int x,int z)=>x+z*65536;

        struct Face
        {
            public Vector3 a;
            public float ux,uz,vx,vz,dy,dv;
            public Face(Vector3 p,Vector3 q,Vector3 r)
            {
                a=p;
                var u=q-p;var v=r-p;
                float inv=1f/(u.x*v.z-u.z*v.x);
                ux=v.z*inv;uz=-v.x*inv;vx=-u.z*inv;vz=u.x*inv;
                dy=u.y;dv=v.y;
            }
        }
        void Add(Vector3 a,Vector3 b,Vector3 c)
        {
            int x0=Bucket(Math.Min(a.x,Math.Min(b.x,c.x))),x1=Bucket(Math.Max(a.x,Math.Max(b.x,c.x)));
            int z0=Bucket(Math.Min(a.z,Math.Min(b.z,c.z))),z1=Bucket(Math.Max(a.z,Math.Max(b.z,c.z)));
            var f=new Face(a,b,c);
            for(int j=z0;j<=z1;j++)for(int i=x0;i<=x1;i++)
            {
                int key=Key(i,j);
                if(!bins.TryGetValue(key,out var list))bins.Add(key,list=new List<Face>(16));
                list.Add(f);
            }
        }
        public float Height(float x,float z)
        {
            if(bins.TryGetValue(Key(Bucket(x),Bucket(z)),out var list))
                for(int k=0;k<list.Count;k++)
                {
                    var f=list[k];
                    float dx=x-f.a.x,dz=z-f.a.z;
                    float u=dx*f.ux+dz*f.uz;
                    if(u<-.0001f || u>1.0001f)continue;
                    float v=dx*f.vx+dz*f.vz;
                    if(v>=-.0001f&&u+v<1.0001f)return f.a.y+u*f.dy+v*f.dv;
                }
            return -12;
        }
        public BayanSurface(byte[] data,Tile emit=null)
        {
            using(var stream=new MemoryStream(data,false))
            using(var rd=new BinaryReader(stream))
            {
                if(rd.ReadInt32()!=0x31415942)throw new InvalidDataException("Bayan relief format");
                int count=rd.ReadInt32();
                if(count<1||count>4096)throw new InvalidDataException("Bayan tiles");
                for(int n=0;n<count;n++)
                {
                    int band=rd.ReadInt32(),nv=rd.ReadInt32(),ni=rd.ReadInt32();
                    if(nv<3||nv>65535||ni<3||ni>nv*9||ni%3!=0||band<0||band>3)
                        throw new InvalidDataException("Bayan mesh size");
                    var p=new Vector3[nv];
                    var attr=new byte[6*nv];
                    var indices=new int[ni];
                    for(int i=0;i<nv;i++)
                    {
                        p[i]=new Vector3(rd.ReadSingle(),rd.ReadSingle(),rd.ReadSingle());
                        if(rd.Read(attr,i*6,6)!=6)throw new EndOfStreamException();
                    }
                    for(int i=0;i<ni;i++)indices[i]=rd.ReadUInt16();
                    if(band==0)for(int i=0;i<ni;i+=3)
                        Add(p[indices[i]],p[indices[i+1]],p[indices[i+2]]);
                    emit?.Invoke(band,p,attr,indices);
                }
                if(stream.Position!=stream.Length)throw new InvalidDataException("Bayan relief size");
            }
        }
    }
}
