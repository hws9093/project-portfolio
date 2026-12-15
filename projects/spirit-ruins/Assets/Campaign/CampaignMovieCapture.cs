#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace SpiritRuins.Campaign
{
    // The output sample count is the clock for both streams, including pauses and dialogue.
    public sealed class CampaignMovieCapture : MonoBehaviour
    {
        private const int Fps = 25, Channels = 2;
        private static CampaignMovieCapture current;
        private readonly object audioLock = new object();
        private readonly List<string> markers = new List<string>();
        private readonly HashSet<int> enemyHitChapters = new HashSet<int>();
        private float[] audio;
        private int rate, samples, writtenSamples, count, longestGap, duplicated, width, height;
        private bool active, overflow, fullCampaign;
        private string folder;
        private float endingAt = -1;
        private RenderTexture target;
        private Texture2D pixels;
        private byte[] rgb;
        private System.IO.Stream video;
        private FileStream pcm;
        private byte[] audioBytes;
        private System.Diagnostics.Process encoder;

        private void Awake()
        {
            current = this;
            folder = Environment.GetEnvironmentVariable("SPIRIT_MOVIE_WORK");
            if (string.IsNullOrEmpty(folder)) throw new InvalidOperationException("Set SPIRIT_MOVIE_WORK to the capture folder.");
            Directory.CreateDirectory(folder);
            rate = AudioSettings.outputSampleRate;
            fullCampaign=Array.IndexOf(Environment.GetCommandLineArgs(),"-campaignMovie")>=0;
            audio = new float[rate*Channels*8];
            audioBytes = new byte[audio.Length*sizeof(float)];
            StartCoroutine(Record());
        }

        internal void AppendAudio(float[] block)
        {
            lock (audioLock)
            {
                if (!active) return;
                if (samples-writtenSamples+block.Length>audio.Length) { overflow = true; return; }
                int pos=samples%audio.Length, first=Math.Min(block.Length,audio.Length-pos);
                Array.Copy(block,0,audio,pos,first);
                Array.Copy(block,first,audio,0,block.Length-first);
                samples += block.Length;
            }
        }

        private int SampleCount { get { lock(audioLock) return samples; } }
        internal static bool HoldingTitle() => current && current.fullCampaign && current.SampleCount < current.rate*Channels*2;
        internal static void MarkScore(int chapter,string clip)
        {
            if(current && current.fullCampaign && current.active)
                current.markers.Add("score="+clip+" chapter="+chapter+" audioFrame="+current.SampleCount/Channels);
        }

        internal static void MarkEnemyHit(int chapter)
        {
            if(current && current.fullCampaign && current.active && current.enemyHitChapters.Add(chapter))
                current.markers.Add("enemyHit="+chapter+" audioFrame="+current.SampleCount/Channels);
        }

        internal static void MarkQuarryTake(string beat,CampaignStage stage)
        {
            if(!current || !current.active)return;
            var foot=stage.Body.position;
            current.markers.Add(string.Format(CultureInfo.InvariantCulture,
                "quarry={0} frame={1} x={2:F2} y={3:F2}",beat,current.count,foot.x,foot.y));
            Debug.Log("QUARRY TAKE "+beat+" x="+foot.x+" y="+foot.y);
        }

        private void FlushAudio()
        {
            int size;
            lock(audioLock)
            {
                size=samples-writtenSamples;
                int pos=writtenSamples%audio.Length,first=Math.Min(size,audio.Length-pos);
                Buffer.BlockCopy(audio,pos*sizeof(float),audioBytes,0,first*sizeof(float));
                Buffer.BlockCopy(audio,0,audioBytes,first*sizeof(float),(size-first)*sizeof(float));
                writtenSamples+=size;
            }
            if(size>0)pcm.Write(audioBytes,0,size*sizeof(float));
        }
        internal static void MarkChapterCounter(int chapter)
        {
            if (current && current.active)
                current.markers.Add("counter=" + chapter + " audioFrame=" + current.SampleCount / Channels);
        }

        internal static void MarkClimax(int element, int beat)
        {
            CampaignTrial.ObserveClimaxBeat(beat);
            if (current && current.active)
                current.markers.Add("climax=" + beat + " element=" + element + " audioFrame=" + current.SampleCount/Channels);
        }

        internal void MarkRound(CampaignBoss boss)
        {
            if (active)
                markers.Add("round=" + (boss.ResolvedRounds+1) + " element=" + boss.AttackElement + " audioFrame=" + SampleCount/Channels);
        }

        private IEnumerator Record()
        {
            var frameEnd = new WaitForEndOfFrame();
            bool field = Array.IndexOf(Environment.GetCommandLineArgs(), "-fieldMovie") >= 0;
            bool retryLeg=field && Array.IndexOf(Environment.GetCommandLineArgs(), "-retryLegMovie")>=0;
            CampaignRetryPacingAudit retry=null;
            CampaignStage stage;
            do
            {
                yield return frameEnd;
                stage=FindObjectOfType<CampaignStage>();
                if(retryLeg && !retry)retry=FindObjectOfType<CampaignRetryPacingAudit>();
            }
            while (!fullCampaign && (!stage || (!field && stage.chapter!=7) || stage.Record==null ||
                (field && (!stage.Body || (retryLeg ? !retry || !retry.Returning : Time.timeScale<=0)))));
            CampaignDevice[] devices = field ? stage.GetComponentsInChildren<CampaignDevice>() : null;
            CampaignEnemy[] enemies = field ? stage.GetComponentsInChildren<CampaignEnemy>() : null;
            int nextFieldSample = 0;
            width=Screen.width; height=Screen.height;
            target=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32);
            target.Create();
            pixels=new Texture2D(width,height,TextureFormat.RGB24,false);
            rgb=new byte[width*height*3];
            pcm=new FileStream(Path.Combine(folder,"audio.f32"),FileMode.Create,FileAccess.Write,FileShare.Read,1<<18);
            if (fullCampaign)
            {
                var executable=Environment.GetEnvironmentVariable("SPIRIT_MOVIE_ENCODER");
                if(!File.Exists(executable))throw new FileNotFoundException("Set SPIRIT_MOVIE_ENCODER to ffmpeg.",executable);
                var info=new System.Diagnostics.ProcessStartInfo(executable,
                    $"-v error -y -f rawvideo -pixel_format rgb24 -video_size {width}x{height} -framerate {Fps} -i pipe:0 -an -c:v libx264 -threads 3 -preset veryfast -crf 17 -pix_fmt yuv420p video.mkv");
                info.WorkingDirectory=folder;info.UseShellExecute=false;info.CreateNoWindow=true;info.RedirectStandardInput=true;
                encoder=System.Diagnostics.Process.Start(info);
                video=encoder.StandardInput.BaseStream;
            }
            else video=new FileStream(Path.Combine(folder,"video.rgb"),FileMode.Create,FileAccess.Write,FileShare.Read,1<<20);
            int lastScene=-1;
            lock(audioLock) active=true;
            while (active)
            {
                FlushAudio();
                if(fullCampaign)
                {
                    var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                    if(scene.handle!=lastScene)
                    {
                        lastScene=scene.handle;
                        markers.Add("scene="+scene.name+" audioFrame="+SampleCount/Channels);
                        Debug.Log("MOVIE SCENE "+scene.name+" audioFrame="+SampleCount/Channels);
                    }
                }
                int needed=1+(int)((long)SampleCount*Fps/(rate*Channels));
                if (needed>count)
                {
                    if (count>0 && needed>count+1)
                    {
                        int missing=needed-count-1;
                        longestGap=Math.Max(longestGap,missing);
                        duplicated+=missing;
                        for(int i=0;i<missing;i++) video.Write(rgb,0,rgb.Length);
                        count+=missing;
                    }
                    ScreenCapture.CaptureScreenshotIntoRenderTexture(target);
                    var previous=RenderTexture.active;
                    RenderTexture.active=target;
                    pixels.ReadPixels(new Rect(0,0,width,height),0,0,false);
                    RenderTexture.active=previous;
                    pixels.GetRawTextureData<byte>().CopyTo(rgb);
                    video.Write(rgb,0,rgb.Length);
                    count++;
                }
                if (field && count >= nextFieldSample && stage && stage.Body)
                {
                    var foot = stage.Body.position;
                    int nearby = 0;
                    foreach (var enemy in enemies)
                        if (enemy && enemy.isActiveAndEnabled && Mathf.Abs(enemy.transform.position.x-foot.x)<8) nearby++;
                    string device = "-";
                    foreach (var mechanism in devices)
                        if (mechanism && Time.time-mechanism.LastActivated<1.1f) device=mechanism.id;
                    markers.Add(string.Format(CultureInfo.InvariantCulture,
                        "field frame={0} x={1:F2} y={2:F2} grounded={3} enemies={4} device={5}",
                        count,foot.x,foot.y,stage.Motor.IsGrounded,nearby,device));
                    nextFieldSample=count+Fps/2;
                }
                if (field && count >= 24 * Fps)
                {
                    Debug.Log("FIELD MOVIE chapter=" + stage.chapter + " end=" + stage.Body.position + " flags=" + string.Join(",", stage.Record.flags));
                    Finish();
                    Application.Quit(0);
                    yield break;
                }
                yield return frameEnd;
            }
        }

        internal static bool EndingHeld()
        {
            if (!current) return true;
            if (current.endingAt<0) current.endingAt=Time.unscaledTime;
            return Time.unscaledTime-current.endingAt>=1.4f;
        }

        private void OnApplicationQuit() { Finish(); }
        private void OnDestroy() { Finish(); current=null; }

        private void Finish()
        {
            lock(audioLock) { if(!active)return;active=false; }
            if(video==null) return;
            int expected=(int)Math.Ceiling(samples*(double)Fps/(rate*Channels));
            while(count<expected){video.Write(rgb,0,rgb.Length);count++;}
            video.Dispose();
            if(encoder!=null){encoder.WaitForExit();if(encoder.ExitCode!=0)Debug.LogError("Movie encoder failed: "+encoder.ExitCode);encoder.Dispose();}
            FlushAudio();pcm.Dispose();
            string info=string.Format(CultureInfo.InvariantCulture,
                "width={0} height={1} fps={2} frames={3} rate={4} audioFrames={5} duplicates={6} longestGap={7} overflow={8}",
                width,height,Fps,count,rate,samples/Channels,duplicated,longestGap,overflow);
            markers.Insert(0,info);
            File.WriteAllLines(Path.Combine(folder,"timeline.txt"),markers);
            Debug.Log("GUARDIAN MOVIE "+info);
            if(target){target.Release();Destroy(target);}
            if(pixels)Destroy(pixels);
        }
    }
}
#endif
