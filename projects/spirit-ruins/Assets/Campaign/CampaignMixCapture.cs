#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using UnityEngine;
using SpiritRuins.Title;

namespace SpiritRuins.Campaign
{
    [DefaultExecutionOrder(11000)]
    public sealed class CampaignMixCapture : MonoBehaviour
    {
        private const int Channels = 2;
        private static CampaignMixCapture instance;
        private readonly HashSet<string> written = new HashSet<string>();
        private readonly object audioLock = new object();
        private int dspBlocks, originalRate;
        private float[] preceding = Array.Empty<float>();
        private string directory, take;
        private int left;
        private float[] recording;
        private CampaignBoss tracked;
        private float attackAt;
        private string pattern;
        private bool capturing;
        private CampaignMovieCapture movie;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            var options = Environment.GetCommandLineArgs();
            bool filming = Array.IndexOf(options, "-guardianMovie") >= 0 || Array.IndexOf(options, "-fieldMovie") >= 0 || Array.IndexOf(options, "-campaignMovie") >= 0;
            if (!filming && Array.IndexOf(Environment.GetCommandLineArgs(), "-audioCueAudit") < 0) return;
            instance = new GameObject("Offline boss mix recorder").AddComponent<CampaignMixCapture>();
            DontDestroyOnLoad(instance.gameObject);
            if (filming) instance.movie = instance.gameObject.AddComponent<CampaignMovieCapture>();
            instance.directory = Path.GetFullPath(Environment.GetEnvironmentVariable("SPIRIT_MIX_OUTPUT") ?? "Builds/Playtest/GuardianReadability/audio");
            Directory.CreateDirectory(instance.directory);
            instance.originalRate = Application.targetFrameRate;
            Application.targetFrameRate = 50;
            QualitySettings.vSyncCount = 0;
            SceneManager.sceneLoaded += instance.Attach;
            Debug.Log("BOSS MIX muted listener capture rate=" + AudioSettings.outputSampleRate +
                      " speakerMode=" + AudioSettings.speakerMode);
        }

        private void Attach(Scene scene,LoadSceneMode mode)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true))
                {
                    if (!listener.enabled) continue;
                    var target = listener.gameObject;
                    if (target.GetComponent<AudioSource>())
                    {
                        // Unity attaches an audio filter to just one component. Keep the output
                        // listener on its own object when the title camera also plays music.
                        listener.enabled=false;
                        target=new GameObject("QA output listener");
                        target.transform.SetParent(listener.transform,false);
                        target.AddComponent<AudioListener>();
                    }
                    target.AddComponent<CampaignSilentAudioTap>().owner = this;
                }
        }

        // Runs on Unity's audio thread. The listener tap clears this PCM before output.
        internal void ReadMix(float[] data, int channels)
        {
            if (channels != Channels) return;
            if (!ReferenceEquals(movie, null)) { movie.AppendAudio(data); return; }
            lock (audioLock)
            {
                dspBlocks++;
                if (left > 0)
                {
                    int count = Math.Min(left,data.Length);
                    Array.Copy(data,0,recording,recording.Length-left,count);
                    left -= count;
                }
                if (preceding.Length != data.Length) preceding = new float[data.Length];
                Array.Copy(data,preceding,data.Length);
            }
        }

        internal static void Mark(CampaignStage stage, CampaignBoss boss, float lead, AudioClip clip)
        {
            if (!instance || !boss) return;
            if (instance.movie) instance.movie.MarkRound(boss);
            else instance.OnCue(stage,boss,lead,clip);
        }

        private void OnCue(CampaignStage stage, CampaignBoss boss, float lead, AudioClip clip)
        {
            string key = $"c{stage.chapter}-r{boss.ResolvedRounds+1}";
            Debug.Log($"BOSS MIX warning {key} element={boss.AttackElement} time={Time.time:F3} lead={lead:F3} music={TitleSession.MusicVolume:F2} effects={TitleSession.EffectsVolume:F2}");
            pattern = key;
            attackAt = Time.time;
            tracked = boss;
            if (written.Contains(key) || AudioSettings.speakerMode != AudioSpeakerMode.Stereo) return;
            if (written.Count == 0 && Array.IndexOf(Environment.GetCommandLineArgs(), "-spiritDialScreenshot") >= 0)
                StartCoroutine(CaptureDial(stage));
            if (capturing) return;
            if (written.Count == 0 && !File.Exists(Path.Combine(directory,"reference.wav")))
            {
                var cue = new float[clip.samples];
                clip.GetData(cue,0);
                WriteWav("reference", cue, 1, clip.frequency);
            }
            take = key;
            int length = (int)(AudioSettings.outputSampleRate * 0.58) * Channels;
            lock (audioLock)
            {
                recording = new float[length];
                int pre = Math.Min(preceding.Length, length/4);
                Array.Copy(preceding,preceding.Length-pre,recording,0,pre);
                left = length-pre;
            }
            capturing = true;

        }

        private System.Collections.IEnumerator CaptureDial(CampaignStage stage)
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            stage.VerifySpiritDial();
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,"spirit-dial.png"));
        }

        private void LateUpdate()
        {
            if (tracked && tracked.Attacking)
            {
                Debug.Log($"BOSS MIX attack {pattern} observedLead={Time.time-attackAt:F3}");
                tracked = null;
            }
            if (!capturing) return;
            lock (audioLock)
            {
                if (left > 0) return;
            }
            WriteWav(take,recording,Channels,AudioSettings.outputSampleRate);
            Debug.Log("BOSS MIX captured " + take + " DSP blocks=" + dspBlocks);
            written.Add(take);
            recording = null;
            capturing = false;
        }

        private void WriteWav(string name,float[] pcm,int channels,int sampleRate)
        {
            float peak = 0;
            int clipped = 0;
            foreach (float sample in pcm)
            {
                peak = Mathf.Max(peak,Mathf.Abs(sample));
                if (Mathf.Abs(sample)>=1) clipped++;
            }
            Debug.Log($"BOSS MIX PCM {name} peak={peak:F4} clipped={clipped}/{pcm.Length}");
            using(var writer = new BinaryWriter(File.Create(Path.Combine(directory,name+".wav"))))
            {
                writer.Write(0x46464952); writer.Write(36+pcm.Length*2); writer.Write(0x45564157);
                writer.Write(0x20746d66); writer.Write(16); writer.Write((short)1); writer.Write((short)channels);
                writer.Write(sampleRate); writer.Write(sampleRate*channels*2); writer.Write((short)(channels*2));
                writer.Write((short)16); writer.Write(0x61746164); writer.Write(pcm.Length*2);
                foreach (float sample in pcm) writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(sample,-1,1)*32767));
            }
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= Attach;
            Application.targetFrameRate = originalRate;
            instance = null;
        }
    }
}
#endif
