using UnityEngine;

namespace Regatta
{
    [CreateAssetMenu(menuName="Pie Rat/Handling profile")]
    public class Handling : ScriptableObject
    {
        [Header("Hull • kg, metres, seconds")]
        public float mass=210, gravity=26, spring=205, damping=22, recovery=58;
        [Header("Engine • m/s and m/s²")]
        public float cruise=21, limit=36, acceleration=34, brake=47, jet=34;
        [Header("Rudder • radians/s")]
        public float yaw=3.37f, grip=9.3f, slideGrip=1.55f, yawResponse=16;
        [Header("Aerial")]
        public float jump=11.8f, dodge=15.3f, flipTime=.46f, airRate=2.8f;
        [Header("Contacts and water recovery")]
        [Range(0,.6f)] public float hullBounce=.34f;
        [Range(0,.6f)] public float wallBounce=.35f;
        [Range(.05f,.6f)] public float slideRecovery=.31f;
        [Range(.05f,.6f)] public float impactRecovery=.32f;
        [Range(0f,1f)] public float wallAssist=.67f;
        [Header("Broadside • planing and carve")]
        public float planeSpeed=22.5f, launchForce=43, keelRate=12, driftRate=3.05f;
        public float driftYaw=3.5f, jetTurn=1.93f, driftKick=8, wallKick=11;
        [Header("Damage")]
        public float ramThreshold=11, sinkDelay=2.2f;
    }

    public struct Helm
    {
        public float turn,gas,pitch,roll;
        public bool slide,boost,jump,fire,rear;
        public bool shoot,shootDown,fireDown,pie,pass;
        // Pilot one's normalized camera viewport, origin at lower left.
        public Vector2 cursor;
        public bool pointing;
        public int change;
        static readonly string[,] axes={{"Pad1Axis0","Pad1Axis1","Pad1Axis2","Pad1Axis3"},{"Pad2Axis0","Pad2Axis1","Pad2Axis2","Pad2Axis3"}};
        public static Helm Read(int id,int pad,bool jumpQueued,bool broadside)
        {
            bool Key(KeyCode a,KeyCode b)=>Input.GetKey(id==0?a:b);
            bool Tap(KeyCode a,KeyCode b)=>Input.GetKeyDown(id==0?a:b);
            bool Joy(int n)=>pad>=0&&Input.GetKey((KeyCode)((int)KeyCode.Joystick1Button0+pad*20+n));
            bool Press(int n)=>pad>=0&&Input.GetKeyDown((KeyCode)((int)KeyCode.Joystick1Button0+pad*20+n));
            var h=new Helm();
            h.turn=(Key(KeyCode.D,KeyCode.RightArrow)?1:0)-(Key(KeyCode.A,KeyCode.LeftArrow)?1:0);
            h.gas=(Key(KeyCode.W,KeyCode.UpArrow)||!broadside&&id==0&&Input.GetMouseButton(1)?1:0)-(Key(KeyCode.S,KeyCode.DownArrow)?1:0);
            h.jump=jumpQueued||Tap(KeyCode.Space,KeyCode.Comma)||Press(3);
            h.boost=Key(KeyCode.LeftShift,KeyCode.Slash)||Joy(1);
            h.slide=Key(KeyCode.E,KeyCode.Period)||id==0&&Input.GetKey(KeyCode.LeftAlt)||Joy(4);
            h.fire=Key(KeyCode.F,KeyCode.M)||!broadside&&id==0&&Input.GetMouseButton(0)||Joy(0);
            if(broadside){
                h.shoot=Key(KeyCode.G,KeyCode.L)||id==0&&Input.GetMouseButton(0);
                h.shootDown=Tap(KeyCode.G,KeyCode.L)||id==0&&Input.GetMouseButtonDown(0);
                h.fireDown=Tap(KeyCode.F,KeyCode.M)||Press(0);
                h.pass=Tap(KeyCode.X,KeyCode.U)||Press(6);
                h.pie=Tap(KeyCode.R,KeyCode.K)||id==0&&Input.GetMouseButtonDown(1)||Press(9);
            }
            h.rear=Key(KeyCode.C,KeyCode.B)||Joy(2);
            if(Tap(KeyCode.Q,KeyCode.N)||Press(5))h.change=1;
            if(id==0&&Mathf.Abs(Input.mouseScrollDelta.y)>.01f)h.change=Input.mouseScrollDelta.y>0?1:-1;
            if(pad>=0){
                float Axis(int i)=>Input.GetAxisRaw(axes[pad,i]);
                if(h.turn==0) h.turn=Axis(0);
                if(h.gas==0) h.gas=Axis(1);
                h.pitch=Axis(3);h.roll=Axis(2);
            }
            if(h.pitch==0)h.pitch=h.gas<0?h.gas:(h.boost?0:h.gas*(broadside?.12f:.65f));
            if(h.slide&&Mathf.Abs(h.roll)<.15f)h.roll=-h.turn;
            return h;
        }
    }
}
