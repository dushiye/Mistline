using System;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Mistline
{
    // Keep one copy of the rolling chassis. The opponents continue to borrow
    // the original Aster meshes. Only the player's current two panels are live.
    public sealed partial class CarVisual
    {
        readonly MeshFilter[] panels=new MeshFilter[2];
        readonly PackedVertex[][] donorVertices=new PackedVertex[2][];
        readonly int[][] donorIndices=new int[2][];
        readonly Vector3[] stockHubs=new Vector3[4];
        readonly Light[] headlights=new Light[2];
        public VehicleSpec Vehicle { get; private set; }=VehicleSpec.Aster;

        void ReleasePanels()
        {
            for(int i=0;i<2;i++)
            {
                if(!panels[i])continue;
                var panel=panels[i].sharedMesh;
                if(panel!=null&&panel!=ownedMeshes[i])Destroy(panel);
                panels[i].sharedMesh=ownedMeshes[i];
            }
        }

        static byte[] ReadWhole(BinaryReader reader,int count)
        {
            var bytes=reader.ReadBytes(count);
            if(bytes.Length!=count)throw new EndOfStreamException("Truncated body kit");
            return bytes;
        }
        static void ReadAppend(BinaryReader input,Array result,int start,int bytes)
        {
            var data=ReadWhole(input,bytes);
            var handle=GCHandle.Alloc(result,GCHandleType.Pinned);
            try{Marshal.Copy(data,0,IntPtr.Add(handle.AddrOfPinnedObject(),start),bytes);}
            finally{handle.Free();}
        }

        PackedVertex[] Reshape(int part,BinaryReader input)
        {
            int count=donorVertices[part].Length;
            var result=(PackedVertex[])donorVertices[part].Clone();
            var change=new short[6*count];
            int n=change.Length*2;
            Buffer.BlockCopy(ReadWhole(input,n),0,change,0,n);
            for(int j=0;j<count;j++)
            {
                ref var v=ref result[j];
                v.position+=new Vector3(change[j],change[j+count],change[j+2*count])*.00005f;
                v.normal+=new Vector3(change[j+3*count],change[j+4*count],change[j+5*count])*.0000625f;
                // Replace the donor's rear lamp banks with the new geometry.
                uint flag=v.color>>24;
                if(part==0&&(flag==2||flag==3))
                {
                    v.color=0x00202325;
                    v.finish=0x0032b52a;
                }
            }
            return result;
        }

        // Titanium lips, black sleeves and polished rings in the donor
        // occupy the same space as the new exhaust tips. Drop only those
        // triangles using their original material and bounds, before reshaping.
        static bool Exhaust(PackedVertex source)
        {
            var v=source.position;
            float x=Mathf.Abs(v.x);
            uint c=source.color;
            return v.z< -2.134f && Mathf.Abs(v.y-.288f)<.064f &&
                (Mathf.Abs(x-.545f)<=.082f||Mathf.Abs(x-.716f)<=.082f) &&
                (c==0x7b7266||c==0xbcb7ae||c==0x090503);
        }
        int[] baseBody;
        int[] TrimmedBody()
        {
            if(baseBody!=null)return baseBody;
            var original=donorIndices[0];
            var vertices=donorVertices[0];
            baseBody=new int[original.Length];
            int count=0;
            for(int i=0;i<original.Length;i+=3)
            {
                if(Exhaust(vertices[original[i]])&&Exhaust(vertices[original[i+1]])&&Exhaust(vertices[original[i+2]]))continue;
                baseBody[count++]=original[i];
                baseBody[count++]=original[i+1];
                baseBody[count++]=original[i+2];
            }
            Array.Resize(ref baseBody,count);
            return baseBody;
        }
        void BuildPanels(VehicleSpec kit)
        {
            var data=Resources.Load<TextAsset>("Car/"+kit.Id);
            if(!data||!BitConverter.IsLittleEndian)throw new InvalidDataException("Missing body kit "+kit.Id);
            try
            {
                using(var file=new MemoryStream(data.bytes,false))
                using(var compressed=new GZipStream(file,CompressionMode.Decompress))
                using(var input=new BinaryReader(compressed))
                {
                    if(input.ReadUInt32()!=0x32304b56||input.ReadInt32()!=kit.Index||
                       input.ReadInt32()!=donorVertices[0].Length||input.ReadInt32()!=donorVertices[1].Length)
                        throw new InvalidDataException("Incompatible body kit "+kit.Name);
                    var body=Reshape(0,input);
                    var glassPanel=Reshape(1,input);
                    int n=input.ReadInt32(),nt=input.ReadInt32();
                    if(n<=0||n>300000||nt<=0||nt>200000)throw new InvalidDataException("Invalid kit size");
                    int first=body.Length;
                    Array.Resize(ref body,first+n);
                    ReadAppend(input,body,first*32,n*32);
                    int offset=TrimmedBody().Length;
                    int[] indices=new int[offset+nt*3];
                    Array.Copy(baseBody,indices,offset);
                    ReadAppend(input,indices,offset*4,nt*12);
                    for(int i=offset;i<indices.Length;i++)
                    {
                        if((uint)indices[i]>=(uint)n)throw new InvalidDataException("Invalid panel index");
                        indices[i]+=first;
                    }
                    if(compressed.ReadByte()!=-1)throw new InvalidDataException("Trailing body kit data");
                    panels[0].sharedMesh=MakePanel(kit.Name+" • Body",body,indices);
                    panels[1].sharedMesh=MakePanel(kit.Name+" • Glass",glassPanel,donorIndices[1]);
                }
            }
            finally{Resources.UnloadAsset(data);}
        }

        public void Configure(VehicleSpec kit)
        {
            if(!ready||kit==Vehicle)return;
            ReleasePanels();
            if(kit!=VehicleSpec.Aster)BuildPanels(kit);
            Vehicle=kit;
            model.name=kit.Name;
            angle=0;
            paint.SetFloat("_BodyKit",kit.Index);
            float width=kit==VehicleSpec.Finch?.935f:kit==VehicleSpec.Velox?1.028f:1f;
            for(int i=0;i<4;i++)
            {
                var p=stockHubs[i];
                p.x*=width;
                p.z+=i<2?(float)(kit.Front-1.284):(float)(1.599-kit.Rear);
                hubs[i]=p;
            }
            for(int i=0;i<2;i++)
            {
                int sign=i==0?-1:1;
                headlights[i].transform.localPosition=new Vector3(sign*.535f*width,.654f,(float)kit.HalfLength-.049f);
                tails[i].transform.localPosition=new Vector3(sign*.637f*width,.684f,.007f-(float)kit.HalfLength);
            }
            Pose(0,0,0,0);
        }
    }
}
