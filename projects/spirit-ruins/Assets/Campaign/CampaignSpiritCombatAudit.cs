#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpiritRuins.Campaign
{
    public partial class CampaignStage
    {
        internal void UseCombatProbeTargets(CampaignEnemy[] targets) => fieldEnemies=targets;
        internal bool ProbeVessel => vessel;
    }

    public sealed partial class CampaignEnemy
    {
        internal int ProbeHealth => remaining;
    }

    internal sealed class CampaignSpiritCombatAudit : MonoBehaviour
    {
        private static readonly Vector2 StartAt=new Vector2(-42,6.01f);
        private CampaignStage stage;
        private readonly CampaignEnemy[] targets=new CampaignEnemy[3];
        private string action;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            var args=Environment.GetCommandLineArgs();
            if(Array.IndexOf(args,"-spiritCombatAudit")<0 && Array.IndexOf(args,"-guardianPerchAudit")<0)return;
            CampaignInput.Replay=true;Time.captureDeltaTime=.02f;Application.runInBackground=true;
            var obj=new GameObject("Spirit combat input test");
            DontDestroyOnLoad(obj);obj.AddComponent<CampaignSpiritCombatAudit>();
        }

        private IEnumerator Start()
        {
            bool perches=Array.IndexOf(Environment.GetCommandLineArgs(),"-guardianPerchAudit")>=0;
            var run=new Stack<IEnumerator>();run.Push(perches?CheckReportedPerches():Check());
            while(run.Count>0)
            {
                object value;
                try
                {
                    var step=run.Peek();
                    if(!step.MoveNext()){run.Pop();continue;}
                    value=step.Current;
                    if(value is IEnumerator nested){run.Push(nested);continue;}
                }
                catch(Exception error)
                {
                    Debug.LogError("SPIRIT COMBAT FAIL "+action+" "+error);
                    Application.Quit(4);yield break;
                }
                yield return value;
            }
            Debug.Log(perches?"GUARDIAN CAMPING PASS":"SPIRIT COMBAT PASS six skills and six basic weapons");Application.Quit(0);
        }

        private IEnumerator CheckReportedPerches()
        {
            for(int chapter=2;chapter<=4;chapter++)
            {
                action="reported camping position, chapter "+chapter;
                var record=new CampaignRecord{chapter=chapter,unlocked=chapter,spiritMask=63,equipped=chapter==2?3:2};
                record.Flag("intro"+chapter);
                record.Flag("clue"+chapter);
                Time.timeScale=1;
                record.Flag("guardianVow"+chapter);
                record.Write();
                SceneManager.LoadScene(CampaignStage.Scenes[chapter]);
                yield return null;
                yield return null;
                stage=FindObjectOfType<CampaignStage>();
                var boss=stage.GetComponentInChildren<CampaignBoss>();
                Vector2 center=boss.transform.position;
                float x=center.x-(chapter==4?0:4);
                var support=Physics2D.Raycast(new Vector2(x,center.y+(chapter==4?.8f:2.2f)),Vector2.down,4,LayerMask.GetMask("Platform"));
                Require(support.collider && (chapter==4 || support.collider.usedByEffector),"reported platform missing");
                stage.Body.position=support.point+Vector2.up*.02f;
                stage.Body.velocity=Vector2.zero;
                stage.Motor.ResetAtCheckpoint();
                Physics2D.SyncTransforms();
                int attacks=0;
                bool engaged=false;
                for(int tick=0;tick<1500 && !stage.DyingForAudit;tick++)
                {
                    CampaignInput.Previous.Clear();
                    CampaignInput.Previous.UnionWith(CampaignInput.Held);
                    CampaignInput.Held.Clear();
                    if(tick%4==0)
                    {
                        CampaignInput.Held.Add(CampaignBindings.Get(CampaignAction.Attack));
                        CampaignInput.Held.Add(CampaignBindings.Get(CampaignAction.Skill));
                    }
                    yield return null;
                    engaged|=boss.Fighting;
                    if(Live(record.equipped))attacks++;
                }
                Require(engaged && attacks>0 && stage.DyingForAudit,$"engaged={engaged} castFrames={attacks} death={stage.DyingForAudit} pos={stage.Body.position} scale={Time.timeScale}");
                Debug.Log($"CAMPING HIT chapter={chapter} platform={support.collider.name} x={x:F1} y={support.point.y:F1} spirit={record.equipped} activeSkillFrames={attacks} bossHP={boss.CurrentHealth}/{boss.MaxHealth}");
                CampaignInput.Held.Clear();
                CampaignInput.Previous.Clear();
            }
        }

        private static void Require(bool ok,string detail)
        {
            if(!ok)throw new InvalidOperationException(detail);
        }

        private static GameObject Wall(Vector2 center,Vector2 size)
        {
            var go=new GameObject("Probe terrain");
            go.layer=LayerMask.NameToLayer("Platform");go.transform.position=center;
            go.AddComponent<BoxCollider2D>().size=size;return go;
        }

        private void PlaceTarget(int i,float dx,float dy=.52f)
        {
            targets[i].transform.position=StartAt+new Vector2(dx,dy);Physics2D.SyncTransforms();
        }

        private IEnumerator Ground()
        {
            for(int i=0;i<targets.Length;i++)PlaceTarget(i,10+i);
            stage.Body.position=StartAt;stage.Body.velocity=Vector2.zero;
            stage.Motor.ResetAtCheckpoint();Physics2D.SyncTransforms();
            yield return new WaitForSeconds(.12f);
            Require(stage.Motor.IsGrounded,"test floor missing");
        }

        private IEnumerator Press(params CampaignAction[] actions)
        {
            CampaignInput.Previous.Clear();CampaignInput.Held.Clear();
            foreach(var input in actions)CampaignInput.Held.Add(CampaignBindings.Get(input));
            yield return null;
            CampaignInput.Previous.UnionWith(CampaignInput.Held);CampaignInput.Held.Clear();
            yield return null;
            foreach (var strike in stage.GetComponentsInChildren<FieldStrike>())
            {
                if (!strike.enabled || strike.SkillElement==0 || strike.SkillElement==3) continue;
                var ink = strike.GetComponent<SpriteRenderer>();
                var drawn = ink.bounds;
                var hit = strike.SkillBounds;
                Require(ink.sprite && (drawn.center - hit.center).sqrMagnitude < .0001f &&
                    ((Vector2)(drawn.size - hit.size)).sqrMagnitude < .0001f, "sprite differs from skill hit area");
            }
        }

        private IEnumerator Next(int element,string name)
        {
            action=name;yield return Ground();yield return Press(CampaignAction.NextSpirit);
            Require(stage.ActiveElement==element,"mapped next-spirit input did not switch spirit");
        }

        private FieldStrike Live(int element)
        {
            foreach(var stroke in stage.GetComponentsInChildren<FieldStrike>())
                if(stroke.SkillElement==element && stroke.enabled)return stroke;
            return null;
        }

        private IEnumerator CheckBasics()
        {
            // Distance from the feet to a small target in the outer part of each weapon's reach.
            float[] distances = { 0, 1.15f, 2.12f, 1.10f, 2.44f, 2.64f, 1.02f };
            for (int style = 1; style <= 6; style++)
            {
                yield return Next(style, "basic weapon " + style);
                foreach (int direction in new[] { 1, -1 })
                {
                    yield return Ground();
                    yield return Press(direction > 0 ? CampaignAction.Right : CampaignAction.Left);
                    yield return new WaitForSeconds(.12f);
                    Require(stage.FacingDirection == direction, "mapped turn did not set facing");
                    Vector2 feet = stage.Body.position;
                    float reach = distances[style];
                    var head = targets[0].GetComponent<BoxCollider2D>();
                    head.size = new Vector2(.30f,.50f);
                    targets[0].transform.position = feet + new Vector2(direction * reach,.63f);
                    targets[1].transform.position = feet + new Vector2(direction * (reach + 1.3f),.63f);
                    targets[2].transform.position = feet + new Vector2(-direction * 1.05f,.63f);
                    Physics2D.SyncTransforms();
                    int near = targets[0].ProbeHealth, far = targets[1].ProbeHealth, behind = targets[2].ProbeHealth;
                    yield return Press(CampaignAction.Attack);
                    bool visible = false;
                    bool whipBackcast = false, whipUnrolled = false, whipReeled = false;
                    for (int frame = 0; frame < 40; frame++)
                    {
                        var weapon = Live(0);
                        if (weapon)
                        {
                            var drawn = weapon.GetComponent<SpriteRenderer>().bounds;
                            visible |= drawn.Intersects(head.bounds);
                            if (style == 2)
                            {
                                float tipFromWrist = direction * (weapon.SkillBounds.center.x - weapon.transform.position.x);
                                whipBackcast |= tipFromWrist < -.40f && drawn.size.y > .55f;
                                whipUnrolled |= whipBackcast && tipFromWrist > 1.65f;
                                whipReeled |= whipUnrolled && tipFromWrist < .65f;
                            }
                        }
                        if(style==3)Require(!stage.GetComponentInChildren<CinderVolley>(), "basic claw fired a projectile");
                        yield return null;
                    }
                    Require(visible, $"missing visible contact style={style} facing={direction}");
                    Require(targets[0].ProbeHealth == near - 65 && targets[1].ProbeHealth == far &&
                            targets[2].ProbeHealth == behind, $"unexpected basic damage style={style} facing={direction}");
                    Debug.Log($"WEAPON CONTACT style={style} facing={direction} reach={reach:F2} damage=65 behind=0 outside=0");
                    if (style == 2)
                    {
                        Require(whipReeled, "whip lost its backcast, unroll or recoil");
                        var stone = Wall(feet + new Vector2(direction * 1.45f,.9f), new Vector2(.24f,2.8f));
                        Physics2D.SyncTransforms();
                        yield return Press(CampaignAction.Attack);
                        yield return new WaitForSeconds(.55f);
                        Require(targets[0].ProbeHealth == near - 65, "lash reached through a wall");
                        Destroy(stone);
                        Debug.Log($"WHIP facing={direction} backcast, unroll, recoil and solid cover passed");
                    }
                    if (style != 3) continue;

                    targets[0].transform.position = feet + new Vector2(direction * 3.10f,.63f);
                    targets[1].transform.position = feet + new Vector2(direction * 2.25f,.63f);
                    Physics2D.SyncTransforms();
                    yield return new WaitUntil(()=>stage.SkillReady);
                    yield return Press(CampaignAction.Skill);
                    yield return new WaitForSeconds(.65f);
                    Require(targets[0].ProbeHealth == near - 65 - 180 && targets[1].ProbeHealth == far - 180,
                        "claw failed to reach two exposed enemies");
                    var cover = Wall(feet + new Vector2(direction * 1.82f,.9f),new Vector2(.25f,2.6f));
                    Physics2D.SyncTransforms();
                    yield return new WaitUntil(()=>stage.SkillReady);
                    yield return Press(CampaignAction.Skill);
                    yield return new WaitForSeconds(.65f);
                    Require(targets[0].ProbeHealth == near - 65 - 180 && targets[1].ProbeHealth == far - 180,
                        "claw pierced masonry");
                    Destroy(cover);
                    Debug.Log($"CINDER COVER facing={direction} exposed=180/180 sheltered=0/0");
                }
            }
        }

        private IEnumerator Check()
        {
            yield return null;
            var save=new CampaignRecord{chapter=7,unlocked=6,spiritMask=63,equipped=1,vessel=true};
            save.Flag("intro7");save.Write();SceneManager.LoadScene(CampaignStage.Scenes[7]);yield return null;
            stage=FindObjectOfType<CampaignStage>();
            Require(stage && stage.Record!=null,"chapter did not load");
            Wall(StartAt+Vector2.down*.52f,new Vector2(38,1));
            var room=stage.GetComponentInChildren<CampaignEncounter>(true);
            Require(room,"stationary training encounter unavailable");
            for(int i=0;i<targets.Length;i++)
            {
                var obj=new GameObject("Training target "+i,typeof(SpriteRenderer));
                obj.transform.SetParent(stage.transform);obj.transform.position=StartAt+Vector2.right*(10+i);
                var collider=obj.AddComponent<BoxCollider2D>();collider.size=new Vector2(.55f,.65f);collider.isTrigger=true;
                var enemy=obj.AddComponent<CampaignEnemy>();enemy.stage=stage;enemy.training=true;enemy.encounter=room;
                enemy.health=2000;targets[i]=enemy;
            }
            stage.UseCombatProbeTargets(targets);yield return null;

            action="earth spring input";
            var spring=Array.Find(stage.GetComponentsInChildren<CampaignDevice>(),device=>device.element==1);
            Require(spring,"altar spring missing");
            Bounds pad=spring.surface.GetComponent<Collider2D>().bounds;
            stage.Body.position=new Vector2(pad.center.x,pad.max.y+.02f);
            stage.Body.velocity=Vector2.zero;
            stage.Motor.ResetAtCheckpoint();
            Physics2D.SyncTransforms();
            yield return new WaitForSeconds(.12f);
            yield return Press(CampaignAction.Skill);
            Require(!spring.Active,"skill input fired the spring");
            yield return Press(CampaignAction.Attack);
            yield return new WaitForSeconds(.18f);
            Require(spring.Active && spring.LaunchedRider && stage.Body.position.y>pad.max.y+1.5f &&
                !stage.Motor.IsGrounded,"blade did not bounce rider off the spring");
            Debug.Log("SPIRIT INPUT earth spring launched rider on mapped basic attack");
            yield return new WaitForSeconds(.45f);

            action="earth";yield return Ground();yield return new WaitUntil(()=>stage.SkillReady);PlaceTarget(0,2.1f);
            int hp=targets[0].ProbeHealth;yield return Press(CampaignAction.Skill);yield return new WaitForSeconds(.43f);
            Require(targets[0].ProbeHealth==hp-100,"horizontal fissure missed");
            yield return new WaitUntil(()=>stage.SkillReady);PlaceTarget(0,0,2.4f);yield return Press(CampaignAction.AimUp,CampaignAction.Skill);
            yield return new WaitForSeconds(.22f);
            Require(targets[0].ProbeHealth==hp-200,"upward pillar missed overhead target");
            Debug.Log("SPIRIT INPUT earth forward and overhead hit");

            yield return Next(2,"water");
            yield return Press(CampaignAction.AimUp,CampaignAction.Skill);yield return new WaitForSeconds(.10f);
            float high=Live(2).SkillBounds.center.y;yield return new WaitUntil(()=>stage.SkillReady);
            yield return Press(CampaignAction.AimDown,CampaignAction.Skill);yield return new WaitForSeconds(.06f);
            var low=Live(2);Require(!low || low.SkillBounds.center.y<high-.4f,"aim did not change arc");
            yield return new WaitUntil(()=>stage.SkillReady);PlaceTarget(0,1.15f);PlaceTarget(1,1.85f);
            int direct=targets[0].ProbeHealth,nearby=targets[1].ProbeHealth;
            yield return Press(CampaignAction.Skill);yield return new WaitForSeconds(.35f);
            Require(targets[0].ProbeHealth==direct-100 && targets[1].ProbeHealth==nearby-65,"direct and splash totals differed");
            Debug.Log("SPIRIT INPUT water high/low arc, direct 100 and adjacent splash 65");

            yield return Next(3,"fire");PlaceTarget(0,3.4f);hp=targets[0].ProbeHealth;
            yield return Press(CampaignAction.Skill);
            Require(Live(3) && targets[0].ProbeHealth==hp,"fireball must travel before impact");
            yield return new WaitForSeconds(.16f);
            var volley=stage.GetComponentInChildren<CinderVolley>();
            Require(volley && volley.GetComponentsInChildren<SpriteRenderer>().Length==3,"fire skill failed to release three flames");
            yield return new WaitForSeconds(.50f);
            Require(targets[0].ProbeHealth==hp-180,"fire skill failed to hit at range");
            Debug.Log("SPIRIT INPUT fire projectile travel and 180 damage");

            yield return Next(4,"wind");
            Vector2 groundedStart=stage.Body.position;
            yield return Press(CampaignAction.Skill);yield return new WaitForSeconds(.12f);
            Require(stage.Body.position.x>groundedStart.x+1f,"grounded gust failed");
            yield return new WaitForSeconds(.32f);
            yield return Ground();float baseY=stage.Body.position.y;
            yield return Press(CampaignAction.AimUp,CampaignAction.Skill);yield return new WaitForSeconds(.12f);
            Require(stage.Body.position.y>baseY+1f && !stage.Motor.GustReady,"ascending gust failed");
            yield return new WaitForSeconds(.95f);
            yield return Ground();
            yield return Press(CampaignAction.Jump);yield return new WaitForSeconds(.06f);
            Vector2 start=stage.Body.position;
            var shot=CampaignHazard.Spawn(stage,start+new Vector2(1.1f,.53f),Vector2.one*.38f,Vector2.left,0,1,Color.cyan,2);
            var stationary=CampaignHazard.Spawn(stage,start+new Vector2(7,.53f),Vector2.one,Vector2.zero,0,1,Color.red,3);
            yield return Press(CampaignAction.Skill);yield return new WaitForSeconds(.11f);
            Require(stage.Body.position.x>start.x+1 && !shot && stationary && !stage.Motor.GustReady,"air dash or projectile deflection failed");
            Destroy(stationary.gameObject);
            Require(stage.Motor.GustCharges==0,"third wind cast did not empty charges");
            yield return new WaitForSeconds(.27f);
            Require(!stage.SkillReady && !stage.Motor.TryGust(1),"fourth wind cast before recharge");
            float nextCharge=stage.Motor.NextGustChargeIn;
            Require(nextCharge>0 && nextCharge<2f,"subsequent wind casts restarted recharge");
            yield return new WaitForSeconds(nextCharge+.05f);
            Require(stage.Motor.GustCharges==1,"first wind recharge");
            Debug.Log("SPIRIT INPUT wind airborne dash and projectile cut");

            yield return Next(5,"dark");PlaceTarget(0,1);
            hp=targets[0].ProbeHealth;yield return Press(CampaignAction.Skill);
            Require(stage.EvadingAttack && targets[0].ProbeHealth==hp-100,"shadow contact strike or dodge missing");
            CampaignHazard.Spawn(stage,stage.Body.position+Vector2.up*.45f,Vector2.one*.55f,Vector2.zero,0,.10f,Color.magenta,5);
            yield return new WaitForSeconds(.25f);Require(!stage.EvadingAttack && stage.ProbeVessel,"dodge window or damage protection failed");
            yield return Press(CampaignAction.Skill);Require(!stage.EvadingAttack,"shadow recast before cooldown");
            Debug.Log("SPIRIT INPUT dark damage, dodge, expiry and cooldown");

            yield return Next(6,"light");PlaceTarget(0,2);PlaceTarget(1,3);PlaceTarget(2,5);
            var wall=Wall(StartAt+new Vector2(4,1),new Vector2(.25f,2));Physics2D.SyncTransforms();
            hp=targets[0].ProbeHealth;int middle=targets[1].ProbeHealth,last=targets[2].ProbeHealth;
            yield return Press(CampaignAction.Skill);
            Require(targets[0].ProbeHealth==hp-100 && targets[1].ProbeHealth==middle-100 && targets[2].ProbeHealth==last,"beam pierce or cover failed");
            Destroy(wall);PlaceTarget(2,0,3.4f);yield return new WaitUntil(()=>stage.SkillReady);
            yield return Press(CampaignAction.AimUp,CampaignAction.Skill);
            Require(targets[2].ProbeHealth==last-100,"vertical beam missed");
            Debug.Log("SPIRIT INPUT light piercing, solid cover, upward beam");
            yield return new WaitForSeconds(1.35f);
            Require(!stage.SkillReady,"light cooldown ended before 1.5 seconds");
            yield return new WaitForSeconds(.18f);
            Require(stage.SkillReady,"light still cooling after 1.5 seconds");
            yield return new WaitForSeconds(6.1f);
            Require(stage.Motor.GustCharges==3 && stage.Motor.NextGustChargeIn==0,"unequipped wind did not refill to cap");
            Debug.Log("WIND CHARGES PASS three uses, fourth rejected, timed recharge and off-element refill");
            yield return CheckBasics();
        }
    }
}
#endif
