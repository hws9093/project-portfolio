using UnityEngine;

namespace SpiritRuins.Campaign
{
    // The six severed chains uncover a final, playable altar on the exit side.
    public sealed class CrownSeal : MonoBehaviour
    {
        public enum Step { Wind, Shadow, Lens, Ledge, Ring, Broken }
        public Step Current { get; private set; }
        public float WindX => transform.position.x + 1.8f;
        public float ShadowX => shadow.transform.position.x;
        public float LensX => lens.transform.position.x;
        public float PlatformX => platform.bounds.center.x;
        public float RingX => ring.transform.position.x;
        private CampaignStage stage;
        private CampaignDevice shadow, lens;
        private Collider2D windScreen, platform;
        private SpriteRenderer ring, spirit, captiveHeart, windIron;
        private float freedAt;
        private float gustUntil;
        private System.Action finish;
        private static readonly string[] Hints = {
            "바람으로 교대하고, 첫 문 앞에서 점프해 {2} + {0}",
            "막 앞에 착지해 어둠으로 교대하고 {2} + {0}",
            "별 문양 앞에서 빛으로 교대하고 {0}",
            "빛이 드러낸 발판 위에 올라서기",
            "발판 오른쪽의 쇠고리 위로 점프하고 {1} 길게 눌러 찍기"
        };

        public static CrownSeal Open(CampaignStage owner, Transform arena, System.Action finish)
        {
            var altar = new GameObject("Heart clasp").AddComponent<CrownSeal>();
            altar.transform.SetParent(arena, false);
            altar.stage = owner;
            altar.finish = finish;
            // After the fight the two shelters have served their purpose. Leave a clear landing on the right.
            foreach (Transform child in arena)
                if (child.name == "Refuge" && child.position.x > arena.position.x) child.gameObject.SetActive(false);
            altar.windScreen = altar.Surface("Wind lattice", "GaleGate", 1.8f, 1.6f, .55f, 3.2f, false);
            altar.windIron = altar.windScreen.GetComponentInChildren<SpriteRenderer>();
            var wall = altar.Surface("Shadow curtain", "ShadeVeil", 4.8f, 2.0f, .75f, 4f, false);
            altar.shadow = altar.Device(5, 4.8f, wall, wall.GetComponentInChildren<SpriteRenderer>());
            altar.platform = altar.Surface("Astral step", "StarLedge", 8.3f, 1.35f, 2.4f, .30f, true);
            var lensGlass = altar.Art("Observatory lens", Resources.Load<Sprite>("Altar/StarLens"), 7f, .45f, .94f);
            lensGlass.sortingOrder = -1;
            altar.lens = altar.Device(6, 7f, altar.platform, lensGlass);
            altar.ring = altar.Art("Iron clasp", Resources.Load<Sprite>("Altar/HeartShackle"), 10.3f, .73f, 1f);
            altar.captiveHeart = altar.Art("Captive heart", Resources.Load<Sprite>("StoryHeart"), 10.3f, .86f, .53f);
            altar.captiveHeart.sortingOrder = 5;
            altar.spirit = altar.Art("Freed gatekeeper", owner.keeperForm, 11.7f, .10f, 1.0f);
            altar.spirit.color = new Color(.68f,.88f,1,.68f);
            altar.spirit.enabled = false;
            Physics2D.SyncTransforms();
            return altar;
        }

        private SpriteRenderer Art(string name, Sprite sprite, float x, float y, float size)
        {
            var part = new GameObject(name).AddComponent<SpriteRenderer>();
            part.transform.SetParent(transform,false);
            part.transform.localPosition = new Vector2(x,y);
            part.transform.localScale = Vector3.one * size;
            part.sprite = sprite;
            part.sortingOrder = 4;
            return part;
        }

