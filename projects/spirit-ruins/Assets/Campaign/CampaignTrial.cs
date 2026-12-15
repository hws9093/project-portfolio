#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using System;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpiritRuins.Campaign
{
    [DefaultExecutionOrder(-900)]
    public sealed partial class CampaignTrial : MonoBehaviour
    {
        private int frames,steps,seen=-1, pulse;
        private CampaignStage replayStage;
        private int lowestBossHp=int.MaxValue;
        private float best,lastX,still;
        private bool resumeCheck, waitingForTitle;
        private int resumePhase, resumeActiveFrames;
        private bool segmented;
        private int capturedBoss=-1;
        private int motionChapter=-1, motionFrame;
        private float nextMotion, nextSluice;
        private int crownRound=-1, crownFrame;
        private float nextCrownFrame;
        private int sluiceFrame;
        private bool auditFraming;
        private static int viewportWidth;
        private static bool specTrial, noPurchase, presentation, chapterCounterPlay;
        private string lastLine;
        private int lineFrames;
        private float dialogueEntered;
        private readonly System.Collections.Generic.HashSet<string> dialogueCaptures=new System.Collections.Generic.HashSet<string>();
        internal static int SoloSpirit {get;private set;}
        private static int soloHits;
        internal static void CheckSoloHit(CampaignStage stage,int element)
        {
            if(SoloSpirit==0)return;
            if(element!=SoloSpirit || stage.ActiveElement!=element || stage.Record.SpiritCount!=1)
            {
                Debug.LogError($"SOLO INVALID HIT chapter={stage.chapter} element={element} expected={SoloSpirit}");
                Finish(4);
            }
            soloHits++;
        }
        private static int diagnosticChapter=-1;
        private readonly System.Collections.Generic.HashSet<string> recordedPoses=new System.Collections.Generic.HashSet<string>();
        private readonly System.Collections.Generic.HashSet<int> recordedViews=new System.Collections.Generic.HashSet<int>();
        private int framedChapter, samples, clippedBody, clippedPlayer, underHud;
        private readonly System.Collections.Generic.Dictionary<Sprite, Bounds> sourceInk = new System.Collections.Generic.Dictionary<Sprite, Bounds>();
        private CampaignEncounter[] rooms;
        private CampaignEnemy altarLaneGuard;
        private CampaignGate retryGate;
        private readonly System.Collections.Generic.HashSet<int> capturedCrown=new System.Collections.Generic.HashSet<int>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-campaignTrial")<0)return;
            CampaignInput.Replay=true;
            Application.runInBackground=true;
            Time.captureDeltaTime=.02f;QualitySettings.vSyncCount=0;
            var go=new GameObject("Playthrough input");
            DontDestroyOnLoad(go);
            var trial=go.AddComponent<CampaignTrial>();
            if(Array.IndexOf(Environment.GetCommandLineArgs(), "-perf1080") >= 0)
                trial.frameAudit = go.AddComponent<CampaignFrameAudit>();
            trial.resumeCheck=Array.IndexOf(Environment.GetCommandLineArgs(),"-campaignResumeTrial")>=0;
            trial.auditFraming=Array.IndexOf(Environment.GetCommandLineArgs(),"-guardianFraming")>=0;
            string[] args=Environment.GetCommandLineArgs();
            chapterCounterPlay=Array.IndexOf(args,"-chapterCounterPlay")>=0;
            proveAreaDamage=Array.IndexOf(args,"-arenaDamageProof")>=0;
            if (Array.IndexOf(args, "-freeCombatAudit") >= 0)
            {
                trialCaptureFolder = "FreeCombat/run-" + Guid.NewGuid().ToString("N");
                Debug.Log("FREE COMBAT captures " + trialCaptureFolder);
            }
            if (Array.IndexOf(args,"-firstEncounterBefore") >= 0) trial.encounterCaptureSet = "before";
            if (Array.IndexOf(args,"-firstEncounterAfter") >= 0) trial.encounterCaptureSet = "after";
            trial.captureHomeward=Array.IndexOf(args,"-polishMotion")>=0;
            trial.fieldProof=Array.IndexOf(args,"-fieldProof")>=0;
            trial.spikeMatrix=Array.IndexOf(args,"-spikeMatrix")>=0;
            trial.deviceMatrix=Array.IndexOf(args,"-trapDevices")>=0;
            trial.checkpointSafety=Array.IndexOf(args,"-checkpointSafety")>=0;
            trial.vesselRoute=Array.IndexOf(args,"-vesselRoute")>=0;
            trial.entryAudit=Array.IndexOf(args,"-entryAudit")>=0;
            specTrial=Array.IndexOf(args,"-specAudit")>=0;
            presentation=Array.IndexOf(args,"-presentationAudit")>=0;
            noPurchase=Array.IndexOf(args,"-noPurchase")>=0;
            var start=Array.Find(args,arg=>arg.StartsWith("-specChapter="));
            if(start!=null && int.TryParse(start.Substring("-specChapter=".Length),out int chapter) && chapter>=0 && chapter<=7)
            {
                diagnosticChapter=chapter;
                var fixture=new CampaignRecord{chapter=chapter,unlocked=Mathf.Max(0,chapter-1),
                    spiritMask=CampaignRecord.EntrySpirits(chapter),equipped=chapter==0?0:CampaignEnemy.WeaknessOf(Mathf.Min(chapter,6))};
                if(chapter==7){fixture.equipped=6;fixture.unlocked=6;}
                trial.sightJumpMovie=Array.IndexOf(args,"-sightJumpMovie")>=0;
                trial.sightRetryMovie=Array.IndexOf(args,"-sightRetryMovie")>=0;
                if(trial.sightJumpMovie || trial.sightRetryMovie)
                {
                    if(chapter!=1)throw new ArgumentException("Quarry capture requires chapter 1");
                    fixture.checkpoint=61;fixture.unlocked=1;
                    fixture.Flag("rescued1");fixture.Flag("firstSkillHint1");
                    fixture.Flag("1.device.66.used");fixture.Flag("clue1");
                }
                if(trial.checkpointSafety)
                {
                    try { CheckPreviousMarkers(chapter); }
                    catch(Exception error){Debug.LogError(error);Finish(4);return;}
                }
                if(proveAreaDamage)
                {
                    if(chapter!=1)throw new ArgumentException("Arena damage proof requires -specChapter=1");
                    var stops=CampaignRecord.Checkpoints[chapter];
                    fixture.checkpoint=stops[stops.Length-1];
                    fixture.unlocked=6;fixture.spiritMask=32;fixture.equipped=6;
                    fixture.Flag("intro1");fixture.Flag("clue1");fixture.Flag("rescued1");
                }
                if((chapter==2 || chapter==4) && Array.IndexOf(args,"-firstDeviceRetry")>=0)
                {
                    fixture.checkpoint=CampaignRecord.Checkpoints[chapter][0];
                    fixture.unlocked=chapter;
                    fixture.Flag("rescued"+chapter);
                    fixture.Flag(chapter+".gate.rescue");
                    fixture.Flag("firstSkillHint"+chapter);
                    fixture.Flag(chapter==2?"2.device.61.used":"4.practiceGust");
                    Debug.Log("FIRST DEVICE RETRY chapter "+chapter+" cp "+fixture.checkpoint);
                }
                if (chapter > 0 && (trial.entryAudit || Array.IndexOf(args,"-audioCueAudit") >= 0 || Array.IndexOf(args,"-guardianMovie") >= 0))
                {
                    var stops = CampaignRecord.Checkpoints[chapter];
                    fixture.checkpoint = stops[stops.Length-1];
                    fixture.unlocked = Mathf.Min(chapter,6);
                    fixture.Flag("rescued"+chapter);
                    fixture.Flag("clue"+chapter);
                    if(Array.IndexOf(args,"-missingMemoryAudit")>=0)fixture.flags.Remove("clue"+chapter);
                    fixture.Flag("intro"+chapter);
                    if (Array.IndexOf(args,"-spiritDialScreenshot") >= 0)
                    {
                        fixture.spiritMask=CampaignRecord.EntrySpirits(chapter);
                        fixture.equipped=chapter<7?CampaignEnemy.WeaknessOf(chapter):6;
                    }
                }
                var option=Array.Find(args,arg=>arg.StartsWith("-soloBoss="));
                if(option!=null)
                {
                    if(chapter==0 || !int.TryParse(option.Substring(10),out int spirit) || spirit<1 || spirit>6)
                        throw new ArgumentException("Solo boss needs a chapter and element 1..6");
                    SoloSpirit=spirit;
                    var checkpoints=CampaignRecord.Checkpoints[chapter];
                    fixture.checkpoint=checkpoints[checkpoints.Length-1];
                    fixture.unlocked=Mathf.Min(6,chapter);
                    fixture.spiritMask=1<<(spirit-1);
                    fixture.equipped=spirit;
                    fixture.Flag("rescued"+chapter);fixture.Flag("clue"+chapter);fixture.Flag("intro"+chapter);
                }
                fixture.Write();trial.loadFixture=true;
            }
            if(Array.IndexOf(args,"-claspAudit")>=0)
            {
                var stops=CampaignRecord.Checkpoints[7];
                var save=new CampaignRecord{chapter=7,checkpoint=stops[stops.Length-1],unlocked=6,equipped=4};
                save.Flag("intro7");save.Flag("crown.unbound");save.Write();
                trial.loadFixture=true;
            }
            viewportWidth=Array.IndexOf(args,"-guardian4x3")>=0?720:Array.IndexOf(args,"-guardian21x9")>=0?1260:960;
        }
        private static void CheckPreviousMarkers(int chapter)
        {
            // Shipped columns paired with the expected arrival location in the new layout.
            int[][] cases={
                new[]{12,12,25,12},new[]{61,61,84,61,99,61,117,118,124,118},
                new[]{18,2,53,53,90,53,121,128,128,128},new[]{55,55,93,71,130,71,136,136},
                new[]{56,56,94,56,120,56,139,146,146,146},new[]{20,2,53,53,91,53,113,53,130,53,136,136},
                new[]{21,2,55,55,99,55,138,145,145,145},new[]{32,2,52,52,85,52,100,100,134,100,155,162,162,162}
            };
            var pairs=cases[chapter];
            string path=CampaignRecord.FilePath;
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            for(int i=0;i<pairs.Length;i+=2)Check(pairs[i],pairs[i+1],false);
            if(chapter==3 || chapter==5)Check(130,136,true);
            if(chapter==3)
            {
                Check(55,55,false,true,false);
                Check(55,55,false,false,true);
                Check(55,71,false,true,true);
            }
            Debug.Log($"CHECKPOINT LEGACY PASS chapter={chapter} oldStops={pairs.Length/2}");

            void Check(int oldColumn,int expected,bool guardCleared,bool vine=false,bool memory=false)
            {
                var old=new CampaignRecord{chapter=chapter,checkpoint=oldColumn,spiritMask=0,vessel=true,wallet=17,revision=42};
                old.collected.Add("old.coin");
                old.itemsAtCheckpoint.Add("old.vessel");
                old.Flag("historical");
                if(chapter>=2){old.Flag("boss1");old.Flag("1.device.66.used");}
                if(guardCleared)old.Flag("guard."+chapter+".127");
                if(vine)old.Flag("3.device.62.used");
                if(memory)old.Flag("clue3");
                System.IO.File.WriteAllText(path,JsonUtility.ToJson(old));
                var read=CampaignRecord.Read();
                if(read.runId!=old.runId || read.chapter!=chapter || read.checkpoint!=expected ||
                    read.revision!=42 || !read.vessel || read.wallet!=17 || !read.collected.Contains("old.coin") ||
                    !read.flags.Contains("historical") || !read.itemsAtCheckpoint.Contains("old.vessel") ||
                    chapter>=2 && (!read.flags.Contains("boss1") || !read.flags.Contains("1.device.66.used")) ||
                    read.flags.Contains("3.device.62.used")!=vine || read.flags.Contains("clue3")!=memory)
                    throw new InvalidOperationException($"Legacy checkpoint {chapter}/{oldColumn} should resume at {expected}, got {read.checkpoint}");
                if(chapter==3 && oldColumn==55 && (!read.TryWrite(out _) || CampaignRecord.Read().checkpoint!=expected))
                    throw new InvalidOperationException("Retired furnace approach lost on second load");
            }
        }

        private static void Finish(int code)
        {
#if UNITY_EDITOR
            EditorApplication.Exit(code);
#else
            Application.Quit(code);
#endif
        }
        private static void Press(KeyCode key){if(!CampaignInput.Previous.Contains(key))CampaignInput.Held.Add(key);}
        private string encounterCaptureSet;
        private CampaignBoss observedBoss;
        private string observedPhase;
        private float observedSince;
        private readonly System.Collections.Generic.HashSet<string> firstEncounterFrames = new System.Collections.Generic.HashSet<string>();

        private void LateUpdate()
        {
            if (encounterCaptureSet == null || !observedBoss || !observedBoss.ShowGuardHud || Time.timeScale == 0) return;
            var stage = observedBoss.stage;
            if (stage.chapter < 7 && observedBoss.CompletedRounds != 0) return;
            string phase = observedBoss.Window ? "3" : observedBoss.Attacking ? "2" : "1";
            // The prompt and animation must have been drawn by the same gameplay frame.
            string key = stage.chapter + "-" + (stage.chapter == 7 ? observedBoss.CompletedRounds + 1 : 1) + "-" + phase;
            if (key != observedPhase)
            {
                observedPhase = key;
                observedSince = Time.time;
            }
            // Let the new animation and target settle after a successful previous counter.
            if (phase == "1" && Time.time - observedSince < .18f) return;
            if (!firstEncounterFrames.Add(key)) return;
            Capture(stage, "FirstEncounter/" + encounterCaptureSet + "/" + key, observation: true);
            Debug.Log("FIRST ENCOUNTER " + key + " text=" + stage.status.text);
        }

        private bool loadFixture;
        private static bool proveAreaDamage, stationaryPlaced;
        private static Vector2 stationaryPosition;
        private static int stationaryShots, stationaryFrames;
        internal static void RecordAreaDeath(CampaignStage stage,int element)
        {
            if (!proveAreaDamage || !stationaryPlaced) return;
            float drift = Mathf.Abs(stage.Body.position.x-stationaryPosition.x);
            bool passed = stage.chapter==1 && element==1 && stationaryShots>0 && drift<.12f;
            Debug.Log($"ARENA STATIONARY {(passed?"PASS":"FAIL")} chapter={stage.chapter} element={element} attackInputs={stationaryShots} drift={drift:F3} death={stage.DyingForAudit}");
            Finish(passed?0:4);
        }
        private CampaignFrameAudit frameAudit;
        private int prologueFrames;
        private int homeFrame;
        private float nextHomeCapture;
        private bool captureHomeward;
        private readonly System.Collections.Generic.HashSet<Sprite> humanWalkFrames = new System.Collections.Generic.HashSet<Sprite>();
        private static string trialCaptureFolder;

        private static void Capture(CampaignStage stage,string label,int width=960,int height=540,bool observation=false)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
            if (!observation)
            {
                if(diagnosticChapter>=0 || noPurchase)return;
                if (viewportWidth != 960)
                {
                    if (!label.StartsWith("GuardianScale/poses/") || !label.EndsWith("_Strike")) return;
                    label = "GuardianScale/attacks-" + viewportWidth + "/" + System.IO.Path.GetFileName(label);
                    width = viewportWidth;
                    height = 540;
                }
                if(presentation)
                {
                    if(label.StartsWith("SpecAudit/"))label=label.Substring("SpecAudit/".Length);
                    if(label.Contains("/"))return;
                    label="StoryCampaign/"+label;
                }
                else if(specTrial && !label.StartsWith("SpecAudit/") && label!="ending" && label!="shop")return;
                if(!presentation && specTrial && !label.StartsWith("SpecAudit/"))label="SpecAudit/"+label;
            }
            if (trialCaptureFolder != null && !label.StartsWith("GuardianSetpiece/",StringComparison.Ordinal) && !label.StartsWith("GuardianCounters/",StringComparison.Ordinal))
                label = trialCaptureFolder + "/" + System.IO.Path.GetFileName(label);
            var camera=stage.follow;
            var rt=RenderTexture.GetTemporary(width,height,24);
            var old=camera.targetTexture;var previous=RenderTexture.active;
            var canvas=stage.status.canvas;
            var mode=canvas.renderMode;var previousCamera=canvas.worldCamera;
            camera.targetTexture=rt;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;var sort=canvas.sortingOrder;canvas.sortingOrder=1000;Canvas.ForceUpdateCanvases();
            camera.Render();RenderTexture.active=rt;
            var tex=new Texture2D(width,height,TextureFormat.RGB24,false);
            tex.ReadPixels(new Rect(0,0,width,height),0,0);tex.Apply();
            var dir=System.IO.Path.GetFullPath("Builds/Playtest");System.IO.Directory.CreateDirectory(dir);
            string output=System.IO.Path.Combine(dir,label+".png");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(output));
            System.IO.File.WriteAllBytes(output,tex.EncodeToPNG());
            Destroy(tex);camera.targetTexture=old;RenderTexture.active=previous;
            canvas.sortingOrder=sort;canvas.renderMode=mode;canvas.worldCamera=previousCamera;RenderTexture.ReleaseTemporary(rt);
        }
        private void CheckCompletedSave(CampaignStage stage)
        {
            if(++resumeActiveFrames>900){Debug.LogError($"RESUME TEST TIMEOUT phase={resumePhase} scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name} stage={stage}");Finish(4);return;}
            if(stage)
            {
                if(!stage.Record.complete || !stage.WalkingHome || stage.chapter!=7 || Time.timeScale!=0)
                {Debug.LogError("RESUME TEST invalid ending");Finish(4);return;}
                if(!waitingForTitle){Debug.Log("RESUME TEST completed ending reopened");Press(KeyCode.Return);waitingForTitle=true;}
                return;
            }
            var selected=EventSystem.current?EventSystem.current.currentSelectedGameObject:null;
            if(!selected || frames%5!=0)return;
            if(waitingForTitle)
            {
                Debug.Log("RESUME TEST PASS returned to title");
                Finish(0);
                return;
            }
            if(resumePhase==0)
            {
                if(!CampaignRecord.Read().complete){Debug.LogError("RESUME TEST missing completed replay save");Finish(4);return;}
                GameObject.Find("NewGame button").GetComponent<Button>().onClick.Invoke();
                resumePhase=1;
            }
            else if(resumePhase==1 && GameObject.Find("Confirm new campaign"))
            {
                if(selected.name!="취소"){Debug.LogError("RESUME TEST cancel was not default");Finish(4);return;}
                selected.GetComponent<Button>().onClick.Invoke();
                resumePhase=2;
            }
            else if(resumePhase==2)
            {
                var resume=GameObject.Find("Continue button").GetComponent<Button>();
                if(!resume.interactable){Debug.LogError("RESUME TEST continue disabled");Finish(4);return;}
                ExecuteEvents.Execute(resume.gameObject,new BaseEventData(EventSystem.current),ExecuteEvents.submitHandler);
                Debug.Log("RESUME TEST selected Continue for "+CampaignStage.ResumeScene);
                resumePhase=3;
            }
        }

        private string pendingProduct;
        private int purchaseBalance;
        private bool purchaseConfirmed;

        private void ClickShopProduct(CampaignStage stage)
        {
            Canvas.ForceUpdateCanvases();
            foreach(var button in stage.status.canvas.GetComponentsInChildren<Button>())
            {
                if(!button.interactable || (button.name!="Spring seed" && button.name!="Life vessel"))continue;
                var rect=(RectTransform)button.transform;
                var pointer=new PointerEventData(EventSystem.current);
                pointer.position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center));
                var hits=new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer,hits);
                if(hits.Count==0 || hits[0].gameObject.GetComponentInParent<Button>()!=button)continue;
                purchaseBalance = stage.Record.wallet;
                pendingProduct = button.name;
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,pointer,ExecuteEvents.pointerClickHandler);

                return;
            }
            Debug.Log("PLAYTHROUGH SHOP no affordable unequipped product or pointer target");
        }

