using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpiritRuins.Campaign
{
    public sealed class GuardianActor : MonoBehaviour
    {
        public enum Pose { Idle, Breathe, Windup, Coil, Strike, Follow, Recover }

        // Coordinates are in the left-facing 96 x 80 source art, measured from its
        // upper left corner. The lower target stays accessible to grounded spells.
        private struct Anatomy
        {
            public readonly float height;
            public readonly int idleInkRows;
            public readonly Rect torso, lower;
            public Anatomy(float height, int idleInkRows, Rect torso, Rect lower)
            {
                this.height=height;
                this.idleInkRows=idleInkRows;
                this.torso=torso;
                this.lower=lower;
            }
        }

        private static readonly Anatomy[] Bodies =
        {
            default,
            new Anatomy(4.34f, 48, new Rect(38,42,25,20), new Rect(38,59,16,16)),
            new Anatomy(3.98f, 43, new Rect(49,40,14,18), new Rect(34,60,28,15)),
            new Anatomy(4.67f, 47, new Rect(36,44,23,19), new Rect(35,61,26,14)),
            new Anatomy(4.03f, 43, new Rect(33,48,19,13), new Rect(30,58,11,10)),
            new Anatomy(4.72f, 71, new Rect(34,29,25,22), new Rect(45,51,22,21)),
            new Anatomy(4.50f, 74, new Rect(34,29,29,26), new Rect(40,55,16,14)),
            new Anatomy(5.94f, 74, new Rect(49,35,22,24), new Rect(34,59,30,16))
        };

        private CampaignStage stage;
        private Rigidbody2D body;
        private SpriteRenderer skin;
        private Material resonance;
        private static readonly int Impact=Shader.PropertyToID("_Impact");
        private static readonly int SpiritLight=Shader.PropertyToID("_SpiritLight");
        private BoxCollider2D core, lower, attack;
        private Collider2D player;
        private readonly Sprite[] frames=new Sprite[7];
        private readonly Bounds[] ink=new Bounds[7];
        private float scale, hurtUntil;
        private Vector2 foot, drawingOffset;
        private float currentHeight=1f;
        private bool facingRight;
        private Pose pose;
        private Anatomy anatomy;
        private const float Baseline=77f;
        private const float Ppu=16f;

        public Vector2 Heart => core.bounds.center;
        public Vector2 Foot => foot;
        internal Vector2 LowerBody => lower.bounds.center;
        public SpriteRenderer BodyRenderer => skin;
        public Bounds VisualBounds
        {
            get
            {
                Bounds outline=ink[(int)pose];
                Vector3 center=outline.center;
                if(facingRight)center.x=-center.x;
                return new Bounds(skin.transform.TransformPoint(center),skin.transform.TransformVector(outline.size));
            }
        }

        public static GuardianActor Create(CampaignStage owner,Transform arena)
        {
            var go=new GameObject("Guardian combatant");
            go.transform.SetParent(arena,false);
            var actor=go.AddComponent<GuardianActor>();
            actor.stage=owner;
            actor.player=owner.hero.GetComponent<Collider2D>();
            actor.anatomy=Bodies[owner.chapter];
            string path="GuardianBodies/G"+owner.chapter+"_";
            var points=new List<Vector2>();
            foreach(Pose pose in Enum.GetValues(typeof(Pose)))
            {
                Sprite sprite=Resources.Load<Sprite>(path+pose);
                if(!sprite)throw new InvalidOperationException("Missing guardian body "+path+pose);
                actor.frames[(int)pose]=sprite;
                actor.ink[(int)pose]=OutlineBounds(sprite,points);
            }
            // The generated physics outline has a margin around the visible pixels.
            actor.scale=actor.anatomy.height*Ppu/actor.anatomy.idleInkRows;
            actor.body=go.AddComponent<Rigidbody2D>();
            actor.body.bodyType=RigidbodyType2D.Kinematic;
            actor.body.useFullKinematicContacts=true;
            actor.skin=new GameObject("Animated body").AddComponent<SpriteRenderer>();
            actor.skin.transform.SetParent(go.transform,false);
            actor.skin.sortingOrder=-1;
            var shader=Resources.Load<Shader>("GuardianResonance");
            if(!shader)throw new InvalidOperationException("Missing GuardianResonance shader");
            actor.resonance=new Material(shader);
            actor.skin.sharedMaterial=actor.resonance;
            actor.core=go.AddComponent<BoxCollider2D>();
            actor.core.isTrigger=true;
            actor.lower=go.AddComponent<BoxCollider2D>();
            actor.lower.isTrigger=true;
            actor.attack=go.AddComponent<BoxCollider2D>();
            actor.attack.isTrigger=true;
            actor.attack.enabled=false;
            actor.Move((Vector2)arena.position+Vector2.right*2,false,Pose.Idle);
            return actor;
        }

        private static Bounds OutlineBounds(Sprite sprite,List<Vector2> points)
        {
            Bounds bounds=default;
            bool first=true;
            for(int i=0;i<sprite.GetPhysicsShapeCount();i++)
            {
                sprite.GetPhysicsShape(i,points);
                foreach(Vector2 point in points)
                {
                    if(first){bounds=new Bounds(point,Vector3.zero);first=false;}
                    else bounds.Encapsulate(point);
                }
            }
            if(first || bounds.size.y<.01f)throw new InvalidOperationException("Missing sprite physics outline on "+sprite.name);
            return bounds;
        }

        public void Move(Vector2 basePoint,bool right,Pose frame,float height=1)
        {
            foot=basePoint;
            body.position=basePoint;
            facingRight=right;
            pose=frame;
            currentHeight=height;
            skin.sprite=frames[(int)frame];
            skin.flipX=right;
            skin.transform.localScale=new Vector3(scale,scale*height,1);
            float recoil=Time.time<hurtUntil?Mathf.Sin((hurtUntil-Time.time)*47)*.085f:0;
            drawingOffset=Vector2.right*recoil;
            skin.transform.localPosition=new Vector3(recoil,(Baseline-40f)*scale*height/Ppu,0);
            skin.color=Color.white;
            Place(core,anatomy.torso);
            Place(lower,anatomy.lower);
        }

        private Vector2 PixelOffset(Vector2 pixel,bool right,float height)
        {
            return new Vector2((pixel.x-48f)*(right?-1:1),(Baseline-pixel.y)*height)*(scale/Ppu);
        }

        internal Pose CurrentPose => pose;
        internal Vector2 WorldSocket(Vector2 pixel) =>
            foot + drawingOffset + PixelOffset(pixel,facingRight,currentHeight);
        internal Vector2 SocketOffset(Vector2 pixel,bool right,float height=1f) => PixelOffset(pixel,right,height);

        private void Place(BoxCollider2D collider,Rect pixels)
        {
            collider.offset=PixelOffset(pixels.center,facingRight,currentHeight)+drawingOffset;
            collider.size=Vector2.Scale(pixels.size,new Vector2(1,currentHeight))*(scale/Ppu);
        }

        // The king's lower coil is in jumping range from the arena floor.
        private BoxCollider2D StompBody => stage.chapter==7 ? lower : core;
        internal float StompHeight => StompBody.bounds.center.y;

        internal bool WithinStompReach(float margin)
        {
            var distance=StompBody.Distance(player);
            return distance.isOverlapped || distance.distance<=margin;
        }

        // Jaw openings on the 96 x 80 left-facing water-serpent frames.
        private static readonly Vector2[] WaterJaw = {
            new Vector2(20,48), new Vector2(20,48), new Vector2(22,50),
            new Vector2(19,58), new Vector2(10,51), new Vector2(10,51), new Vector2(20,48)
        };
        internal Vector2 WaterMouth => WorldSocket(WaterJaw[(int)pose]);
        internal Vector2 WaterFiringOffset(bool right) => PixelOffset(WaterJaw[(int)Pose.Strike],right,1);

        // Only the striking limb is dangerous. Feet, wings and trailing cloth
        // remain safe to move past while circling or clearing the refuge.
        public Vector2 ContactOffset(int element,bool right,float height)
        {
            Vector2 socket;
            if(element==1)socket=stage.chapter==7?new Vector2(47,71):new Vector2(42,72);
            else if(element==3)socket=stage.chapter==7?new Vector2(11,67):new Vector2(16,70);
            else socket=stage.chapter==7?new Vector2(11,44):new Vector2(10,70);
            return PixelOffset(socket,right,height);
        }

        public void SetContact(int element,bool live)
        {
            attack.enabled=live;
            if(!live)return;
            attack.offset=ContactOffset(element,facingRight,currentHeight)+drawingOffset;
            attack.size=Vector2.Scale(ContactSize(element),new Vector2(1,currentHeight));
        }

        internal Vector2 ContactSize(int element)
        {
            Vector2 pixels=element==1?new Vector2(26,10):element==3?new Vector2(16,11):new Vector2(12,9);
            return pixels*(scale/Ppu);
        }

        public bool HitBy(Vector2 point) => core.OverlapPoint(point) || lower.OverlapPoint(point);

        public bool HitBy(Bounds attackBounds,Vector2 origin,int platformMask)
        {
            return HitsVisibleTarget(core,attackBounds,origin,platformMask) || HitsVisibleTarget(lower,attackBounds,origin,platformMask);
        }

        private static bool HitsVisibleTarget(BoxCollider2D target,Bounds attackBounds,Vector2 origin,int platformMask)
        {
            if(!target.enabled || !attackBounds.Intersects(target.bounds))return false;
            Vector2 contact=target.ClosestPoint(attackBounds.ClosestPoint(origin));
            return (contact-origin).sqrMagnitude<.0001f || !Physics2D.Linecast(origin,contact,platformMask).collider;
        }

        public void Flash(Vector2 contact)
        {
            hurtUntil=Time.time+.14f;
            var sprite=skin.sprite;
            Vector2 local=skin.transform.InverseTransformPoint(contact);
            if(skin.flipX)local.x=-local.x;
            Vector2 texel=local*sprite.pixelsPerUnit+sprite.pivot+sprite.rect.position;
            resonance.SetVector(Impact,new Vector4(texel.x,texel.y,Time.time,1));
        }

        public void SetResonance(Color tint,float strength)
        {
            if(!resonance)return;
            tint.a=Mathf.Clamp01(strength);
            resonance.SetColor(SpiritLight,tint);
        }

        private void OnDestroy()
        {
            if(resonance)Destroy(resonance);
        }

        public void Show(bool show)
        {
            skin.enabled=show;
            core.enabled=show;
            lower.enabled=show;
            attack.enabled=false;
        }

        private void FixedUpdate()
        {
            if(!attack.enabled || !player || !stage.Body || Time.timeScale==0)return;
            if(!stage.EvadingAttack && attack.Distance(player).isOverlapped)stage.Hurt(attack.bounds.center.x);
        }
    }
}
