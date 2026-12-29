using UnityEngine;

namespace Regatta
{
    public sealed partial class RaceDirector
    {
        public bool hotPie=>mode==0;
        public const float HotDuration=8f;
        const int SolidHit=10;
        readonly float[] heatUntil=new float[8];
        readonly int[] hotBonus=new int[8];

        public float HotLeft(Skiff b)=>hotPie && b && b.dead<=0 && b.cargo>0 ?
            Mathf.Max(0,heatUntil[b.id]-time):0;
        public int Bonus(Skiff b)=>hotPie && b ? hotBonus[b.id]:0;

        void ResetOven(){
            System.Array.Clear(heatUntil,0,heatUntil.Length);
            System.Array.Clear(hotBonus,0,hotBonus.Length);
        }
        // Five special tools plus the glove. The last three pilots carry
        // two complementary specials, keeping all eight loadouts distinct.
        static readonly int[] signature={1,3,5,4,2,3,2,4};
        static readonly int[] reserve={0,0,0,0,0,1,5,3};
        static void Outfit(Skiff b){
            int tool=signature[b.id];
            b.rack|=(1<<tool)|(1<<reserve[b.id]);
            b.Equip(tool);
        }

        // Called after damage, before any spilled cargo moves. A loaded
        // victim still counts when this hit knocks off their very last pie.
        bool HeatExchange(Skiff victim,Skiff attacker,int damage,bool mutual){
            if(damage<SolidHit && victim.hp>0)return false;
            bool cooled=HotLeft(victim)>0;
            heatUntil[victim.id]=0;
            if(cooled)fx.Pop("spill",victim.p,victim.id);
            // In a head-on where both take full hits, both cool. Processing
            // either rigidbody first must lead to the same result.
            if(mutual || damage<SolidHit || victim.cargo==0 || !attacker || attacker==victim ||
                attacker.dead>0 || attacker.cargo==0 || HotLeft(attacker)>0)return cooled;
            heatUntil[attacker.id]=time+HotDuration;
            attacker.Say(cooled?"Heat stolen!   2x":"Hot pies!   2x",1.15f);
            fx.Pop("charge",attacker.p,attacker.id);
            return cooled;
        }
        void Serve(Skiff b){
            int pies=b.cargo;
            bool hot=HotLeft(b)>0;
            if(hot)hotBonus[b.id]+=pies;
            heatUntil[b.id]=0;
            int points=hot?pies*2:pies;
            b.score+=points;b.best=Mathf.Max(b.best,pies);b.bleed=b.cargo=0;
            b.hp=Mathf.Min(100,b.hp+pies*4);bite=1;
            fx.Pop("bank",b.p+Vector3.up,b.id);
            if(hot)fx.Pop("full",b.p,b.id);
            b.Say("+"+points+(hot?"  Double serve!":"  Served!"),1.4f);
        }
    }
}