#if UNITY_EDITOR
        private Bounds OpaqueWorldBounds(SpriteRenderer renderer)
        {
            Sprite sprite = renderer.sprite;
            if (!sourceInk.TryGetValue(sprite, out var local))
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    if (!texture.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite))))
                        throw new InvalidOperationException("Unreadable guardian source " + sprite.name);
                    Color32[] pixels = texture.GetPixels32();
                    int left = texture.width, right = 0, bottom = texture.height, top = 0;
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        if (pixels[i].a == 0) continue;
                        int x = i % texture.width, y = i / texture.width;
                        left = Mathf.Min(left, x); right = Mathf.Max(right, x + 1);
                        bottom = Mathf.Min(bottom, y); top = Mathf.Max(top, y + 1);
                    }
                    var center = (new Vector2(left + right, bottom + top) * .5f - sprite.pivot) / sprite.pixelsPerUnit;
                    var size = new Vector2(right - left, top - bottom) / sprite.pixelsPerUnit;
                    sourceInk[sprite] = local = new Bounds(center, size);
                }
                finally { Destroy(texture); }
            }
            Vector3 pivot = local.center;
            if (renderer.flipX) pivot.x = -pivot.x;
            return new Bounds(renderer.transform.TransformPoint(pivot), renderer.transform.TransformVector(local.size));
        }

