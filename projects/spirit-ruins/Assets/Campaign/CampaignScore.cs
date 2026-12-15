using UnityEngine;
using SpiritRuins.Title;

namespace SpiritRuins.Campaign
{
    public partial class CampaignStage
    {
        public AudioClip guardianScore, homeScore, merchantScore, memoryScore;
        internal string ScorePanel => panel == "skip" ? storyPanel : panel;
        internal bool HasDialogueScore => IsSpeechPanel(ScorePanel);
    }

    public sealed class CampaignScore : MonoBehaviour
    {
        private CampaignStage stage;
        private CampaignBoss boss;
        private AudioClip field;
        private AudioSource current, previous;
        private float gain, previousGain;
        private float conversationGain = 1f;
        private int fieldPosition;

        public static void StartFor(CampaignStage stage, AudioClip field)
        {
            if (!field) return;
            var score = stage.gameObject.AddComponent<CampaignScore>();
            score.stage = stage;
            score.field = field;
            score.boss = stage.GetComponentInChildren<CampaignBoss>(true);
            score.current = score.Channel();
            score.previous = score.Channel();
        }

        private AudioSource Channel()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.volume = 0;
            return source;
        }

        private AudioClip ChooseScore()
        {
            if ((stage.Record.ending || boss && boss.ReturningHeart) && stage.homeScore) return stage.homeScore;
            switch (stage.ScorePanel)
            {
                case "merchant":
                case "shop":
                    return stage.merchantScore ? stage.merchantScore : field;
                case "intro":
                case "clue":
                case "rescue":
                    return stage.memoryScore ? stage.memoryScore : field;
                case "saveError":
                case "loadError":
                    return current.clip ? current.clip : field;
            }
            return boss && boss.Fighting && stage.guardianScore ? stage.guardianScore : field;
        }

        private void Update()
        {
            if (stage.Record == null) return;
            AudioClip next = ChooseScore();
            if (next != current.clip)
            {
                var outgoing = current;
                current = previous;
                previous = outgoing;
                float returningGain = previousGain;
                previousGain = gain;
                if (current.clip == next && current.isPlaying)
                    gain = returningGain;
                else
                {
                    gain = 0;
                    StopChannel(current);
                    current.volume = 0;
                    current.clip = next;
                    if (next == field && fieldPosition > 0) current.timeSamples = fieldPosition;
                    current.Play();
                }
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
                CampaignMovieCapture.MarkScore(stage.chapter,next.name);
                if (CampaignInput.Replay) Debug.Log("CAMPAIGN SCORE " + stage.chapter + " " + next.name);
                if (CampaignInput.Replay && next == field && fieldPosition > 0)
                    Debug.Log("CAMPAIGN FIELD RESUME " + stage.chapter + " sample=" + current.timeSamples);
#endif
            }
            // Give the first boss downbeat a quick entrance. Let the ambient
            // score return more slowly as the guardian falls or a memory ends.
            float fadeSeconds = next == stage.guardianScore ? .32f : .76f;
            float step = Time.unscaledDeltaTime / fadeSeconds;
            gain = Mathf.MoveTowards(gain, 1, step);
            previousGain = Mathf.MoveTowards(previousGain, 0, step);
            float dialogueTarget = stage.HasDialogueScore ? .78f : 1f;
            conversationGain = Mathf.MoveTowards(conversationGain, dialogueTarget, Time.unscaledDeltaTime * .52f);
            float volume = TitleSession.ScoreVolume * CampaignSceneTransition.MusicGain * stage.WarningMusicGain * conversationGain;
            current.volume = volume * Mathf.Sqrt(gain);
            previous.volume = volume * Mathf.Sqrt(previousGain);
            if (previousGain == 0 && previous.isPlaying) StopChannel(previous);
        }

        private void StopChannel(AudioSource channel)
        {
            if (channel.clip == field && channel.isPlaying)
                fieldPosition = Mathf.Clamp(channel.timeSamples, 0, field.samples - 1);
            channel.Stop();
        }
    }
}
