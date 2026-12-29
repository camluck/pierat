using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Regatta
{
    public sealed partial class RaceDirector
    {
        readonly Vector3[] destinations=new Vector3[8];
        readonly Quaternion[] rotations=new Quaternion[8];
        readonly List<(string cue,Vector3 p,int id)> events=new List<(string,Vector3,int)>();
        readonly List<(Transform tr,bool shot)> props=new List<(Transform,bool)>();
        void Relay(string cue,Vector3 p,int id){
            if(events.Count<24&&cue!="win"&&cue!="lose")events.Add((cue,p,id));
        }
        void UpdateFleet(){
            float now=Time.realtimeSinceStartup;
            if(page!=Page.Grid&&page!=Page.Run)return;
            if(!replica){
                if(now>=nextWorld){nextWorld=now+.038f;Publish(World());}
                return;
            }
            if(firstFrame)return;
            // Short, bounded dead reckoning between packets. The local boat
            // uses a faster correction than the rest of the fleet.
            foreach(var b in boats){
                int i=b.id;
                float mix=1-Exp(-(i==Viewer?44:30)*Time.unscaledDeltaTime);
                var pos=destinations[i]+b.wireVelocity*Clamp(now-arrival+.022f,0,.105f);
                if((b.p-pos).sqrMagnitude>81)mix=1;
                b.rb.position=Vector3.Lerp(b.p,pos,mix);
                b.rb.rotation=Quaternion.Slerp(b.rb.rotation,rotations[i],mix);
                b.transform.SetPositionAndRotation(b.p,b.rb.rotation);
            }
        }
        // Fixed-point position, velocity and quaternion. All messages are
        // self-contained so a congested peer can skip frames independently.
        static void Vector(BinaryWriter w,Vector3 v){
            w.Write((short)Clamp(RoundToInt(v.x*100),-32767,32767));
            w.Write((short)Clamp(RoundToInt(v.y*100),-32767,32767));
            w.Write((short)Clamp(RoundToInt(v.z*100),-32767,32767));
        }
        static Vector3 Vector(BinaryReader r)=>new Vector3(r.ReadInt16(),r.ReadInt16(),r.ReadInt16())*.01f;
        static float Scalar(BinaryReader r){
            float x=r.ReadSingle();
            if(float.IsNaN(x)||Abs(x)>100000)throw new InvalidDataException();
            return x;
        }
        static string Label(BinaryReader r){
            var s=r.ReadString();
            if(s.Length>96||s.Contains("<"))throw new InvalidDataException();
            return s;
        }
        internal string World(){
            using var stream=new MemoryStream(4096);
            using var w=new BinaryWriter(stream);
            w.Write((byte)page);w.Write((byte)boats.Length);w.Write((sbyte)winner);
            w.Write(time);w.Write(left);w.Write(countdown);w.Write(blowIn);
            if(pieRun)w.Write(bite);
            w.Write((sbyte)crownId);w.Write(crownUnlock);
            foreach(int owner in portOwner)w.Write((sbyte)owner);
            foreach(var jet in jets)w.Write((byte)RoundToInt(jet.w*255));
            foreach(var item in course.items)w.Write(item.due);
            foreach(var b in boats){
                int i=b.id;
                var v=volleys[i];
                Vector(w,b.p);Vector(w,b.rb.linearVelocity);Vector(w,b.f);
                var q=b.rb.rotation;
                for(int k=0;k<4;k++)w.Write((short)RoundToInt(q[k]*32767));
                w.Write((byte)((b.wet?1:0)|(b.slide?2:0)|(b.boost?4:0)|(b.canDodge?8:0)|(b.bot!=null?16:0)|(b.cmd.pointing?32:0)));
                w.Write(b.cmd.turn);Vector(w,b.sight.dir);
                w.Write((byte)b.rail);w.Write(b.dead);w.Write(b.speed);w.Write(b.guard);w.Write(b.fuel);w.Write(b.charge);
                w.Write(b.shock);w.Write(b.flash);w.Write(b.impact);w.Write(b.reel);Vector(w,b.hook);
                w.Write((byte)b.weapon);w.Write((byte)b.rack);w.Write(b.active);w.Write(b.RemoteKick);
                w.Write((ushort)b.currents);w.Write(b.currentTime);w.Write(b.grindMetres);w.Write(b.grindStart);
                foreach(float cooldown in b.ready)w.Write(cooldown);
                w.Write((byte)b.hp);w.Write((byte)b.cargo);w.Write(b.score);
                w.Write((ushort)b.hits);w.Write((ushort)b.sunk);w.Write((ushort)b.lost);w.Write((ushort)b.stolen);
                w.Write(b.until);w.Write(b.until>time?b.notice??"":"");
                w.Write(portPoints[i]);w.Write(railUntil[i]);
                if(teamRun){w.Write((ushort)passes[i]);w.Write((ushort)assists[i]);w.Write(assistUntil[i]);w.Write(nextPass[i]);}
                for(int j=0;j<4;j++)w.Write(due[i,j]);
                w.Write((ushort)v.chain);w.Write((ushort)v.best);w.Write((ushort)v.points);
                w.Write(v.last);w.Write(v.reload);w.Write(v.call??"");Vector(w,v.impact);
                w.Write((sbyte)(v.rival?v.rival.id:-1));w.Write(v.focus);
            }
            w.Write((ushort)(shots.Count+flights.Count+drops.Count+relays.Count));
            foreach(var s in shots){w.Write((byte)0);Vector(w,s.rb.position);Vector(w,s.rb.linearVelocity);}
            foreach(var f in flights){w.Write((byte)1);Vector(w,f.art.position);}
            foreach(var d in drops){w.Write((byte)2);Vector(w,d.tr.position);}
            foreach(var p in relays){w.Write((byte)(3+Team(p.from.id)));Vector(w,p.art.position);}
            w.Write((byte)events.Count);
            foreach(var e in events){w.Write(e.cue);Vector(w,e.p);w.Write((sbyte)e.id);}
            events.Clear();
            return "W"+Convert.ToBase64String(stream.GetBuffer(),0,(int)stream.Length);
        }
        int Slot(BinaryReader r){
            int i=r.ReadSByte();
            if(i< -1||i>=boats.Length)throw new InvalidDataException();
            return i;
        }
        void ReadWorld(string payload){
            using var r=new BinaryReader(new MemoryStream(Convert.FromBase64String(payload.Substring(1))));
            var nextPage=(Page)r.ReadByte();
            if((nextPage!=Page.Grid&&nextPage!=Page.Run&&nextPage!=Page.Results)||r.ReadByte()!=boats.Length)
                throw new InvalidDataException();
            winner=Slot(r);time=Scalar(r);left=Scalar(r);countdown=Scalar(r);blowIn=Scalar(r);
            if(pieRun){bite=Clamp01(Scalar(r));Swim();}
            crownId=Slot(r);crownUnlock=Scalar(r);
            for(int j=0;j<4;j++)portOwner[j]=Slot(r);
            for(int j=0;j<jets.Length;j++)jets[j].w=r.ReadByte()/255f;
            foreach(var item in course.items){
                item.due=Scalar(r);
                if(item.tr.gameObject.activeSelf!=(item.due<=time))item.tr.gameObject.SetActive(item.due<=time);
            }
            foreach(var b in boats){
                int i=b.id;
                var v=volleys[i];
                destinations[i]=Vector(r);b.wireVelocity=Vector(r);b.f=Vector(r).normalized;
                var q=Quaternion.identity;
                for(int k=0;k<4;k++)q[k]=r.ReadInt16()/32767f;
                rotations[i]=q.normalized;
                if(firstFrame||nextPage==Page.Results){
                    b.rb.position=destinations[i];b.rb.rotation=rotations[i];
                    b.transform.SetPositionAndRotation(b.p,b.rb.rotation);
                }
                byte flags=r.ReadByte();
                b.wet=(flags&1)!=0;b.slide=(flags&2)!=0;b.boost=(flags&4)!=0;b.canDodge=(flags&8)!=0;
                if(i<PilotCount&&(flags&16)!=0&&b.bot==null){
                    b.bot=new Bot();b.nick=lineup[i].Substring(0,Min(9,lineup[i].Length))+" CPU";
                }
                float turn=Scalar(r);var aim=Vector(r);
                if(i!=Viewer){b.cmd.turn=turn;b.cmd.pointing=(flags&32)!=0;b.sight.dir=aim;}
                b.rail=r.ReadByte();b.dead=Scalar(r);b.speed=Scalar(r);b.guard=Scalar(r);b.fuel=Scalar(r);b.charge=Scalar(r);
                b.shock=Scalar(r);b.flash=Scalar(r);b.impact=Scalar(r);b.reel=Scalar(r);b.hook=Vector(r);
                int tool=r.ReadByte();b.rack=r.ReadByte();
                if(tool>=6||b.rail>8)throw new InvalidDataException();
                float active=Scalar(r);
                b.RemotePose(tool,Scalar(r),r.ReadUInt16(),Scalar(r),Scalar(r),Scalar(r));b.active=active;
                for(int k=0;k<6;k++)b.ready[k]=Scalar(r);
                int hp=r.ReadByte();b.cargo=r.ReadByte();b.score=r.ReadInt32();
                if(b.cargo>3||hp>100)throw new InvalidDataException();
                if(b.hp>hp)b.Smack(1,-b.f*8);
                b.hp=hp;b.hits=r.ReadUInt16();b.sunk=r.ReadUInt16();b.lost=r.ReadUInt16();b.stolen=r.ReadUInt16();
                b.until=Scalar(r);b.notice=Label(r);
                portPoints[i]=r.ReadInt32();railUntil[i]=Scalar(r);
                if(teamRun){passes[i]=r.ReadUInt16();assists[i]=r.ReadUInt16();assistUntil[i]=Scalar(r);nextPass[i]=Scalar(r);}
                for(int j=0;j<4;j++)due[i,j]=Scalar(r);
                v.chain=r.ReadUInt16();v.best=r.ReadUInt16();v.points=r.ReadUInt16();
                v.last=Scalar(r);v.reload=Scalar(r);v.call=Label(r);v.impact=Vector(r);
                int rival=Slot(r);v.rival=rival<0?null:boats[rival];v.focus=Scalar(r);
            }
            ReadProps(r);
            int count=r.ReadByte();
            for(int k=0;k<count;k++)fx.Pop(Label(r),Vector(r),r.ReadSByte());
            if(page!=nextPage){
                if(nextPage==Page.Results)fx.Pop(winner==(teamRun?Team(Viewer):Viewer)?"win":"lose",boats[Viewer].p,Viewer);
                SetPage(nextPage);
            }
            firstFrame=false;arrival=Time.realtimeSinceStartup;
        }
        void ReadProps(BinaryReader r){
            int count=r.ReadUInt16();
            if(count>256)throw new InvalidDataException();
            for(int i=0;i<count;i++){
                byte kind=r.ReadByte();bool shot=kind==0;
                var pos=Vector(r);var direction=shot?Vector(r):Vector3.up;
                if(i==props.Count)props.Add((null,shot));
                var obj=props[i];
                if(!obj.tr||obj.shot!=shot){
                    if(obj.tr)Destroy(obj.tr.gameObject);
                    obj=(shot?Cheese().transform:course.Art("pie",pos).transform,shot);
                    props[i]=obj;
                }
                obj.tr.gameObject.SetActive(true);
                if(!shot){
                    obj.tr.localScale=Vector3.one*(kind>=3?1.95f:kind==1?1.65f:1);
                    if(teamRun)DressPass(obj.tr,kind-3);
                }
                var rot=shot&&direction.sqrMagnitude>.01f?Quaternion.LookRotation(direction):Quaternion.Euler(18,time*350,0);
                obj.tr.SetPositionAndRotation(pos,rot);
            }
            for(int j=count;j<props.Count;j++)props[j].tr.gameObject.SetActive(false);
        }
    }
}
