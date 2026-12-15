using UnityEngine;

namespace SpiritRuins.Campaign
{
    // All machinery is anchored to the room behind the combatants. Facing, zoom and
    // the moving attack origins never drag the physical altar across the arena.
    internal sealed class GuardianArenaRelic : MonoBehaviour
    {
        private const int Links = 9;
        private static Texture2D plates, spans;
        private static Sprite emptyShackle;
        private static readonly Sprite[,] parts = new Sprite[7,5];
        private static readonly Sprite[] stock = new Sprite[7];
        private readonly SpriteRenderer[] halves = new SpriteRenderer[2];
        private readonly SpriteRenderer[] hoists = new SpriteRenderer[2];
        private readonly SpriteRenderer[] wheels = new SpriteRenderer[2];
        private readonly SpriteRenderer[,] cable = new SpriteRenderer[2,Links];
        private readonly SpriteRenderer[] crosshead = new SpriteRenderer[2];
        private readonly SpriteRenderer[] exposedEdge = new SpriteRenderer[2];
        private Transform head;
        private SpriteRenderer vessel;
        private CampaignBoss boss;
        private int chapter, beat;
        private float entered, hit;
        private bool dormant, ruined;
        private float brightness = 1f;

        internal void RestoreKing(CampaignBoss owner, bool defeated)
        {
            if (!head) Build(7);
            boss = owner;
            transform.position = owner.transform.position;
            dormant = !defeated;
            ruined = defeated;
            beat = defeated ? 4 : 0;
            entered = hit = Time.time - 2;
            if (!emptyShackle) emptyShackle=Resources.Load<Sprite>("GuardianClimax/EmptyShackle");
            vessel.sprite = owner.Defeated ? emptyShackle : parts[6,4];
            Position();
            enabled = defeated && !owner.Defeated;
        }

        internal void Strike(CampaignBoss owner, int room, int step)
        {
            if (!head) Build(room);
            if (step == 0 || !gameObject.activeSelf)
            {
                entered = Time.time;
                gameObject.SetActive(true);
            }
            enabled = true;
            dormant = ruined = false;
            boss = owner;
            transform.position = owner.transform.position;
            beat = step;
            hit = Time.time;
            Position();
        }

        private SpriteRenderer Piece(Transform parent, string label, int order, Sprite art)
        {
            var renderer = new GameObject(label).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent,false);
            renderer.sprite = art;
            renderer.sortingOrder = order;
            return renderer;
        }

        private void Build(int room)
        {
            chapter = room;
            if (!plates) plates = Resources.Load<Texture2D>("GuardianClimax/ArenaRelics");
            if (!spans) spans = Resources.Load<Texture2D>("GuardianClimax/RelicSpans");
            int row = room-1;
            if (!parts[row,0])
            {
                int y = plates.height-room*96;
                for (int i=0;i<5;i++)
                {
                    int x = i < 2 ? i*56 : (i-1)*112;
                    var rect = new Rect(x, y, i < 2 ? 56 : 112, 96);
                    parts[row,i] = Sprite.Create(plates,rect,Vector2.one*.5f,16,0,SpriteMeshType.FullRect);
                }
                stock[row] = Sprite.Create(spans,new Rect(0,spans.height-room*16,32,16),
                    Vector2.one*.5f,16,0,SpriteMeshType.FullRect);
            }
            head = new GameObject("Suspended relic").transform;
            head.SetParent(transform,false);
            for (int side=0;side<2;side++)
            {
                if (chapter == 7)
                {
                    var metalwork=Resources.Load<Sprite>("GuardianClimax/CrownCrosshead");
                    crosshead[side]=Piece(transform,"Riveted arch",-10,metalwork);
                    crosshead[side].flipX=side==1;
                    var fracture=Resources.Load<Sprite>("GuardianClimax/CastingFracture");
                    exposedEdge[side]=Piece(head,"Torn bronze lip",-5,fracture);
                    exposedEdge[side].flipX=side==1;
                }
                halves[side] = Piece(head,"Articulated shell",-6,parts[row,side]);
                hoists[side] = Piece(transform,"Anchor plinth",-9,parts[row,2]);
                hoists[side].flipX = side == 1;
                wheels[side] = Piece(transform,"Winch",room==7 ? -10 : -8,parts[row,3]);
                for (int i=0;i<Links;i++) cable[side,i] = Piece(transform,"Tension span",-7,stock[row]);
            }
            vessel = Piece(transform,room==7 ? "Vessel in the shackle" : "Spirit core",-5,parts[row,4]);
        }