#endif
        private void RecordGuardian(CampaignStage stage, CampaignBoss boss)
        {
            var camera = stage.follow;
            if (framedChapter != stage.chapter)
            {
                ReportFraming();
                framedChapter = stage.chapter;
                samples = clippedBody = clippedPlayer = underHud = 0;
            }
#if UNITY_EDITOR
            var bounds = OpaqueWorldBounds(boss.Actor.BodyRenderer);
#else
            var bounds = boss.Actor.VisualBounds;
#endif
            Vector2 low = camera.WorldToViewportPoint(bounds.min);
            Vector2 high = camera.WorldToViewportPoint(bounds.max);
            Vector2 playerFeet = camera.WorldToViewportPoint(stage.hero.transform.position);
            Vector2 playerHead = camera.WorldToViewportPoint(stage.hero.transform.position + Vector3.up);
            samples++;
            if (low.x < 0 || high.x > 1 || low.y < 0 || high.y > 1) clippedBody++;
            if (high.y > .89f) underHud++;
            if (playerFeet.x < .02f || playerFeet.x > .98f || playerFeet.y < 0 || playerHead.y > .89f) clippedPlayer++;
            string pose = boss.Actor.BodyRenderer.sprite.name;
            string key = stage.chapter + "-" + pose;
            if (recordedPoses.Add(key))
            {
                Debug.Log($"GUARDIAN VIEW {key} height={high.y-low.y:F3} rect=({low.x:F3},{low.y:F3},{high.x:F3},{high.y:F3})");
                Capture(stage, "GuardianScale/poses/" + key);
            }
            if (viewportWidth != 960 || !boss.Window || !recordedViews.Add(stage.chapter)) return;
            var position = camera.transform.position;
            float aspect = camera.aspect;
            float cameraHeight = camera.orthographicSize;
            var backdropScale = stage.distantRuins.transform.localScale;
            try
            {
                foreach (int width in new[] {720, 1260})
                {
                    camera.aspect = width / 540f;
                    stage.FramePlayerAndGuardian(true);
                    Capture(stage, "GuardianScale/aspects/" + stage.chapter + "-" + width, width, 540);
                }
            }
            finally
            {
                camera.aspect = aspect;
                camera.orthographicSize = cameraHeight;
                camera.transform.position = position;
                stage.distantRuins.transform.localScale = backdropScale;
            }
        }

        private void ReportFraming()
        {
            if (samples > 0)
                Debug.Log($"GUARDIAN FRAMING {framedChapter} samples={samples} bodyOffscreen={clippedBody} bodyInHud={underHud} playerClipped={clippedPlayer}");
        }

        private bool entryAudit;
        private int entryPhase;
        private bool sawShutter;
        private bool InspectArenaDoor(CampaignStage stage)
        {
            var boss=stage.GetComponentInChildren<CampaignBoss>();
            if(!boss || !boss.entrance){Debug.LogError("ENTRY missing arena door");Finish(4);return true;}
            var door=boss.entrance;
            var checkpoints=stage.checkpoints;
            int last=checkpoints[checkpoints.Length-1];
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-missingMemoryAudit")>=0)
            {
                if(Time.timeScale<=0)return false;
                float x=stage.Body.position.x;
                if(entryPhase==8 && x<door.transform.position.x-15)
                {
                    bool valid=!boss.Fighting && !door.Sealed && stage.Record.checkpoint==last &&
                        !stage.Record.flags.Contains("clue"+stage.chapter);
                    Debug.Log($"MISSING MEMORY {(valid?"PASS":"FAIL")} chapter={stage.chapter} returnX={x:F2} checkpoint={stage.Record.checkpoint}");
                    Finish(valid?0:4);return true;
                }
                if(x<door.transform.position.x+1.30f){CampaignInput.AxisValue=1;return true;}
                if(door.Sealed || boss.Fighting){Debug.LogError("MISSING MEMORY sealed passage");Finish(4);return true;}
                Press(KeyCode.F);entryPhase=8;return true;
            }
            string capture="ArenaRevision/door-"+stage.chapter;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-escapeAudit")>=0)
                capture="GuardianSetpiece/retreat-"+stage.chapter;
            if(entryPhase==0 && Time.timeScale>0 && stage.Motor.IsGrounded)
            {
                if(stage.Record.checkpoint!=last || door.Sealed)
                {Debug.LogError("ENTRY unsafe initial checkpoint");Finish(4);return true;}
                Capture(stage,capture+"-approach",observation:true);
                entryPhase=1;
            }
            if(entryPhase==1 && !sawShutter && door.Progress>.38f && door.Progress<.94f)
            {
                sawShutter=true;
                Capture(stage,capture+"-closing",observation:true);
            }
            if((entryPhase==1 || entryPhase==3) && boss.Fighting)
            {
                var gatePoint=(Vector2)door.transform.position+Vector2.up*.5f;
                if(!sawShutter || (door.openAir ? door.barrier!=null :
                    !door.Sealed || !door.barrier.OverlapPoint(gatePoint)) ||
                   stage.Body.position.x<=gatePoint.x+.75f)
                {Debug.LogError($"ENTRY failed seal chapter={stage.chapter} player={stage.Body.position}");Finish(4);return true;}
                if(entryPhase==3)
                {
                    Debug.Log($"ENTRY PASS chapter={stage.chapter} cp={last} gate={gatePoint} entered={stage.Body.position} retry=True");
                    if(Array.IndexOf(Environment.GetCommandLineArgs(),"-escapeAudit")>=0){entryPhase=4;return false;}
                    Finish(0);return true;
                }
                Capture(stage,capture+"-sealed",observation:true);
                stage.Hurt();
                if(Time.timeScale!=0){Debug.LogError("ENTRY test hit failed to trigger death");Finish(4);return true;}
                entryPhase=2;
            }
            if(entryPhase==2 && !door.Sealed && Mathf.Abs(stage.Body.position.x-last-.5f)<.2f)
            {
                if(stage.Record.checkpoint!=last || boss.Fighting || door.Sealed)
                {Debug.LogError("ENTRY unsafe respawn");Finish(4);return true;}
                Debug.Log($"ENTRY respawn chapter={stage.chapter} player={stage.Body.position} gateOpen=True");
                entryPhase=3;
            }
            if(entryPhase>=4)return InspectRetreat(stage,boss);
            return false;
        }

        private bool InspectRetreat(CampaignStage stage,CampaignBoss boss)
        {
            var door=boss.entrance;
            if(entryPhase==4)
            {
                if(!boss.Fighting || boss.CurrentHealth==boss.MaxHealth)return false;
                Debug.Log($"RETREAT wounded chapter={stage.chapter} hp={boss.CurrentHealth}/{boss.MaxHealth}");
                entryPhase=5;
            }
            if(Time.timeScale<=0){Debug.LogError("RETREAT unexpected death");Finish(4);return true;}
            float x=stage.Body.position.x;
            if(entryPhase==5 && boss.Fighting)
            {
                float latch=door.transform.position.x+1.65f;
                if(frames%250==0)Debug.Log($"RETREAT approach x={x:F2} y={stage.Body.position.y:F2} latch={door.releaseHandle?.transform.position} sealed={door.Sealed} ground={stage.Motor.IsGrounded}");
                if(door.Sealed && Mathf.Abs(x-latch)<.58f && stage.Motor.IsGrounded)Press(KeyCode.F);
                CampaignInput.AxisValue=door.Sealed && x<latch-.4f?1:-1;
                return true;
            }
            if(entryPhase==5)
            {
                if(door.Sealed || x>=door.transform.position.x-.75f || boss.CurrentHealth!=boss.MaxHealth ||
                   boss.GetComponentsInChildren<CampaignHazard>().Length>0)
                {Debug.LogError("RETREAT inconsistent outside reset");Finish(4);return true;}
                Debug.Log($"RETREAT outside chapter={stage.chapter} x={x:F2} hp={boss.CurrentHealth} openAir={door.openAir}");
                entryPhase=6;
            }
            // Resume the normal traversal inputs so the player jumps back up the approach steps.
            if(!boss.Fighting)return false;
            if(door.Sealed==door.openAir || boss.CurrentHealth!=boss.MaxHealth)
            {Debug.LogError("RETREAT failed re-entry");Finish(4);return true;}
            Debug.Log($"RETREAT PASS chapter={stage.chapter} openAir={door.openAir} resealed={door.Sealed} hp={boss.CurrentHealth}");
            Finish(0);return true;
        }

        private bool fieldProof;
        private int spikePhase,spikeCheckpoint;
        private float spikeDeadline;
        private static CampaignSpikes observedSpikeContact;
        internal static void ObserveSpikeContact(CampaignSpikes source) => observedSpikeContact=source;
        private CampaignSpikes testedSpike;

        private bool ProbeIronSpike(CampaignStage stage)
        {
            if(!stage.Body || stage.InConversation || stage.ShowingBridgeIntro)return false;
            if(spikePhase==0)
            {
                if(Time.timeScale==0 || stage.SavePending)return false;
                var traps=stage.GetComponentsInChildren<CampaignSpikes>();
                foreach(var trap in traps)
                    if(!testedSpike || trap.transform.position.x>testedSpike.transform.position.x)testedSpike=trap;
                if(!testedSpike){Debug.LogError("SPIKE PROBE no field spikes");Finish(4);return true;}
                // Only the approach is arranged. Gravity, spike contact, death and save restoration run normally.
                stage.Body.position=(Vector2)testedSpike.transform.position+Vector2.up*1.1f;
                stage.Body.velocity=Vector2.down;
                stage.Motor.ResetAtCheckpoint();
                stage.FramePlayerAndGuardian(true);
                Physics2D.SyncTransforms();
                spikeCheckpoint=stage.Record.checkpoint;
                spikeDeadline=Time.realtimeSinceStartup+12f;
                spikePhase=1;
                return true;
            }
            if(Time.realtimeSinceStartup>spikeDeadline){Debug.LogError($"SPIKE PROBE timeout phase={spikePhase} timeScale={Time.timeScale} at={stage.Body.position} contact={observedSpikeContact==testedSpike}");Finish(4);return true;}
            if(spikePhase==1 && stage.Body.position.y-testedSpike.transform.position.y<.85f && Time.timeScale>0)
            {
                Capture(stage,"FieldRevision/spike-"+stage.chapter,observation:true);
                spikePhase=2;
            }
            var fade=stage.status.canvas.transform.Find("Checkpoint transition");
            if(spikePhase==2 && observedSpikeContact==testedSpike && fade && fade.gameObject.activeSelf && Time.timeScale==0)
            {
                Debug.Log($"SPIKE PROBE contact chapter={stage.chapter} at={stage.Body.position}");
                spikePhase=3;
            }
            if(spikePhase==3 && Time.timeScale>0 && !fade.gameObject.activeSelf)
            {
                if(Mathf.Abs(stage.Body.position.x-spikeCheckpoint-.5f)>.15f || stage.Record.checkpoint!=spikeCheckpoint)
                {Debug.LogError("SPIKE PROBE unexpected return "+stage.Body.position);Finish(4);return true;}
                Debug.Log($"SPIKE PROBE PASS chapter={stage.chapter} spike={testedSpike.transform.position} checkpoint={spikeCheckpoint} return={stage.Body.position}");
                Finish(0);
            }
            return true;
        }

        private void Update()
        {
            var copy=CampaignInput.Previous;CampaignInput.Previous=CampaignInput.Held;CampaignInput.Held=copy;copy.Clear();CampaignInput.AxisValue=0;
            if(++frames>250000){Debug.LogError("PLAYTHROUGH TIMEOUT");Finish(2);return;}
            if (CampaignSceneTransition.Busy) return;
            var s=FindObjectOfType<CampaignStage>();
            if(resumeCheck){CheckCompletedSave(s);return;}
            if (pendingProduct != null)
            {
                if (s && s.SavePending) return;
                bool vessel = pendingProduct == "Life vessel";
                int expected = purchaseBalance - (vessel ? 8 : 6);
                if (!s || s.Record.wallet != expected || !(vessel ? s.Record.packedVessel : s.Record.packedSeed))
                {
                    Debug.LogError("PLAYTHROUGH SHOP purchase did not commit: " + pendingProduct);
                    Finish(4);
                    return;
                }
                purchaseConfirmed = true;
                Debug.Log("PLAYTHROUGH SHOP committed " + pendingProduct + " wallet " + purchaseBalance + " -> " + expected);
                pendingProduct = null;
            }
            if(!s)
            {
                if(CampaignMovieCapture.HoldingTitle())return;
                var selection=EventSystem.current?EventSystem.current.currentSelectedGameObject:null;
                if(selection && frames%5==0)
                {
                    var confirm=GameObject.Find("Confirm new campaign");
                    var button=loadFixture?GameObject.Find("Continue button"):(confirm?confirm:GameObject.Find("NewGame button"));
                    if(button && button.GetComponent<Button>() && button.GetComponent<Button>().interactable)
                        ExecuteEvents.Execute(button,new BaseEventData(EventSystem.current),ExecuteEvents.submitHandler);
                }
                return;
            }
            if(sightJumpMovie || sightRetryMovie){PlayQuarryTake(s);return;}
            if (ProbeClimaxStillness(s)) return;
            if(proveAreaDamage && s.Body && Time.timeScale>0)
            {
                var guardian=s.GetComponentInChildren<CampaignBoss>();
                if(!guardian || !guardian.Actor)return;
                if(!stationaryPlaced)
                {
                    stationaryPosition=(Vector2)guardian.transform.position+new Vector2(-2.64f,.04f);
                    s.Body.position=stationaryPosition;
                    s.Body.velocity=Vector2.zero;
                    s.Motor.ResetAtCheckpoint();
                    Physics2D.SyncTransforms();
                    stationaryPlaced=true;
                }
                // Place once, then leave physics, input and the actual death path running.
                // Only the light attack is pressed; no invulnerability, movement or damage injection.
                if (frames%10==0){Press(KeyCode.X);stationaryShots++;}
                stationaryFrames++;
                if(stationaryFrames%20==0 && stationaryFrames<=200)
                    Debug.Log($"ARENA STATIONARY observe frame={stationaryFrames} t={Time.time:F2} pos={s.Body.position} boss={guardian.Fighting}");
                if(stationaryFrames>550){Debug.LogError($"ARENA STATIONARY FAIL: no area death at {s.Body.position}");Finish(4);}
                return;
            }
            if(checkpointSafety && ProbeCheckpointSafety(s))return;
            if(vesselRoute && ProbeVesselRoute(s))return;
            if(deviceMatrix && ProbeTrapDevices(s))return;
            if(spikeMatrix && ProbeSpikeMatrix(s))return;
            if(!spikeMatrix && fieldProof && ProbeIronSpike(s))return;
            if(entryAudit && InspectArenaDoor(s))return;
            if(presentation && s.chapter==7 && s.Record.ending)
            {
                if(!dialogueCaptures.Contains("keeper-freed"))
                {
                    var guardian=s.GetComponentInChildren<CampaignBoss>();
                    if(guardian && guardian.KeeperFreed)
                    {
                        dialogueCaptures.Add("keeper-freed");
                        Capture(s,"keeper-freed");
                    }
                }
                if(s.CrossingWithSibling && s.Body.position.x>s.length-4 && dialogueCaptures.Add("bridge-crossing"))
                    Capture(s,"bridge-crossing");
            }
            if (freeCombatAudit && !AuditFreeCombat(s)) { Finish(4); return; }
            if(diagnosticChapter>=0 && (s.chapter>diagnosticChapter || s.Record.screen=="result" || s.Record.complete))
            {
                if (frameAudit) frameAudit.ReportRun();
                if (frameAudit && !frameAudit.Complete)
                {
                    Debug.LogError("FRAME AUDIT insufficient samples or frame budget exceeded");
                    Finish(4);
                    return;
                }
                if (!CampaignMovieCapture.EndingHeld()) return;
                if(SoloSpirit>0)
                {
                    if(soloHits==0 || !s.Record.flags.Contains("boss"+diagnosticChapter))
                    {Debug.LogError("SOLO missing victory or hits");Finish(4);return;}
                    Debug.Log($"SOLO PASS boss={diagnosticChapter} spirit={SoloSpirit} hits={soloHits} frames={frames}");
                }
                Debug.Log("CHAPTER ROUTE PASS "+diagnosticChapter+" frames="+frames);Finish(0);return;
            }
            if(s.Record.complete)
            {
                if(!CampaignMovieCapture.EndingHeld())return;
                var human=s.hero.transform.Find("Human");
                if((presentation && !noPurchase && !purchaseConfirmed) || !s.WalkingHome || !human || human.GetComponent<SpriteRenderer>().sprite!=s.humanForm ||
                   !s.homecomingSky || s.distantRuins.sprite!=s.homecomingSky || !dialogueCaptures.Contains("homeward") || humanWalkFrames.Count<2)
                {Debug.LogError("PLAYTHROUGH FAILED: reunion opened before playable human return");Finish(4);return;}
                Debug.Log("ENDING WALK distinct moving poses " + humanWalkFrames.Count);
                ReportFraming();Capture(s,"ending");Debug.Log((segmented?"SEGMENTED ENDING ":"PLAYTHROUGH ENDING COMPLETE ")+frames);Finish(segmented?3:0);return;
            }
            if(s!=replayStage)
            {
                replayStage=s;
                seen=s.chapter;rooms=s.GetComponentsInChildren<CampaignEncounter>();
                altarLaneGuard=seen==7?Array.Find(s.GetComponentsInChildren<CampaignEnemy>(),e=>e.mapColumn==144):null;
                steps=0;best=0;lowestBossHp=int.MaxValue;
                if(auditFraming)s.follow.aspect=viewportWidth/540f;
                Debug.Log("PLAYTHROUGH CHAPTER "+seen);
            }
            if(Time.timeScale==0)
            {
                if(s.DyingForAudit && lowestBossHp<int.MaxValue)
                {
                    // A fresh boss attempt starts with a fresh health bar.
                    lowestBossHp=int.MaxValue;
                    steps=0;
                }
                if(specTrial && s.ShowingBridgeIntro && ++prologueFrames<215)
                {
                    if(prologueFrames==45 || prologueFrames==185)Capture(s,"SpecAudit/prologue-"+prologueFrames);
                    return;
                }
                if(s.InConversation)
                {
                    if(chapterCounterPlay && s.ConversationKind=="guardianVow")
                    {
                        string page=seen+"-vow-"+s.ConversationPage;
                        if(lastLine!=page){lastLine=page;dialogueEntered=Time.unscaledTime;}
                        if(Time.unscaledTime-dialogueEntered<2.6f)return;
                        Press(KeyCode.Return);
                        return;
                    }
                    if(s.ConversationKind=="clue" && !s.Motor.IsGrounded)
                    {Debug.LogError("PLAYTHROUGH FAILED: airborne memory in chapter "+s.chapter);Finish(4);return;}
                    if(presentation)
                    {
                        string line=s.chapter+"-"+s.ConversationKind+"-"+s.ConversationSpeaker;
                        if(s.ShowingBridgeIntro)line+="-"+(s.ConversationPage+1);
                        if(line!=lastLine)
                        {
                            lastLine=line;
                            lineFrames=0;
                            dialogueEntered=Time.unscaledTime;
                            Debug.Log("STORY SPEAKER "+line);
                        }
                        if(++lineFrames<48 || (s.ShowingBridgeIntro && Time.unscaledTime-dialogueEntered<.88f))return;
                        if(dialogueCaptures.Add(line))Capture(s,"dialogue-"+line);
                    }
                    Press(KeyCode.Return);
                    return;
                }
                lastLine=null;
                if(presentation && s.Record.screen=="result" && dialogueCaptures.Add("result"+s.chapter))
                    Capture(s,"result-"+s.chapter);
                if(!noPurchase && s.Record.screen=="result" && (presentation || s.chapter==1))Press(KeyCode.S);
                else if(s.Record.screen=="shop" && pulse==0 && CampaignInput.Previous.Contains(KeyCode.Return))return;
                else if(s.Record.screen=="shop" && pulse++==0)
                {
                    Capture(s,"shop");
                    var selected=EventSystem.current.currentSelectedGameObject;
                    if (selected && selected.name=="Life vessel" && selected.GetComponent<Button>().interactable)
                    {
                        purchaseBalance=s.Record.wallet;
                        pendingProduct=selected.name;
                        Press(KeyCode.Return);
                    }
                    else ClickShopProduct(s);
                }
                else if (s.Record.screen=="shop")
                {
                    var onward=GameObject.Find("Travel onward");
                    if(onward && !s.SavePending)
                    {
                        EventSystem.current.SetSelectedGameObject(onward);
                        Press(KeyCode.Return);
                    }
                }
                else Press(KeyCode.Return);
                return;
            }
            var p=s.Body.position;var v=s.Body.velocity;
            if(s.Record.ending)
            {
                if (s.WalkingHome)
                {
                    var human = s.hero.transform.Find("Human").GetComponent<SpriteRenderer>();
                    if (human.sprite && human.sprite != s.humanForm) humanWalkFrames.Add(human.sprite);
                    if (captureHomeward && homeFrame<32 && Time.time>=nextHomeCapture)
                    {
                        Capture(s,"walk-frame-"+homeFrame.ToString("D2"),768,432);
                        nextHomeCapture=Time.time+.08f;
                        homeFrame++;
                    }
                }
                if(s.WalkingHome && p.x>s.length-12 && dialogueCaptures.Add("homeward") && presentation)Capture(s,"homeward");
                CampaignInput.AxisValue=p.x<s.length-1 ? 1 : 0;
                return;
            }
            if(seen==2 && (p.x>7 || sluiceFrame>0) && sluiceFrame<42 && Time.time>=nextSluice)
            {
                Capture(s,"Encounters/frames/sluice-"+sluiceFrame.ToString("D2"),640,360);
                sluiceFrame++;nextSluice=Time.time+.12f;
            }
            if(best<6 && p.x>=6)Capture(s,"chapter-"+seen);
            if(p.x>best+.4f){steps=0;best=p.x;}else steps++;
            var boss=s.GetComponentInChildren<CampaignBoss>();
            if(boss && boss.Fighting && boss.CurrentHealth<lowestBossHp)
            {
                lowestBossHp=boss.CurrentHealth;
                steps=0;
            }
            if(steps%500==499)Debug.Log("PLAYTHROUGH LOCATION "+seen+" "+p+" best="+best+" status="+s.status.text+" ground="+s.Motor.IsGrounded);
            if(steps>(specTrial?4200:16000))
            {
                Debug.LogError("PLAYTHROUGH BLOCKED "+seen+" "+p+" best="+best+" flags="+string.Join(",",s.Record.flags));
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"-diagnoseChapters")>=0 && seen<7)
                {
                    segmented=true;var next=new CampaignRecord{chapter=seen+1,unlocked=Mathf.Min(seen,6),
                        spiritMask=CampaignRecord.EntrySpirits(seen+1),equipped=CampaignEnemy.WeaknessOf(Mathf.Min(seen+1,6))};
                    next.Write();UnityEngine.SceneManagement.SceneManager.LoadScene(CampaignStage.Scenes[next.chapter]);return;
                }
                Finish(3);return;
            }
            int dir=1;
            bool jump=false;
            if (encounterCaptureSet != null) observedBoss = boss;
            bool fight=boss && !boss.Defeated && (boss.Fighting || p.x>boss.transform.position.x-6.7f);
            if(auditFraming && boss && boss.Fighting && boss.Actor && boss.Actor.BodyRenderer.sprite)
                RecordGuardian(s,boss);
            if(auditFraming && viewportWidth==960 && seen==7 && boss && boss.Fighting)
            {
                if(boss.CompletedRounds>crownRound){crownRound=boss.CompletedRounds;crownFrame=0;nextCrownFrame=Time.time;}
                if(boss.CompletedRounds==crownRound && crownFrame<21 && Time.time>=nextCrownFrame)
                {
                    Capture(s,$"GuardianScale/crown/{crownRound+1}-{crownFrame:D2}",640,360);
                    crownFrame++;nextCrownFrame=Time.time+.14f;
                }
            }
            if(fight && boss.Fighting && (seen==3 || seen==7))
            {
                if(motionChapter!=seen){motionChapter=seen;motionFrame=0;nextMotion=Time.time;}
                if(motionFrame<32 && Time.time>=nextMotion)
                {
                    Capture(s,"Encounters/frames/"+seen+"-"+motionFrame.ToString("D2"),640,360);
                    motionFrame++;nextMotion=Time.time+.12f;
                }
            }
            if(fight && boss.Window && capturedBoss!=seen){Capture(s,"boss-"+seen);capturedBoss=seen;}
            if(fight && seen==7 && boss.Window && capturedCrown.Add(boss.AttackElement))
                Capture(s,"crown-element-"+boss.AttackElement);
            if(fight)
            {
                int counter=CampaignEnemy.WeaknessOf(boss.AttackElement);
                if((seen==3 || seen==4) && SoloSpirit==0 && s.Record.HasSpirit(counter) && s.ActiveElement!=counter && s.Motor.IsGrounded)
                    Press(KeyCode.E);
                Vector2 target=boss.Actor.LowerBody;
                Vector2 chest=boss.Actor.Heart;
                float swingHeight=p.y+.55f;
                if(Mathf.Abs(chest.y-swingHeight)<Mathf.Abs(target.y-swingHeight))target=chest;
                int faceTarget=target.x<p.x?-1:1;
                float aim=target.x-.55f*faceTarget;
                bool dodge=!boss.Window;
                if(dodge && boss.Fighting)
                    aim=boss.ClimaxActive?boss.ClimaxRefugeX(p.x):boss.RefugeX(p.x);
                if(lureCrownRay && seen==7 && boss.IsAimingRay)aim=boss.transform.position.x;
                float error=aim-p.x-v.x*.10f;
                dir=Mathf.Abs(error)<.10f?0:error>0?1:-1;
                if(!dodge)
                {
                    if(dir==0 && s.FacingDirection!=faceTarget)dir=faceTarget;
                    Press(KeyCode.X);
                    if(SoloSpirit==0 && Mathf.Abs(target.x-p.x)<1.3f)Press(KeyCode.Z);
                }
                bool jumpToRefuge=boss.ClimaxActive?boss.ClimaxJump:boss.AttackElement<=3 && !boss.TakeLowRefuge;
                jump=dodge?jumpToRefuge && p.y<boss.transform.position.y+1.45f :
                    s.ActiveElement==4 || target.y>p.y+1.15f;
            }
            else
            {
                int mask=LayerMask.GetMask("Platform");
                float runup=Mathf.Abs(v.x)>5?1f:.65f;
                var ahead=Physics2D.Raycast(p+new Vector2(runup,1.5f),Vector2.down,3.0f,mask);
                var wall=Physics2D.Raycast(p+Vector2.up*.38f,Vector2.right,1.1f,mask);
                jump=!ahead.collider || ahead.point.y>p.y+.22f || wall.collider;
                foreach(var enemy in s.GetComponentsInChildren<CampaignEnemy>())
                {
                    if(!enemy.GetComponent<Collider2D>().enabled || Physics2D.Linecast(p+Vector2.up*.2f,enemy.transform.position,LayerMask.GetMask("Platform")).collider)continue;
                    var d=(Vector2)enemy.transform.position-p;
                    if(d.x>-.25f && d.x<2.6f && d.y>-.6f && d.y<2.4f)jump=true;
                }
                if(seen==0 && p.x>27.8f && p.x<31 && p.y<3.1f)
                {dir=p.x<29.4f?1:0;jump=true;}
                if(seen==0 && p.x>=29.3f && p.x<31 && p.y>=3.1f)dir=1;
                if(seen==4 && p.x>55 || seen==7)
                {
                    if(!s.Motor.IsGrounded && v.y<6)Press(KeyCode.X);
                }
                if(s.Motor.IsGrounded && steps>85 && Mathf.Abs(v.x)<.4f)jump=true;
                if(s.ActiveElement!=0)Press(KeyCode.X);
            }
            if(!fight && s.Motor.IsGrounded && seen!=0 && steps>1200)jump=TrialNavigator.Jump(s,s.GetComponentsInChildren<CampaignEnemy>());
            if(!fight && seen>0)
            {
                CampaignEnemy target=null;
                foreach(var enemy in s.GetComponentsInChildren<CampaignEnemy>())
                {
                    if(!enemy.GetComponent<Collider2D>().enabled || Physics2D.Linecast(p+Vector2.up*.2f,enemy.transform.position,LayerMask.GetMask("Platform")).collider)continue;
                    var d=(Vector2)enemy.transform.position-p;
                    if(d.x<-.6f || d.x>3.5f || Mathf.Abs(d.y)>3.7f)continue;
                    if(!target || enemy.transform.position.x<target.transform.position.x)target=enemy;
                }
                if(target)
                {
                    float dx=target.transform.position.x-p.x;
                    float aim=dx-v.x*.16f;
                    dir=Mathf.Abs(aim)<.15f?0:(aim>0?1:-1);
                    jump=true;
                    if(!s.Motor.IsGrounded && p.y<target.transform.position.y+.36f && dx>.6f && dx<1.2f && v.y<2)dir=-1;
                }
                if(seen==1 && p.x>89 && p.x<94 && s.Motor.IsGrounded)jump=p.x>92.8f;
            }
            if(seen==0 && p.x<18)
            {
                jump=(p.x>=6.5f && p.x<8.1f) || p.x>=14.15f;
                if(p.x>=11.5f && p.x<14.15f && !s.Motor.IsGrounded)dir=0;
            }
            if(seen==0 && p.x>27 && p.x<31 && p.y<2.0f)jump=true;
            if(seen>0 && p.x>best-2 && steps%10==0 && steps>250)Debug.Log("TRACE "+p+" v="+v+" jump="+jump);
            if(!fight)
            {
                Press(KeyCode.F);
                CampaignDevice nearest=null;
                foreach(var d in s.GetComponentsInChildren<CampaignDevice>())
                {
                    if(!s.Record.HasSpirit(d.element) && !s.CanBorrow(d.element) ||
                       (s.Record.flags.Contains(d.id+".used") && (d.Active || d.element==3 || d.element==5)))continue;
                    float distance=d.transform.position.x-p.x;
                    if(distance< -1.2f || distance>5f)continue;
                    if(!nearest || d.transform.position.x<nearest.transform.position.x)nearest=d;
                }
                // Keep the unmet objective while retracing steps. Moving outside the gate's
                // message radius must not turn the replay back around before it reaches the switch.
                if(retryGate && s.Record.flags.Contains(retryGate.id))retryGate=null;
                foreach(var g in s.GetComponentsInChildren<CampaignGate>())
                {
                    float distance=g.transform.position.x-p.x;
                    if(s.Record.flags.Contains(g.id) || distance<-.5f || distance>3)continue;
                    retryGate=g;break;
                }
                if(retryGate)
                {
                    foreach(string key in retryGate.required)
                    {
                        if(s.Record.flags.Contains(key))continue;
                        foreach(var d in s.GetComponentsInChildren<CampaignDevice>())
                            if(d.id+".used"==key){nearest=d;break;}
                        break;
                    }
                    if(nearest && nearest.transform.position.x<p.x-.4f){dir=-1;jump=false;}
                }
                if(nearest)
                {
                    if(nearest.element!=1 && s.ActiveElement!=nearest.element && !s.CanBorrow(nearest.element) && s.Motor.IsGrounded){Press(KeyCode.E);dir=0;jump=false;}
                    if(nearest.element==5 && nearest.transform.position.x-p.x<1.8f)jump=false;
                    Press(nearest.element==1?CampaignBindings.Get(CampaignAction.Attack):KeyCode.X);
                }
                if((seen==4 && p.x>81 && p.x<92 || seen==7 && p.x>67 && p.x<82) && !s.Record.flags.Contains(seen+".gust") && !nearest)
                {
                    if(s.Motor.IsGrounded && s.ActiveElement!=4){Press(KeyCode.E);dir=0;jump=false;}
                    else if(s.ActiveElement==4){jump=true;if(!s.Motor.IsGrounded)Press(KeyCode.X);}
                }
            }
            if(!fight && seen==4 && p.x>=82.5f && p.x<91)
            {
                var lift=System.Array.Find(s.GetComponentsInChildren<CampaignDevice>(),d=>d.element==1);
                if(lift && lift.Active)
                {
                    dir=1;
                    if(s.Motor.IsGrounded && s.ActiveElement!=4){Press(KeyCode.E);dir=0;jump=false;}
                    else if(s.ActiveElement==4)
                    {
                        jump=p.x>=83.4f;
                        if(!s.Motor.IsGrounded && v.y<3)Press(KeyCode.X);
                        else CampaignInput.Held.Remove(KeyCode.X);
                    }
                }
            }
            if(!fight && seen==7 && p.x>68 && p.x<80)
            {
                dir=1;jump=p.x>=71.9f;
                if(s.ActiveElement!=4 && s.Motor.IsGrounded){dir=0;jump=false;Press(KeyCode.E);}
                if(!s.Motor.IsGrounded && s.ActiveElement==4)Press(KeyCode.X);
            }
            if(!fight && seen==7 && p.x>=110 && p.x<116)
            {
                // A retry keeps the discovery flag, but the shadow barrier is physically present again.
                jump=false;
                dir=s.ActiveElement==5?1:0;
                if(s.Motor.IsGrounded && s.ActiveElement!=5)Press(KeyCode.E);
                if(s.ActiveElement==5)Press(KeyCode.X);
            }
            if(!fight && seen==7 && p.x>=116 && p.x<128)
            {
                var bridge=System.Array.Find(s.GetComponentsInChildren<CampaignDevice>(),d=>d.element==6);
                if(!bridge.Active && p.x<121)
                {
                    jump=false;
                    dir=s.ActiveElement!=6?0:p.x<118.7f?1:0;
                    if(s.Motor.IsGrounded && s.ActiveElement!=6)Press(KeyCode.E);
                    if(s.ActiveElement==6)Press(KeyCode.X);
                }
                else
                {
                    dir=1;
                    jump=p.x>=119.6f;
                }
            }
            if(!fight && seen==4 && p.x>131.1f && p.x<136.5f)
            {dir=1;jump=p.x>132f;if(!s.Motor.IsGrounded && v.y<2)Press(KeyCode.X);}
            bool underFlyer=!fight && ((seen==4 && (Mathf.Abs(p.x-31)<3 || Mathf.Abs(p.x-115)<3 || Mathf.Abs(p.x-129)<3)) || (seen==7 && Mathf.Abs(p.x-88)<3) || (seen==5 && Mathf.Abs(p.x-118)<2.5f));
            if(underFlyer)
            {
                dir=1;
                var riser=Physics2D.Raycast(p+Vector2.up*.32f,Vector2.right,.95f,LayerMask.GetMask("Platform"));
                jump=s.Motor.IsGrounded && riser.collider && !riser.collider.usedByEffector;
            }
            if(!fight)
            {
                foreach(var room in rooms)
                {
                    if(room.Cleared || !room.Guard.isActiveAndEnabled)continue;
                    if(seen==3 && !room.Mandatory && room.Guard.mapColumn==118 && p.x>110.5f && p.x<122f)
                    {
                        // The gold route climbs the repair scaffold. Follow the lower
                        // walkway on this run instead of jumping towards the upper guard.
                        dir=1;jump=false;
                        break;
                    }
                    if(!room.Mandatory)continue;
                    var guard=(Vector2)room.Guard.transform.position;
                    if(seen==5 && room.Guard.mapColumn==127 && s.Record.HasSpirit(6) && p.x>=110f && p.x<room.GateX)
                    {
                        // The mirror guard patrols the floor. Walk below the bat and the
                        // lookout, then fire a horizontal light ray at the marked body.
                        jump=false;
                        dir=guard.x-p.x>4.9f || s.FacingDirection<0 ? 1 : 0;
                        if(s.ActiveElement!=6)
                        {
                            if(s.Motor.IsGrounded)Press(KeyCode.Q);
                        }
                        else if(guard.x-p.x<=5.4f)
                        {
                            CampaignInput.Held.Remove(KeyCode.UpArrow);
                            Press(KeyCode.X);
                        }
                        break;
                    }
                    // Shoot the earth sentry across the lower corridor; jumping repeatedly onto
                    // the overhead shelf puts both its body and the projectile behind terrain.
                    if(seen==7 && room.Guard.mapColumn==44 && p.x>=37f && p.x<room.GateX)
                    {
                        jump=false;
                        if(s.ActiveElement!=6){dir=0;if(s.Motor.IsGrounded)Press(KeyCode.Q);}
                        else
                        {
                            dir=p.x<39.4f?1:p.x>40.5f?-1:0;
                            if(p.y>guard.y+.55f)dir=-1;
                            else
                            {
                                if(v.x<-.2f || p.x<39.7f)dir=1;
                                Press(KeyCode.X);
                            }
                        }
                        break;
                    }
                    // Read the fire soldier's tell from the lower approach and use its water weakness.
                    if(seen==7 && room.Guard.element==3 && s.Record.HasSpirit(2) && p.x>=guard.x-6.8f && p.x<room.GateX)
                    {
                        if(s.ActiveElement!=2)
                        {
                            dir=0;jump=false;
                            if(s.Motor.IsGrounded)Press(KeyCode.E);
                        }
                        else
                        {
                            float standoff=p.y>guard.y+.55f?1.25f:2.8f;
                            dir=p.x<guard.x-standoff?1:p.x>guard.x+.5f?-1:0;
                            if(p.y>guard.y+.55f)CampaignInput.Held.Add(KeyCode.DownArrow);
                            jump=false;
                            Press(KeyCode.X);
                        }
                        break;
                    }
                    if(p.x<guard.x-3.3f || p.x>room.GateX+1)continue;
                    float error=guard.x-p.x-v.x*.14f;
                    dir=Mathf.Abs(error)<.10f?0:(error>0?1:-1);
                    jump=true;
                    if(s.ActiveElement!=0 && seen!=0 && !s.Motor.IsGrounded)Press(KeyCode.X);
                    break;
                }
            }
            bool shrine=seen==1 && !s.Record.HasRescued(1) && Mathf.Abs(p.x-57.5f)<3;
            if(shrine)
            {
                float dx=57.5f-p.x-v.x*.12f;
                dir=Mathf.Abs(dx)<.1f?0:dx>0?1:-1;
                jump=Mathf.Abs(p.x-57.5f)<1.15f;
            }
            if(seen>0 && seen<7 && !s.Record.HasRescued(seen) && (seen==3 || seen==6) &&
               Mathf.Abs(p.x-CampaignStage.RescueColumns[seen]-.5f)<1.35f){dir=0;jump=false;}
            if(seen==4 && p.x>64.2f && p.x<72.5f && !s.Record.flags.Contains("4.practiceGust"))
            {dir=1;jump=true;if(!s.Motor.IsGrounded && s.ActiveElement==4)Press(KeyCode.X);}
            if(!fight && seen==7 && p.x>=133.5f && p.x<147f)
            {
                // Stay on the lower road beneath the bat. Fire from outside the
                // sentry's range before stepping into its part of the corridor.
                var lamp=altarLaneGuard;
                jump=false;
                dir=1;
                if(lamp && lamp.isActiveAndEnabled && lamp.GetComponent<Collider2D>().enabled)
                {
                    float distance=lamp.transform.position.x-p.x;
                    bool above=p.y+.50f>lamp.transform.position.y+.60f;
                    if(above && distance<4.5f)jump=s.Motor.IsGrounded;
                    else if(!above && distance>1.2f && distance<5.0f)dir=0;
                }
                if(s.ActiveElement!=6){if(s.Motor.IsGrounded)Press(KeyCode.E);}
                else if(s.FacingDirection<0)dir=1;
                else Press(KeyCode.X);
            }
            if(!fight)
            {
                CampaignTrialRoutes.Drive(s,ref dir,ref jump);
                if(CampaignTrialRoutes.ApproachingSpike(s,dir))jump=true;
            }
            if(fight && chapterCounterPlay)
            {
                if(seen>=1 && seen<=3)DriveEarlyCounter(s,boss,ref dir,ref jump);
                else if(seen>=4 && seen<=6)DriveLateCounter(s,boss,ref dir,ref jump);
            }
            if(fight && boss.PerchWarning && !boss.ClimaxActive)
            {
                // Read the committed tell and leave the marked perch through ordinary movement input.
                float marked=boss.MarkedPerch.x;
                float center=boss.transform.position.x;
                float inside=marked<center?1:-1;
                float destination=seen==4?marked:marked+inside*1.5f;
                float error=destination-p.x-v.x*.085f;
                dir=Mathf.Abs(error)<.10f?0:error>0?1:-1;
                jump=seen==4 && boss.PerchWarning.StartedMoving;
            }
            if(fight && seen==2 && !boss.ClimaxActive && s.Motor.IsGrounded)
                foreach(var shot in boss.GetComponentsInChildren<CampaignHazard>())
                    if(shot.ReachesFeetSoon(p)){jump=true;break;}
            CampaignInput.AxisValue=dir;
            if(jump && s.Motor.IsGrounded)Press(KeyCode.Space);
            bool attack=fight && boss.Window && SoloSpirit==0 || shrine || seen==0 && p.x>20;
            if(!attack) foreach(var enemy in s.GetComponentsInChildren<CampaignEnemy>())
                if(Mathf.Abs(enemy.transform.position.x-p.x)<.9f && enemy.transform.position.y<p.y)attack=true;
            if(!s.Motor.IsGrounded && (v.y>0 || attack))CampaignInput.Held.Add(KeyCode.Space);
            if(underFlyer && !s.Motor.IsGrounded && v.y<8f)CampaignInput.Held.Remove(KeyCode.Space);
            if(s.Motor.IsGrounded && CampaignInput.Previous.Contains(KeyCode.Space))CampaignInput.Held.Remove(KeyCode.Space);
            if(!fight && (seen==5 && p.x<15.7f || seen==4 && p.x>=16 && p.x<23.65f))
                CampaignInput.Held.Remove(KeyCode.Space);
        }
    }
}
#endif

