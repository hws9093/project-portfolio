#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using System;
using System.Collections;
using System.IO;
using System.Linq;
using SpiritRuins.Title;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace SpiritRuins.Campaign
{
    public sealed class CampaignTitleAudit : MonoBehaviour
    {
        private static bool Requested=>Array.IndexOf(Environment.GetCommandLineArgs(),"-uiAudit")>=0;
#if UNITY_EDITOR
        public static void Run()
        {
            Require(Requested,"Missing -uiAudit for isolated slot");
            EditorSceneManager.OpenScene("Assets/Scenes/TitleScreen.unity");
            EditorApplication.EnterPlaymode();
        }
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if(!Requested)return;
            CampaignInput.Replay=true;
            var save=new CampaignRecord{chapter=2,checkpoint=CampaignRecord.Checkpoints[2][0],unlocked=1,equipped=1,wallet=9};
            save.Write();
            var root=new GameObject("Title aspect and input audit");
            root.AddComponent<CampaignTitleAudit>();
            DontDestroyOnLoad(root);
        }
        private static void Require(bool condition,string reason){if(!condition)throw new InvalidOperationException(reason);}
        private static void Submit()=>ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject,new BaseEventData(EventSystem.current),ExecuteEvents.submitHandler);
        private static void Down()=>ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject,new AxisEventData(EventSystem.current){moveDir=MoveDirection.Down},ExecuteEvents.moveHandler);
        private static void Selected(string name)=>Require(EventSystem.current.currentSelectedGameObject?.name==name,"Expected focus "+name+"; got "+EventSystem.current.currentSelectedGameObject?.name);
        private IEnumerator Start()
        {
            yield return null;
            yield return null;
            float music=TitleSession.MusicVolume,effects=TitleSession.EffectsVolume;
            bool shake=TitleSession.ScreenShake;
            int result=0;
            try
            {
                var title=FindObjectOfType<TitleScreenController>();
                Require(title,"Title controller missing");
                string runId=CampaignRecord.Read().runId;
                var canvas=GameObject.Find("Title Canvas").GetComponent<Canvas>();
                var camera=Camera.main;
                foreach(var size in new[]{new Vector2Int(1280,720),new Vector2Int(1920,1080),new Vector2Int(1920,1200)})
                {
                    GameObject.Find("NewGame button").GetComponent<Button>().Select();
                    Selected("NewGame button");Capture(canvas,camera,size,"title");
                    Down();Selected("Continue button");Down();Selected("Settings button");Down();Selected("종료");
                    Down();Selected("NewGame button");Submit();Selected("취소");
                    Capture(canvas,camera,size,"overwrite");Submit();Selected("NewGame button");
                    Require(CampaignRecord.Read().runId==runId && CampaignRecord.Read().wallet==9,"Cancel altered slot");
                    Down();Down();Submit();Selected("Music slider");
                    var musicKnob=GameObject.Find("Music slider").GetComponent<Slider>();
                    var effectsKnob=GameObject.Find("Sound slider").GetComponent<Slider>();
                    musicKnob.value=.5f;effectsKnob.value=.5f;
                    musicKnob.value=0;effectsKnob.value=0;
                    var sources=title.GetComponents<AudioSource>();
                    var score=FindObjectsOfType<AudioSource>().First(a=>a.clip && a.loop);
                    Require(score.volume==0 && TitleSession.MusicVolume==0 && TitleSession.EffectsVolume==0 &&
                        sources.All(a=>a.volume==0),"Audio channels did not mute");
                    Down();Selected("Sound slider");Down();Selected("화면 흔들림");
                    bool prior=TitleSession.ScreenShake;Submit();Require(prior!=TitleSession.ScreenShake,"shake button failed");Submit();
                    Capture(canvas,camera,size,"settings");
                    Down();Selected("Back button");Submit();Selected("Settings button");
                    Debug.Log("TITLE UI PASS "+size.x+"x"+size.y+" canvas, Korean glyphs, pointer surfaces, focus cycle, overwrite cancel, sliders muted");
                }
            }
            catch(Exception error){Debug.LogError("TITLE UI FAIL "+error);result=4;}
            TitleSession.MusicVolume=music;TitleSession.EffectsVolume=effects;TitleSession.ScreenShake=shake;PlayerPrefs.Save();
#if UNITY_EDITOR
            EditorApplication.Exit(result);
#else
            Application.Quit(result);
#endif
        }
        private static void Capture(Canvas canvas,Camera camera,Vector2Int size,string name)
        {
            int width=size.x,height=size.y;
            var rt=RenderTexture.GetTemporary(width,height,24);
            var old=RenderTexture.active;var target=camera.targetTexture;int mask=camera.cullingMask;
            var mode=canvas.renderMode;var world=canvas.worldCamera;float plane=canvas.planeDistance;
            var scaler=canvas.GetComponent<CanvasScaler>();
            Texture2D texture=null;
            try
            {
                // The overlay title camera normally clears without drawing a layer.
                // A camera-target capture must include the canvas it now owns.
                camera.targetTexture=rt;camera.cullingMask=-1;
                canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
                scaler.SendMessage("Handle",SendMessageOptions.DontRequireReceiver);
                Canvas.ForceUpdateCanvases();camera.Render();
                var root=(RectTransform)canvas.transform;
                Require(Mathf.Abs(root.rect.width/root.rect.height-width/(float)height)<.01f,"Canvas aspect "+root.rect+" "+size);
                foreach(var item in canvas.GetComponentsInChildren<Selectable>())
                {
                    var rect=(RectTransform)item.transform;
                    var corners=new Vector3[4];rect.GetWorldCorners(corners);
                    foreach(var corner in corners)
                    {
                        var p=root.InverseTransformPoint(corner);
                        Require(p.x>=root.rect.xMin-1 && p.x<=root.rect.xMax+1 && p.y>=root.rect.yMin-1 && p.y<=root.rect.yMax+1,item.name+" outside canvas");
                    }
                    Require(item.targetGraphic && item.targetGraphic.raycastTarget,item.name+" missing pointer surface");
                }
                foreach(var bitmap in canvas.GetComponentsInChildren<RawImage>())Require(bitmap.texture,bitmap.name+" missing art");
                foreach(var label in canvas.GetComponentsInChildren<Text>())
                {
                    label.font.RequestCharactersInTexture(label.text,label.fontSize,label.fontStyle);
                    foreach(char c in label.text.Where(c=>c>='가' && c<='힣'))
                        Require(label.font.GetCharacterInfo(c,out _,label.fontSize,label.fontStyle),label.name+" missing glyph "+c);
                }
                RenderTexture.active=rt;texture=new Texture2D(width,height,TextureFormat.RGB24,false);
                texture.ReadPixels(new Rect(0,0,width,height),0,0);texture.Apply();
                var pixels=texture.GetPixels32();
                Require(pixels.Where((p,i)=>i%71==0).Any(p=>p.r>130 && p.g>110),"Rendered frame has no visible title art");
                var folder=Path.GetFullPath("Builds/Playtest/SpecAudit/UI");Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder,name+"-"+width+"x"+height+".png"),texture.EncodeToPNG());
            }
            finally
            {
                if(texture)Destroy(texture);
                canvas.renderMode=mode;canvas.worldCamera=world;canvas.planeDistance=plane;
                camera.targetTexture=target;camera.cullingMask=mask;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);
                scaler.SendMessage("Handle",SendMessageOptions.DontRequireReceiver);Canvas.ForceUpdateCanvases();
            }
        }
    }
}
#endif