        private void Update()
        {
            if (ruined && boss && boss.Fighting)
            {
                float beatPulse = Mathf.Pow(Mathf.Max(0,Mathf.Sin(Time.time*6.1f)),6);
                vessel.transform.localScale=Vector3.one*(1.38f+.11f*beatPulse);
                return;
            }
            if (!boss || !boss.Fighting)
            {
                if (chapter == 7 && boss) RestoreKing(boss, boss.ReturningHeart || boss.Defeated);
                else gameObject.SetActive(false);
                return;
            }
            if (beat == (chapter==7 ? 4 : 3) && Time.time-hit >= 1.70f)
            {
                if (chapter == 7) RestoreKing(boss, true);
                else gameObject.SetActive(false);
                return;
            }
            Position();
        }

        private void Position()
        {
            bool king = chapter == 7;
            bool breaking = beat == (king ? 4 : 3);
            float age = Mathf.Max(0,Time.time-hit);
            float ignition = dormant ? 0 : Mathf.SmoothStep(0,1,(Time.time-entered)/.77f);
            float rise = king ? 1f : ignition;
            float split = breaking ? Mathf.SmoothStep(0,1,age/.67f) : 0;
            float gone = breaking ? Mathf.SmoothStep(0,1,(age-.92f)/.78f) : 0;
            float recoil = beat == 0 ? 0 : Mathf.Exp(-6*age)*Mathf.Sin(18*age);
            float strain = Mathf.Min(beat,3)/3f;
            float shellGap = (king ? .12f : .08f)*strain + (king ? 2.12f : 1.20f)*split;
            float elevation = 4.48f+(1-rise)*1.40f-.16f*recoil-(king?.65f:.35f)*split;
            if (king) elevation += .42f*(1-ignition);
            float fade = king ? Mathf.Lerp(.56f,1f,ignition) : rise*(1-gone);
            brightness = king ? Mathf.Lerp(.88f, 1f, ignition)*(1-.19f*gone) : 1f;
            float frameShade = chapter==1 || chapter==5 ? .58f : chapter==6 ? .42f : .79f;
            float pitch = chapter==4 ? (Time.time-entered)*52 : chapter==6 ? 12*Mathf.Sin((Time.time-entered)*.65f) : 0;
            head.localPosition = Vector2.up*elevation;
            head.localRotation = Quaternion.Euler(0,0,pitch);
            float headScale = king ? .89f : .77f;
            for (int j=0;j<2;j++)
            {
                int sign = j==0 ? -1 : 1;
                halves[j].transform.localPosition = new Vector2(sign*(1.75f*headScale+shellGap),-.52f*split);
                halves[j].transform.localRotation = Quaternion.Euler(0,0,-sign*(2.5f*recoil+29*split));
                halves[j].transform.localScale = Vector3.one*headScale;
                SetFade(halves[j],fade*(1-.36f*split)*(king ? 1 : .78f));
                if (king)
                {
                    var edge=exposedEdge[j];
                    edge.transform.localPosition=halves[j].transform.localPosition-new Vector3(sign*1.67f*headScale,.02f);
                    edge.transform.localRotation=halves[j].transform.localRotation;
                    edge.transform.localScale=Vector3.one*headScale;
                    SetFade(edge,split*fade*(1-.48f*gone));
                }
                Vector2 tower = new Vector2(sign*(5.96f+(1-rise)*1.42f+.17f*recoil),2.58f-(1-rise)*1.85f-gone*.75f);
                if (king)
                {
                    var brace = crosshead[j];
                    brace.transform.localPosition = new Vector2(sign*3.72f,4.82f+(1-rise)*1.35f);
                    brace.transform.localScale = new Vector3(.95f,.96f,1);
                    SetFade(brace,fade);
                }
                hoists[j].transform.localPosition = tower;
                hoists[j].transform.localScale = Vector3.one*.93f;
                SetFade(hoists[j],fade*(king ? .93f : frameShade));
                Vector2 winch = tower+new Vector2(sign*(king ? -.13f : -.20f), king ? (j==0 ? 1.25f : 1.10f) : .92f);
                wheels[j].transform.localPosition=winch;
                wheels[j].transform.localScale=king ? new Vector3(j==0 ? .71f : .52f,j==0 ? .65f : .48f,1) : Vector3.one*.63f;
                wheels[j].transform.localRotation=Quaternion.Euler(0,0,sign*((Time.time-entered)*(chapter==4?80:20)+110*rise+64*split+12*recoil));
                SetFade(wheels[j],fade*(king ? .93f : frameShade));
                Vector2 collar = new Vector2(sign*(2.02f+shellGap),elevation-.10f-.50f*split);
                for (int i=0;i<Links;i++)
                {
                    float a=i/(float)Links,b=(i+1)/(float)Links;
                    Vector2 first=CablePoint(winch,collar,a,strain,age,breaking);
                    Vector2 last=CablePoint(winch,collar,b,strain,age,breaking);
                    // Break between links. The outer and inner pieces now hang on separate anchors.
                    float loose=king && beat>=3 ? Mathf.SmoothStep(0,1,breaking?1:age/.48f) : split;
                    float side=a<.5f?-1:1;
                    Vector2 drop=new Vector2(sign*side*.32f,-.81f)*loose*(1-Mathf.Abs(2*a-1));
                    var link=cable[j,i];
                    var axis=last-first;
                    link.transform.localPosition=(first+last)*.5f+drop;
                    link.transform.localScale=new Vector3(axis.magnitude*.56f,king?.61f:.49f,1);
                    link.transform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(axis.y,axis.x)*Mathf.Rad2Deg+side*loose*29);
                    float pulse = beat==0 ? 0 : Mathf.Clamp01(1-5*Mathf.Abs(a-age*2));
                    float shine=brightness*(.79f+.21f*pulse);
                    link.color=new Color(shine,shine,shine,fade*(king ? 1 : frameShade));
                }
            }
            vessel.transform.localPosition = new Vector2(0,elevation-(king?.54f:.08f)-.28f*split);
            float heartSize = king ? .42f+.88f*split+.12f*strain : .30f+.42f*split;
            vessel.transform.localScale=Vector3.one*(heartSize*(1+.055f*Mathf.Sin(age*17)));
            SetFade(vessel,fade*(king ? .30f+.70f*split : .86f));
            // After the rupture the exposed heart beats here until the king falls.
            if (ruined) vessel.color = new Color(.64f,.56f,.57f,.83f);
        }

        private static Vector2 CablePoint(Vector2 a, Vector2 b, float t, float strain, float age, bool breaking)
        {
            float bow=Mathf.Sin(t*Mathf.PI);
            float travel=breaking ? 0 : .14f*Mathf.Exp(-3*age)*Mathf.Sin(14*age-9*t);
            return Vector2.Lerp(a,b,t)+Vector2.up*bow*(travel-Mathf.Lerp(.66f,.12f,strain));
        }

        private void SetFade(SpriteRenderer renderer,float opacity)
        {
            if ((chapter == 1 || chapter == 5 || chapter == 6) && boss && boss.stage.Body)
            {
                // A character jumping through a bright lens must retain its silhouette.
                Vector3 hero = boss.stage.Body.position + Vector2.up*.55f;
                float distance = (renderer.bounds.ClosestPoint(hero)-hero).magnitude;
                opacity *= Mathf.Lerp(.52f,1f,Mathf.Clamp01(distance/.72f));
            }
            renderer.color = new Color(brightness,brightness,brightness,opacity);
        }
    }
}