        private Collider2D Surface(string name, string artName, float x, float y, float width, float height, bool oneWay)
        {
            var obstacle = new GameObject(name);
            obstacle.transform.SetParent(transform,false);
            obstacle.transform.localPosition = new Vector2(x,y);
            obstacle.layer = LayerMask.NameToLayer("Platform");
            var box = obstacle.AddComponent<BoxCollider2D>();
            box.size = new Vector2(width,height);

            var art = new GameObject("Carving").AddComponent<SpriteRenderer>();
            art.transform.SetParent(obstacle.transform, false);
            art.sprite = Resources.Load<Sprite>("Altar/"+artName);
            art.sortingOrder = -2;
            Vector2 size = art.sprite.bounds.size;
            float scale = oneWay ? width/size.x : height/size.y;
            art.transform.localScale = Vector3.one*scale;
            // Keep the painted walkable lip on the same plane as the one-way collider.
            if(oneWay)art.transform.localPosition=Vector3.up*((height-size.y*scale)*.5f);
            if (oneWay) { box.usedByEffector=true; obstacle.AddComponent<PlatformEffector2D>(); }
            return box;
        }

        private CampaignDevice Device(int element, float x, Collider2D surface, SpriteRenderer sign)
        {
            var device = new GameObject("Seal mechanism "+element).AddComponent<CampaignDevice>();
            device.transform.SetParent(transform,false);
            device.transform.localPosition=new Vector2(x,.45f);
            device.stage=stage;device.id="crown.clasp."+element;device.element=element;device.sign=sign;device.surface=surface.gameObject;
            return device;
        }

        public void Cast(int element, int facing)
        {
            if (Current==Step.Wind && element==4 && facing>0 && !stage.Motor.IsGrounded &&
                Mathf.Abs(stage.Body.position.x-WindX)<3.8f)
            {
                gustUntil=Time.time+.34f;
                windScreen.enabled=false;
                windIron.color=new Color(.64f,1f,.91f,.28f);
            }
            if (Current==Step.Shadow && element==5 && facing>0) shadow.Cast(facing);
            if (Current>=Step.Lens && Current<Step.Broken && element==6) lens.Cast(facing);
        }

        private void Advance(Step next)
        {
            Current=next;
            stage.Signal(FieldSound.Device);
            Debug.Log("CROWN CLASP "+next);
        }

        private void Update()
        {
            if (Time.timeScale==0 || !stage.Body) return;
            if (Current==Step.Broken)
            {
                float t=Mathf.SmoothStep(0,1,(Time.time-freedAt)/.40f);
                Vector3 start=ring.transform.position+Vector3.up*.13f;
                Vector3 end=stage.Body.transform.position+Vector3.up*.58f;
                captiveHeart.transform.position=Vector3.Lerp(start,end,t)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*.55f);
                return;
            }
            captiveHeart.transform.localScale=Vector3.one*(.54f+.035f*Mathf.Max(0,Mathf.Sin(Time.time*6)));

            Vector2 foot=stage.Body.position;
            stage.status.text=string.Format(Hints[(int)Current], CampaignBindings.Label(CampaignAction.Skill),
                CampaignBindings.Label(CampaignAction.Jump), CampaignBindings.Label(CampaignAction.Right));
            switch(Current)
            {
                case Step.Wind:
                    if(!windScreen.enabled && Time.time<=gustUntil && foot.x>WindX+.25f && foot.y>transform.position.y+.3f)
                    { windScreen.gameObject.SetActive(false); Advance(Step.Shadow); }
                    else if(Time.time>gustUntil){windScreen.enabled=true;windIron.color=Color.white;}
                    break;
                case Step.Shadow:
                    if(shadow.Active && !stage.Motor.Phasing && foot.x>ShadowX+.6f) Advance(Step.Lens);
                    break;
                case Step.Lens:
                    if(lens.Active) Advance(Step.Ledge);
                    break;
                case Step.Ledge:
                    if(platform.gameObject.activeSelf && stage.Motor.IsGrounded &&
                        Mathf.Abs(foot.y-platform.bounds.max.y)<.16f && Mathf.Abs(foot.x-PlatformX)<1.35f) Advance(Step.Ring);
                    break;
                case Step.Ring:
                    float top=ring.transform.position.y+.36f;
                    if(stage.Motor.IsStomping && Mathf.Abs(foot.x-RingX)<.7f && stage.Motor.PreviousFoot.y>=top-.12f && foot.y<=top+.10f)
                    {
                        Advance(Step.Broken);
                        freedAt=Time.time;
                        spirit.enabled=true;
                        finish();
                    }
                    break;
            }
        }

    }
}
