using UnityEngine;

namespace SpiritRuins.Campaign
{
    public sealed class CampaignHazard : MonoBehaviour
    {
        private CampaignStage stage;
        private Vector2 velocity, extent;
        private Vector2? clippedOrigin;
        private float revealAt, activeAt, ends;
        private SpriteRenderer art;
        private Color color;
        private GameObject preview;
        private int form;
        private bool heartLance;
        private bool activated;
        private bool canDeflect;
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
        internal bool StartedMoving => activated;
        internal int ArenaElement;
        internal int ClimaxBeat;
        internal bool ReachesFeetSoon(Vector2 feet)
        {
            float horizon = .32f - Mathf.Max(0f, activeAt - Time.time);
            if (horizon <= 0 || velocity.sqrMagnitude < 1f) return false;
            Vector2 offset = feet + Vector2.up*.44f - (Vector2)transform.position;
            float arrival = Vector2.Dot(offset,velocity) / velocity.sqrMagnitude;
            Vector2 miss = offset - Mathf.Clamp(arrival,0,horizon)*velocity;
            return arrival >= 0 && Mathf.Abs(miss.x)<extent.x*.5f+.27f && Mathf.Abs(miss.y)<extent.y*.5f+.38f;
        }
#endif
        private static Sprite pixel;
        private static Sprite chevron, impactEdge, refuge;

        internal static Sprite PathArrow
        {
            get
            {
                if (!chevron) chevron = Raster(".+++....", "+###+...", ".+###+..", "..+###+.", "...+###+",
                                                "..+###+.", ".+###+..", "+###+...", ".+++....");
                return chevron;
            }
        }

        internal static Sprite ImpactEdge
        {
            get
            {
                if (!impactEdge) impactEdge = Raster(".++...", "+##+..", "+##+..", "+##+..",
                                                      "+##++.", "+####+", ".++++.");
                return impactEdge;
            }
        }

        internal static Sprite Refuge
        {
            get
            {
                if (!refuge) refuge = Raster("..+++++..", "++#####++", "+##+++##+", "+##...##+",
                                              "+##...##+", ".+##.##+.", "..+###+..", "...+#+...", "....+....");
                return refuge;
            }
        }

        public static Sprite Pixel
        {
            get
            {
                if(!pixel){var tex=Texture2D.whiteTexture;pixel=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f,tex.width);}
                return pixel;
            }
        }

        internal static CampaignHazard Spawn(CampaignBoss owner,Vector2 position,Vector2 size,Vector2 speed,
            float warningTime,float duration,Color tint,int element=0,bool stopAtEndpoint=false,float previewDelay=0)
        {
            var hazard=Spawn(owner.stage,position,size,speed,warningTime,duration,tint,element,stopAtEndpoint,previewDelay);
            hazard.transform.SetParent(owner.transform,true);
            if(owner.stage.chapter==6 && element==6)owner.IlluminateReflection(hazard,position,warningTime,previewDelay);
            return hazard;
        }

        public static CampaignHazard Spawn(CampaignStage owner, Vector2 position, Vector2 size, Vector2 speed,
            float warningTime, float duration, Color tint, int element=0,bool stopAtEndpoint=false,float previewDelay=0)
        {
            var go=new GameObject("Attack telegraph");
            go.transform.SetParent(owner.transform);
            go.transform.position=position;
            var hazard=go.AddComponent<CampaignHazard>();
            hazard.stage=owner;
            hazard.velocity=speed;
            hazard.canDeflect=speed.sqrMagnitude>.01f && size.x<=1.1f && size.y<=1.1f && element!=6;
            hazard.extent=size;
            if(stopAtEndpoint)hazard.clippedOrigin=position;
            hazard.color=tint;
            hazard.revealAt=Time.time+previewDelay;
            hazard.activeAt=Time.time+warningTime;
            hazard.ends=hazard.activeAt+duration;
            hazard.form = element;
            hazard.art = Renderer(go.transform, "Elemental attack", CombatEffectArt.Frame(element, 0, true), 8, size);
            hazard.art.flipX = speed.x < 0;
            if(speed.sqrMagnitude>.01f && element!=0)
                hazard.PreviewPath(speed*duration);
            if(previewDelay>0)
            {
                hazard.art.enabled=false;
                if(hazard.preview)hazard.preview.SetActive(false);
            }
            return hazard;
        }

        private bool heldAtSocket;
        internal void AimFromSocket(Vector2 direction)
        {
            if(!heldAtSocket || direction.sqrMagnitude<.0001f)return;
            if(preview)
                preview.transform.Rotate(0,0,Vector2.SignedAngle(velocity,direction));
            velocity=direction.normalized*velocity.magnitude;
            art.flipX=velocity.x<0;
        }
        internal void PositionAtSocket(Vector2 point,bool release)
        {
            heldAtSocket=!release;
            transform.position=point;
            clippedOrigin=point;
            if(release)
            {
                float flight=ends-activeAt;
                activeAt=Time.time;
                ends=activeAt+flight;
            }
        }

