#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using System;
using System.IO;
using System.Linq;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpiritRuins.Campaign
{
    // Uses its own disposable slot. Purchases go through the live shop buttons;
    // the fixture only arranges the wallet, starting screen and hero position.
    [DefaultExecutionOrder(-900)]
    public sealed class CampaignInventoryAudit : MonoBehaviour
    {
        private int step;
        private float until,started;
        private string coinId;
        private CampaignPickup featherPickup,magnetPickup,targetCoin;
        private CampaignStage gliding;
        private int glideSamples;
        private float lastHeight,fastestFall;
        private float magnetStarted;
        private bool sentJump,leftGround;
        private FileStream locked;
        private bool originalShake;

        private static bool Requested => Array.IndexOf(Environment.GetCommandLineArgs(),"-inventoryAudit")>=0;
        #if UNITY_EDITOR
        public static void Run()
        {
            if(!Requested)throw new InvalidOperationException("Pass -inventoryAudit to use the isolated inventory slot.");
            EditorSceneManager.OpenScene("Assets/Scenes/Campaign/"+CampaignStage.Scenes[1]+".unity");
            EditorApplication.EnterPlaymode();
        }
        #endif

        private void Start()
        {
            if (!FindObjectOfType<CampaignStage>())
                UnityEngine.SceneManagement.SceneManager.LoadScene(CampaignStage.Scenes[1]);
        }

        private static void Exit(int status)
        {
#if UNITY_EDITOR
            EditorApplication.Exit(status);
#else
            Application.Quit(status);
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if(!Requested)return;
            CampaignInput.Replay=true;Time.timeScale=1;Time.captureDeltaTime=.02f;
            var go=new GameObject("Inventory and save audit");DontDestroyOnLoad(go);
            var fixture=go.AddComponent<CampaignInventoryAudit>();
            fixture.originalShake=SpiritRuins.Title.TitleSession.ScreenShake;
            try
            {
                var seed=new CampaignRecord{chapter=1,equipped=1,unlocked=1,wallet=19,screen="shop",feather=true,magnet=4};
                var oldWin=new CampaignRecord{chapter=7,equipped=6,unlocked=6};
                oldWin.Flag("boss7");oldWin.Write();
                File.WriteAllText(CampaignRecord.FilePath,JsonUtility.ToJson(oldWin).Replace("\"checkpoint\":2","\"checkpoint\":155"));
                var migratedWin=CampaignRecord.Read();
                Require(migratedWin.ending && !migratedWin.complete && migratedWin.runId==oldWin.runId &&
                    migratedWin.checkpoint==162,"legacy royal victory did not resume at human epilogue");
                seed.Write();seed.wallet=20;seed.Write();
                string path=CampaignRecord.FilePath;
                File.WriteAllText(path,"{");
                Require(CampaignRecord.Read().wallet==19,"truncated primary did not recover prior generation");
                var backup=CampaignRecord.Read();backup.wallet=20;backup.Write();
                File.WriteAllText(path,JsonUtility.ToJson(backup).Replace("\"schemaVersion\":"+CampaignRecord.CurrentSchema,"\"schemaVersion\":19"));
                Require(CampaignRecord.Read().wallet==19,"unknown schema bypassed backup");
                backup.Write();
                Debug.Log("INVENTORY AUDIT SAVE recovered truncated and unknown-schema primary, preserved run ID "+backup.runId);
            }
            catch(Exception error){fixture.Fail(error);}
        }
        private static void Require(bool test,string detail){if(!test)throw new InvalidOperationException(detail);}
        private static Button Product(string name)=>GameObject.Find(name)?.GetComponent<Button>();
        private static void Action(string caption)
        {
            var items=FindObjectsOfType<Button>();
            var item=items.FirstOrDefault(b=>b.GetComponentInChildren<Text>().text.Contains(caption));
            Require(item!=null, "missing visible action "+caption+" among "+string.Join(", ",items.Select(b=>b.name)));
            item.onClick.Invoke();
        }
        private static void VerifyStall(CampaignStage stage)
        {
            var board=stage.status.canvas.GetComponentsInChildren<Image>().Single(image=>image.name=="Aqueduct workshop");
            Require(board.sprite!=null && board.sprite.texture.width>=960,"shop illustration unavailable");
            var wallet=board.transform.Find("Money in purse").GetComponent<Text>();
            var detail=board.transform.Find("Ledger name").GetComponent<Text>();
            var illustration=board.transform.Find("Ledger illustration").GetComponent<Image>();
            var seed=Product("Spring seed");
            var life=Product("Life vessel");
            Require(wallet.text==stage.Record.wallet.ToString(),"wallet display differs from saved price balance");
            var seedArt=Resources.Load<Sprite>("ShopSpringSeed");
            var vesselArt=Resources.Load<Sprite>("ShopLifeVessel");
            Require(seedArt && seedArt!=stage.shopSeed && seed.transform.Find("Merchandise").GetComponent<Image>().sprite==seedArt &&
                seed.transform.Find("Price").GetComponent<Text>().text=="6","seed illustration or price missing");
            Require(vesselArt && vesselArt!=stage.vesselIcon && life.transform.Find("Merchandise").GetComponent<Image>().sprite==vesselArt,
                "vessel illustration missing");
            ExecuteEvents.Execute(seed.gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerEnterHandler);
            Require(EventSystem.current.currentSelectedGameObject==seed.gameObject,"keyboard purchase target differs from the hovered item");
            Require(detail.text=="스프링 씨앗" && illustration.sprite==seedArt && seed.transform.Find("Selected tray").gameObject.activeSelf,"hover did not inspect seed");
            EventSystem.current.SetSelectedGameObject(life.gameObject);
            Require(detail.text=="생명 그릇" && illustration.sprite==vesselArt && life.transform.Find("Price").GetComponent<Text>().text=="8" &&
                !seed.transform.Find("Selected tray").gameObject.activeSelf,"keyboard focus did not inspect life vessel");
            Debug.Log("MERCHANT UI PASS real backdrop, wallet, artwork, two prices, pointer and keyboard selection");
        }
        private void Advance(float delay=.06f){step++;until=Time.unscaledTime+delay;}
        private void Update()
        {
            if(started==0)started=Time.unscaledTime;
            if(until>Time.unscaledTime || CampaignSceneTransition.Busy)return;
            try
            {
                Require(Time.unscaledTime-started<35,"timeout");
                var stage=FindObjectOfType<CampaignStage>();
                if(!stage || stage.Record==null || !stage.Body)return;
                if(stage.SavePending && !stage.SaveFailed && step!=113)return;
                switch(step)
                {
                    case 0:
                        Require(stage.Record.wallet==20 && Product("Life vessel").interactable,"shop restore");
                        VerifyStall(stage);
                        locked=new FileStream(CampaignRecord.FilePath,FileMode.Open,FileAccess.Read,FileShare.None);
                        Product("Life vessel").onClick.Invoke();
                        Require(stage.Record.wallet==20 && !stage.Record.packedVessel,"failed purchase mutated live model");
                        step=100;return;
                    case 100:
                        Require(stage.SaveFailed && stage.Record.wallet==20 && !stage.Record.packedVessel,"failed write was not rolled back");
                        locked.Dispose();locked=null;
                        Require(CampaignRecord.Read().wallet==20 && !CampaignRecord.Read().packedVessel,"failed purchase mutated disk");
                        Action("다시 시도");step=1;break;
                    case 1:
                        var life=Product("Life vessel");Require(!life.interactable && stage.Record.packedVessel && stage.Record.wallet==12,"retry did not purchase once");
                        life.onClick.Invoke();Require(stage.Record.wallet==12,"double callback charged twice");
                        Product("Spring seed").onClick.Invoke();
                        step=101;break;
                    case 101:
                        Require(CampaignRecord.Read().packedSeed && CampaignRecord.Read().wallet==6,"seed purchase not durable");
                        Action("결과로");
                        step=102;break;
                    case 102:
                        Require(CampaignRecord.Read().screen=="result" && stage.Record.wallet==6,"result reopen settled twice");
                        Action("침수 수로");step=2;break;
                    case 2:
                        if(stage.chapter!=2)return;
                        if(!stage.Motor.IsGrounded)return;
                        Require(stage.Record.screen=="" && stage.Record.packedVessel && stage.Record.packedSeed && stage.Record.wallet==6 &&
                            !stage.Record.feather && stage.Record.magnet==0,"carried pouch/temporary item reset");
                        Require(!stage.ProbeVessel && GameObject.Find("Pocket vessel") && GameObject.Find("Pocket seed"),"pouch slots absent or armor used automatically");
                        CampaignInput.Held.Add(CampaignBindings.Get(CampaignAction.UseVessel));
                        CampaignInput.Held.Add(CampaignBindings.Get(CampaignAction.UseSeed));
                        step=120;break;
                    case 120:
                        CampaignInput.Held.Clear();
                        Require(stage.ProbeVessel && stage.Body.velocity.y>8f,"field input did not equip armor and spring-jump");
                        var armor=stage.hero.GetComponentsInChildren<SpriteRenderer>().First(r=>r.name=="Armor");
                        Require(armor.enabled,"equipped armor invisible");
                        until=Time.unscaledTime+.45f;
                        step=121;break;
                    case 121:
                        Require(!GameObject.Find("Pocket vessel") && !GameObject.Find("Pocket seed"),"used supplies still shown");
                        stage.Hurt(stage.Body.position.x-2);stage.Hurt(stage.Body.position.x-2);
                        Require(!stage.ProbeVessel && stage.Body.velocity.x>=0,"defense did not consume/show knockback");
                        stage.RestartCheckpoint();step=3;until=Time.unscaledTime+.10f;break;
                    case 3:
                        Require(!stage.ProbeVessel && GameObject.Find("Pocket vessel") && GameObject.Find("Pocket seed"),"checkpoint did not rewind pouch");
                        Debug.Log("POUCH USE PASS two shop purchases, next chapter, field armor, spring jump, consumed slots, checkpoint rewind");
                        var coin=stage.GetComponentsInChildren<CampaignPickup>().First(p=>p.kind==0);
                        coinId=coin.id;
                        stage.Body.position=coin.transform.position-Vector3.up*.45f;stage.Body.velocity=Vector2.zero;
                        Advance(.16f);break;
                    case 4:
                        Require(CampaignRecord.Read().collected.Count(id=>id==coinId)==1 && stage.Record.earned==1,"world pickup did not commit exactly once");
                        stage.RestartCheckpoint();
                        Require(stage.Record.earned==1 && !stage.GetComponentsInChildren<CampaignPickup>(true).First(p=>p.id==coinId).gameObject.activeSelf,"retry duplicated coin");
                        CampaignInput.Held.Add(KeyCode.Escape);Advance(.02f);break;
                    case 5:
                        CampaignInput.Held.Clear();
                        Action("설정");Action("화면 흔들림");
                        Require(SpiritRuins.Title.TitleSession.ScreenShake!=originalShake,"shake setting did not change");
                        Action("돌아가기");
                        Require(EventSystem.current.currentSelectedGameObject.GetComponentInChildren<Text>().text.Contains("설정"),"pause settings focus not restored");
                        Action("계속");Require(Time.timeScale==1,"pause did not release");
                        featherPickup=stage.GetComponentsInChildren<CampaignPickup>().First(p=>p.kind==5);
                        Approach(stage,featherPickup);
                        Advance(.16f);break;
                    case 6:
                        Require(!featherPickup.gameObject.activeSelf && stage.Items.Contains(featherPickup.id),"field feather not equipped at "+featherPickup.transform.position+"; feet "+stage.Body.position);
                        Require(stage.Motor.IsGrounded && stage.Motor.FeatherReady,"feather not armed on its ledge; feet "+stage.Body.position);
                        gliding=stage;
                        Advance();break;
                    case 7:
                        if(glideSamples==0 || stage.Motor.IsFeatherGliding)return;
                        if(!stage.Motor.IsGrounded && stage.Body.velocity.y>=-3.05f)return;
                        Debug.Log("INVENTORY AUDIT FEATHER "+glideSamples+" physics ticks, maximum descent "+fastestFall+" u/s, expired velocity "+stage.Body.velocity.y+" grounded "+stage.Motor.IsGrounded);
                        Require(glideSamples>=33 && glideSamples<=36 && fastestFall>=2.95f && fastestFall<=3.025f &&
                            !stage.Motor.FeatherReady && !stage.Motor.IsFeatherGliding &&
                            (stage.Motor.IsGrounded || stage.Body.velocity.y< -3.05f),"feather duration, displacement or expiry");
                        CampaignInput.Held.Remove(KeyCode.Space);CampaignInput.Previous.Remove(KeyCode.Space);
                        magnetPickup=stage.GetComponentsInChildren<CampaignPickup>().First(p=>p.kind==6);
                        Vector2 magnet=magnetPickup.transform.position;
                        float approachX=magnet.x-1.6f;
                        PlaceForApproach(stage,new Vector2(approachX,stage.Floor(approachX)+.02f));
                        CampaignInput.AxisValue=1;magnetStarted=Time.unscaledTime;
                        Advance(.02f);break;
                    case 8:
                        if(magnetPickup.gameObject.activeSelf && Time.unscaledTime-magnetStarted<1.3f)return;
                        var obstruction=Physics2D.Linecast(magnetPickup.transform.position,stage.Body.position+Vector2.up*.45f,LayerMask.GetMask("Platform")).collider;
                        Debug.Log("INVENTORY AUDIT MAGNET source "+magnetPickup.transform.position+" feet "+stage.Body.position+" record CP "+stage.Record.checkpoint+
                            " remaining "+stage.Magnet+" obstruction "+(obstruction?obstruction.name:"none")+" item="+stage.Items.Contains(magnetPickup.id));
                        Require(!magnetPickup.gameObject.activeSelf && stage.Magnet>7,"field magnet did not activate");
                        CampaignInput.AxisValue=0;
                        targetCoin=stage.GetComponentsInChildren<CampaignPickup>().First(p=>p.kind==1 && ClearMagnetApproach(stage,p));
                        PlaceForApproach(stage,(Vector2)targetCoin.transform.position+Vector2.left*1.35f-Vector2.up*.78f);
                        Advance(.32f);break;
                    case 9:
                        Require(!targetCoin.gameObject.activeSelf && CampaignRecord.Read().collected.Contains(targetCoin.id),"magnet did not pull silver from outside reach");
                        stage.gameObject.SetActive(false);
                        var interrupted=stage.Record;
                        interrupted.GrantSpirit(2);
                        interrupted.unlocked=interrupted.equipped=2;
                        interrupted.Flag("rescued2");
                        interrupted.Flag("pendingRescue2");
                        interrupted.Write();
                        UnityEngine.SceneManagement.SceneManager.LoadScene(CampaignStage.Scenes[2]);
                        Advance();break;
                    case 10:
                        Require(stage.ConversationKind=="rescue" && stage.ConversationSpeaker=="물 정령","interrupted rescue did not reopen");
                        EventSystem.current.currentSelectedGameObject.GetComponent<Button>().onClick.Invoke();
                        step=110;break;
                    case 110:
                        var readBack=CampaignRecord.Read();
                        Require(!readBack.flags.Contains("pendingRescue2") && readBack.flags.Contains("rescued2"),"reading lost the rescue or left it pending");
                        stage.gameObject.SetActive(false);
                        var greeted=stage.Record;
                        greeted.screen="shop";
                        greeted.Flag("pendingMerchant2");
                        greeted.Write();
                        UnityEngine.SceneManagement.SceneManager.LoadScene(CampaignStage.Scenes[2]);
                        step=11;break;
                    case 11:
                        Require(stage.ConversationKind=="merchant","interrupted merchant did not reopen");
                        EventSystem.current.currentSelectedGameObject.GetComponent<Button>().onClick.Invoke();
                        step=111;break;
                    case 111:
                        Require(CampaignRecord.Read().flags.Contains("greeted2") && !CampaignRecord.Read().flags.Contains("pendingMerchant2") && Product("Spring seed"),"merchant did not hand off to the shop");
                        Debug.Log("STORY RECOVERY PASS loaded pending rescue and merchant; committed both and handed back control");
                        stage.gameObject.SetActive(false);
                        new CampaignRecord{chapter=4,unlocked=3,equipped=3}.Write();
                        UnityEngine.SceneManagement.SceneManager.LoadScene(CampaignStage.Scenes[4]);
                        step=112;break;
                    case 112:
                        if(stage.chapter!=4)return;
                        PlaceForApproach(stage,(Vector2)stage.rescueDevice.transform.position-Vector2.up*.2f);
                        CampaignInput.Previous.Remove(KeyCode.F);
                        CampaignInput.Held.Add(KeyCode.F);
                        step=113;break;
                    case 113:
                        CampaignInput.Held.Remove(KeyCode.F);
                        Require(stage.SavePending && !stage.Record.flags.Contains("rescued4"),"rescue/death fixture missed outstanding save");
                        stage.Hurt();
                        Require(Time.timeScale==0 && !stage.InConversation,"death did not precede the rescue dialogue");
                        step=114;break;
                    case 114:
                        if(stage.Body.position.x>=5 || Time.timeScale==0)return;
                        Require(!stage.InConversation && stage.Record.flags.Contains("looseShrineSpirit4"),"released spirit did not wait at the shrine after respawn");
                        PlaceForApproach(stage,(Vector2)stage.captiveSpirit.bounds.center-Vector2.up*.45f);
                        step=116;break;
                    case 116:
                        if(!stage.InConversation)return;
                        Require(stage.ConversationKind=="rescue" && stage.ConversationSpeaker=="바람 정령" &&
                            stage.Record.flags.Contains("pendingRescue4"),"touch after respawn did not open the rescue dialogue");
                        EventSystem.current.currentSelectedGameObject.GetComponent<Button>().onClick.Invoke();
                        step=115;break;
                    case 115:
                        Require(Time.timeScale==1 && stage.Record.flags.Contains("rescued4") && !CampaignRecord.Read().flags.Contains("pendingRescue4"),
                            "acknowledged post-death rescue did not return control");
                        Debug.Log("STORY RECOVERY PASS released spirit waited through death and spoke on contact");
                        Debug.Log("INVENTORY AUDIT PASS write-failure rollback and retry, duplicate buy, results, carryover, armor, coin retry, pause settings, field feather and magnet");
                        Restore();enabled=false;Exit(0);break;
                }
            }
            catch(Exception error){Fail(error);}
        }
        private void LateUpdate()
        {
            if(CampaignInput.Held.Contains(KeyCode.Escape))CampaignInput.Previous.Add(KeyCode.Escape);
            if(step!=7 || !gliding)return;
            if(!sentJump)
            {
                // Jump left off the real waterway ledge into a lower landing.
                CampaignInput.AxisValue=-1;CampaignInput.Previous.Remove(KeyCode.Space);
                CampaignInput.Held.Add(KeyCode.Space);sentJump=true;return;
            }
            if(gliding.Body.velocity.y>3f)leftGround=true;
            if(!leftGround)return;
            CampaignInput.Previous.Add(KeyCode.Space);
            if(gliding.Body.velocity.y<=3f)CampaignInput.Held.Remove(KeyCode.Space);
        }
        private void FixedUpdate()
        {
            if(step!=7 || !gliding || !gliding.Motor.IsFeatherGliding)return;
            float height=gliding.Body.position.y;
            if(glideSamples>0)fastestFall=Mathf.Max(fastestFall,(lastHeight-height)/Time.fixedDeltaTime);
            lastHeight=height;glideSamples++;
        }
        private static void Approach(CampaignStage stage,CampaignPickup target)
        {
            // Field items stand .8 above the ground. Centering the body on the art
            // would start a short airborne descent and spend the feather immediately.
            PlaceForApproach(stage,(Vector2)target.transform.position-Vector2.up*.79f);
        }
        private static void PlaceForApproach(CampaignStage stage,Vector2 feet)
        {
            stage.Body.transform.position=feet;stage.Body.position=feet;stage.Body.velocity=Vector2.zero;
            Physics2D.SyncTransforms();
        }
        private static bool ClearMagnetApproach(CampaignStage stage,CampaignPickup coin)
        {
            Vector2 end=coin.transform.position,start=end+Vector2.left*1.35f;
            return !Physics2D.Linecast(start,end,LayerMask.GetMask("Platform")).collider && Mathf.Abs(stage.Floor(start.x)-(end.y-.8f))<.45f;
        }
        private void Restore()
        {
            locked?.Dispose();locked=null;
            SpiritRuins.Title.TitleSession.ScreenShake=originalShake;PlayerPrefs.Save();
        }
        private void Fail(Exception error)
        {
            Restore();Debug.LogError("INVENTORY AUDIT FAIL step "+step+" "+error);enabled=false;Exit(4);
        }
    }
}
#endif