        internal void UseHeartLance()
        {
            heartLance=true;
            art.sprite=CombatEffectArt.HeartLance(0,true);
            Vector2 source=art.sprite.bounds.size;
            art.transform.localScale=new Vector3(extent.x/source.x,extent.y/source.y,1);
        }

        private Sprite EffectFrame(int frame,bool warning)
        {
            return heartLance?CombatEffectArt.HeartLance(frame,warning):CombatEffectArt.Frame(form,frame,warning);
        }

        private void PreviewPath(Vector2 path)
        {
            preview=new GameObject("Attack direction");
            preview.transform.SetParent(transform,false);
            int count=Mathf.Clamp(Mathf.FloorToInt(path.magnitude/1.8f),1,5);
            float angle=Mathf.Atan2(path.y,path.x)*Mathf.Rad2Deg;
            for(int i=1;i<=count;i++)
            {
                var mark=Renderer(preview.transform,"Path",PathArrow,7,new Vector2(.24f,.19f));
                mark.transform.localPosition=path*((float)i/count);
                mark.transform.localRotation=Quaternion.Euler(0,0,angle);
                mark.color=Color.Lerp(color,new Color(1,.86f,.63f),.53f);
            }
        }

        private static SpriteRenderer Renderer(Transform parent,string label,Sprite sprite,int order,Vector2 size)
        {
            var r=new GameObject(label).AddComponent<SpriteRenderer>();
            r.transform.SetParent(parent,false);
            r.sprite=sprite;
            r.sortingOrder=order;
            r.transform.localScale=new Vector3(size.x/sprite.bounds.size.x,size.y/sprite.bounds.size.y,1);
            return r;
        }

        internal static Sprite Raster(params string[] rows)
        {
            int w=rows[0].Length, h=rows.Length;
            var ink=new Color32[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                char c=rows[h-y-1][x];
                if(c=='#')ink[y*w+x]=new Color32(255,255,255,255);
                else if(c=='+')ink[y*w+x]=new Color32(78,78,95,255);
            }
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false);
            tex.filterMode=FilterMode.Point;
            tex.wrapMode=TextureWrapMode.Clamp;
            tex.SetPixels32(ink);
            tex.Apply(false,true);
            return Sprite.Create(tex,new Rect(0,0,w,h),Vector2.one*.5f,w,0,SpriteMeshType.FullRect);
        }

        private void Update()
        {
            float now=Time.time;
            if(!heldAtSocket && now>=ends){Destroy(gameObject);return;}
            if(now<revealAt)return;
            if(!art.enabled)
            {
                art.enabled=true;
                if(preview)preview.SetActive(true);
            }
            if(heldAtSocket || now<activeAt)
            {
                float progress = Mathf.InverseLerp(revealAt, activeAt, now);
                art.sprite = EffectFrame(Mathf.Min(3, (int)(progress * 4)), true);
                art.color = new Color(1, 1, 1, .70f + .30f * progress);
                return;
            }
            if(!activated)
            {
                activated=true;
                art.color=Color.white;
                if(preview)preview.SetActive(false);
            }
            art.sprite = EffectFrame((int)((now-activeAt)*12),false);
            // A shield-clipped beam must not inherit the fraction of the first
            // frame spent warning. Its duration is the exact time to contact.
            if(clippedOrigin.HasValue)transform.position=clippedOrigin.Value+velocity*(now-activeAt);
            else transform.position+=(Vector3)(velocity*Time.deltaTime);
            var delta=(Vector2)transform.position-stage.Body.position-Vector2.up*.44f;
            if(canDeflect && stage.CutsProjectile(new Bounds(transform.position,extent)))
            {
                gameObject.SetActive(false);Destroy(gameObject);return;
            }
            if(!stage.EvadingAttack && Mathf.Abs(delta.x)<extent.x*.5f+.27f && Mathf.Abs(delta.y)<extent.y*.5f+.38f)
            {
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
                bool alreadyDying=stage.DyingForAudit;
#endif
                stage.Hurt(transform.position.x);
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
                if (ArenaElement!=0 && !alreadyDying && stage.DyingForAudit)
                    CampaignTrial.RecordAreaDeath(stage,ArenaElement);
                if (ClimaxBeat!=0 && !alreadyDying && stage.DyingForAudit)
                    CampaignTrial.RecordClimaxDeath(stage,ClimaxBeat);
#endif
            }
        }
    }
}
