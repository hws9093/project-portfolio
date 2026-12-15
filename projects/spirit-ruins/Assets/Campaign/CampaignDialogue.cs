using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpiritRuins.Campaign
{
    internal enum Voice { Earth, Water, Fire, Wind, Dark, Light, Skull, Human, Sibling, Keeper, Merchant }

    internal readonly struct Speech
    {
        internal readonly Voice speaker;
        internal readonly string words;
        internal Speech(Voice speaker, string words) { this.speaker = speaker; this.words = words; }
    }

    public partial class CampaignStage
    {
        private static readonly string[] SpeakerNames = {
            "땅 정령","물 정령","불 정령","바람 정령","어둠 정령","빛 정령","나","나","동생","문지기","유적의 상인"
        };
        private static readonly Color32[] VoiceColors = {
            new Color32(192,214,133,255), new Color32(132,220,234,255), new Color32(255,169,119,255),
            new Color32(157,231,198,255), new Color32(203,178,237,255), new Color32(255,233,159,255)
        };
        private static readonly Speech[] BridgeDialogue = {
            new Speech(Voice.Sibling,"손이… 미끄러져!"),
            new Speech(Voice.Human,"돌이 올라오거든 건너. 내가 잡고 있을게."),
            new Speech(Voice.Skull,"건넜구나. …내 손이 왜 이래?\n저 아래서 뛰는 게 내 심장이야?")
        };
        private static readonly Speech[] AltarDialogue = {
            new Speech(Voice.Skull,"날 부른 게 너였구나.\n쇠고리 한쪽이 비었어."),
            new Speech(Voice.Keeper,"거기 네 심장을 걸어라. 그래야 내가 나간다.\n이번엔 네가 문을 지켜.")
        };
        private static readonly Speech[] FarewellDialogue = {
            new Speech(Voice.Sibling,"손 줘. 이번에는 내가 잡을게."),
            new Speech(Voice.Human,"따뜻하다.\n우리, 같이 건너자.")
        };
        private static readonly string[] ExitGreetings = {
            "다리 아래서 네 동생 등불 봤어. 나도 갈래!\n돌껍질 틈새로 날 보내 봐. 금방 뒤집어 줄게.",
            "여기, 무너진 돌 밑이야. 이제야 밖이 보이네.\n수로로 갈 거지? 물살은 내가 받아 줄게.",
            "물길이 다시 흐르네. 잠깐, 나도 태워 줘.\n저 온실엔 비가 안 온 지 한참 됐어.",
            "화로는 꺼졌는데 나는 아직 따뜻해.\n절벽까지 데려가 줘. 바람이 세면 더 잘 타거든.",
            "줄 끝에 매달려 있었는데 이제야 발이 닿네.\n회랑으로 가? 거기선 내 빛이 좀 쓸 만해.",
            "등불 밖에 있던 것도 세어 줬구나.\n이젠 네 그림자에 붙어 가도 되지?"
        };
        private static readonly string[] RescueWords = {
            "들린다! 흙 너머로 네 발소리가 들려.\n저 돌씨앗 위에 서 봐. 한 대 툭 치면 뛸 거야.",
            "이제야 물이 잔잔해졌네. 네 얼굴도 보여.\n물방울 무늬 옆에서 불러. 내가 김을 식힐게.",
            "살았다, 내 불씨!\n저 마른 덩굴 좀 봐. 딱 불붙기 좋겠어.",
            "돈다, 돌아! 이 바람길은 내가 알아.\n절벽에서 뛰면 등 뒤는 내게 맡겨.",
            "불이 꺼지니 네 그림자랑 내 그림자가 닿네.\n그 문양에 손을 대 봐. 건너편에서 잡아 줄게.",
            "내 별빛이야. 렌즈에 갇혀 있었구나.\n저 문양을 비춰 보자. 발밑에 별길이 뜰 거야."
        };
        private static readonly Speech[][] Memories = {
            new[]{new Speech(Voice.Earth,"흙을 조금만 더 털어 봐. 맨 아래, 저 두 손."),
                new Speech(Voice.Skull,"다들 건넜는데 한 사람만 남았네.\n다리를 받치느라 손을 못 놓는 거야.")},
            new[]{new Speech(Voice.Water,"손자국이 문 안쪽에 있어.\n문이 닫힐 때 누가 여기 있었나 봐."),
                new Speech(Voice.Skull,"마을 쪽은 물이 무릎밖에 안 찼어.\n이 사람은 천장까지 손을 뻗었는데.")},
            new[]{new Speech(Voice.Fire,"장갑이네. 잠깐, 벽에 쪽지도 있어."),
                new Speech(Voice.Skull,"‘문을 닫아. 손잡이 놓지 마. 위에서 줄 내릴게.’\n…줄은 내려왔겠지?")},
            new[]{new Speech(Voice.Wind,"매듭 좀 봐. 밀랍이 멀쩡해.\n한 번만 풀었어도 깨졌을 텐데."),
                new Speech(Voice.Skull,"그날 이 줄을 기다렸을 텐데.\n…이제야 내려왔네.")},
            new[]{new Speech(Voice.Dark,"다 건넜어. 세어 봤거든.\n근데 저 그림자는 아직 여기 있어."),
                new Speech(Voice.Keeper,"너도 그 애부터 보냈더구나.\n널 데리러는 누가 오겠느냐?")},
            new[]{new Speech(Voice.Light,"네 심장에서 사슬이 뻗어 있어.\n끝을 봐. 문지기의 목에도 걸렸어."),
                new Speech(Voice.Skull,"두 사슬이 저 고리에서 만나. 금이 갔어.\n저걸 끊으면 우리 둘 다 풀리겠지.")}
        };
        private static readonly Speech[][] GuardianVows = {
            new[]{new Speech(Voice.Earth,"발 조심해. 저 석상, 밤새 저 기둥을 받치고 있었어.\n누가 다리에 발만 얹어도 내려찍어."),
                new Speech(Voice.Skull,"내가 받치고 있었을 때랑 같네.\n…이제 손 놔도 돼. 다 건넜어.")},
            new[]{new Speech(Voice.Water,"저 뱀이 꼬리로 물길을 틀어막았어.\n한 방울이라도 새면 마을이 또 잠길까 봐."),
                new Speech(Voice.Skull,"그대로 두면 안쪽 사람만 또 잠겨.\n물을 옛 배수로로 빼자.")},
            new[]{new Speech(Voice.Fire,"저 거인, 아직도 구조대 화톳불을 지키네.\n기름을 얼마나 부은 거야. 밧줄까지 타겠어."),
                new Speech(Voice.Skull,"기름부터 끊자. 저 줄은 남겨 둬.\n아래에선 아직 기다리고 있어.")},
            new[]{new Speech(Voice.Wind,"가면이 줄 끝을 물고 있어. 바람이 무서워서\n놓지를 못해. 그날도 저러고 있었구나."),
                new Speech(Voice.Skull,"이쪽 끝은 내가 잡을게.\n이번엔 밑에까지 내려 보내자.")},
            new[]{new Speech(Voice.Dark,"저 파수꾼은 등불에 비친 사람만 세.\n한 명이 모자라서 여태 아무도 못 나갔어."),
                new Speech(Voice.Skull,"벽에 남은 사람도 세어 줘.\n내가 저쪽까지 데려갈게.")},
            new[]{new Speech(Voice.Light,"렌즈가 널 따라 돌아. 저 별빛이 심장을 고르는 거야.\n지난번엔 문지기한테서 멎었어."),
                new Speech(Voice.Skull,"그래서 날 여기로 데려왔구나.\n이번엔 빈 돌에 비춰. 사람은 그만 잡고.")}
        };
        internal bool ShowGuardianVow()
        {
            if(chapter<1 || chapter>6 || Record.flags.Contains("guardianVow"+chapter))return false;
            BeginConversation("guardianVow");
            return true;
        }

        private static readonly string[] MerchantWords = {
            "갈비뼈 사이가 허전하구먼. 이 그릇 한번 대 봐.",
            "주머니에서 물 떨어진다. 등불 옆에 좀 둬.",
            "그을음 좀 봐라. 화로 지나왔구먼.",
            "절벽 타느라 고생했지? 이 씨앗 챙겨 봐.\n땅을 딛고 꺼내 쓰면 높이 튀어 올라.",
            "눈 좀 붙일 텐가? 등불은 내가 봐 주지.",
            "내 노점은 여기까지야.\n돌아올 땐 불 켜 놓으마."
        };
        private GameObject dialogueLayer;
        private Image speakerPortrait;
        private Text speakerLabel, speechText, nextCue;
        private Button nextLine;
        private Speech[] conversation;
        private int speechIndex, lastSpeechInput=-1;
        private string PendingRescue => "pendingRescue"+chapter;
        private string PendingMerchant => "pendingMerchant"+chapter;

        public bool InConversation => IsSpeechPanel(panel);
        public string ConversationSpeaker => InConversation ? SpeakerNames[(int)conversation[speechIndex].speaker] : string.Empty;
        internal string ConversationKind => InConversation ? panel : string.Empty;
        internal int ConversationPage => speechIndex;
        private static bool IsSpeechPanel(string key) => key=="intro" || key=="gift" || key=="clue" || key=="rescue" || key=="merchant" || key=="farewell" || key=="guardianVow";

        private void BeginConversation(string kind)
        {
            speechIndex=0;
            switch(kind)
            {
                case "intro": conversation=chapter==0?BridgeDialogue:AltarDialogue; break;
                case "gift": conversation=new[]{new Speech((Voice)(ExitElement-1),ExitGreetings[chapter])}; break;
                case "rescue": conversation=new[]{new Speech((Voice)(chapter-1),RescueWords[chapter-1])}; break;
                case "clue": conversation=Memories[chapter-1]; break;
                case "guardianVow": conversation=GuardianVows[chapter-1]; break;
                case "merchant": conversation=new[]{new Speech(Voice.Merchant,chapter==1 && vessel?"그릇이 딱 맞네. 갈비뼈에 잘 걸렸어.":MerchantWords[chapter-1])}; break;
                case "farewell": conversation=FarewellDialogue; break;
                default: throw new System.ArgumentOutOfRangeException(nameof(kind));
            }
            Show(kind,string.Empty);
        }

        private void BuildDialogue()
        {
            var shield=Surface(status.canvas.transform,"Conversation",Color.clear);
            dialogueLayer=shield.gameObject;
            Place(shield.rectTransform,0,0,1,1);
            shield.raycastTarget=true;
            var band=Surface(shield.transform,"Translucent dialogue",new Color32(11,23,32,211));
            Place(band.rectTransform,0,0,1,.255f);
            var top=Surface(band.transform,"Top seam",new Color32(103,150,141,145));
            Place(top.rectTransform,0,1,1,1,0,-2);
            speakerLabel=Label(band.transform,"Speaker",24,Sage,TextAnchor.MiddleLeft);
            Place(speakerLabel.rectTransform,.052f,.70f,.76f,.94f);
            speechText=Label(band.transform,"Speech",27,Parchment,TextAnchor.UpperLeft);
            Place(speechText.rectTransform,.052f,.22f,.762f,.69f);
            speechText.resizeTextForBestFit=true;
            speechText.resizeTextMinSize=17;speechText.resizeTextMaxSize=27;
            nextCue=Label(band.transform,"Continue hint",15,new Color32(188,198,182,255),TextAnchor.LowerRight);
            Place(nextCue.rectTransform,.48f,.035f,.76f,.19f);
            speakerPortrait=Surface(shield.transform,"Speaker portrait",Color.white);
            Place(speakerPortrait.rectTransform,.77f,.005f,.98f,.36f);
            speakerPortrait.preserveAspect=true;
            nextLine=band.gameObject.AddComponent<Button>();
            band.raycastTarget=true;
            nextLine.targetGraphic=band;
            nextLine.transition=Selectable.Transition.None;
            nextLine.navigation=new Navigation{mode=Navigation.Mode.None};
            nextLine.onClick.AddListener(()=>HandleMenuAction(KeyCode.Return));
            dialogueLayer.SetActive(false);
        }

        private void RenderSpeech()
        {
            if(!dialogueLayer)BuildDialogue();
            if(panel=="merchant")
            {
                panel="shop";
                RefreshDialog();
                SetShopNavigation(false);
                panel="merchant";
            }
            else dialogRoot.SetActive(false);
            hudGroup.alpha=0;
            dialogueLayer.SetActive(true);
            dialogueLayer.transform.SetAsLastSibling();
            Speech line=conversation[speechIndex];
            speakerLabel.text=SpeakerNames[(int)line.speaker];
            speakerLabel.color=(int)line.speaker<VoiceColors.Length?VoiceColors[(int)line.speaker]:Brass;
            speechText.text=line.words;
            nextCue.text=speechIndex+1<conversation.Length?"Enter  다음":panel=="merchant"?"Enter  물건 보기":"Enter  계속";
            // The shopkeeper is already painted behind the counter above this dialogue.
            bool usePortrait=line.speaker!=Voice.Merchant;
            speakerPortrait.gameObject.SetActive(usePortrait);
            if(usePortrait)speakerPortrait.sprite=PortraitOf(line.speaker);
            float textRight=usePortrait?.762f:.945f;
            Place(speechText.rectTransform,.052f,.22f,textRight,.69f);
            Place(nextCue.rectTransform,.48f,.035f,textRight,.19f);
            if(EventSystem.current)EventSystem.current.SetSelectedGameObject(nextLine.gameObject);
            Debug.Log($"STORY LINE {chapter} {panel} {speechIndex+1}/{conversation.Length} {speakerLabel.text}");
        }

        private void AdvanceSpeech(bool skip)
        {
            if(lastSpeechInput==Time.frameCount)return;
            lastSpeechInput=Time.frameCount;
            if(!skip && speechIndex+1<conversation.Length){++speechIndex;RenderSpeech();return;}
            string story=skip?storyPanel:panel;
            if(story=="farewell")
                StartCoroutine(CrossWithSibling());
            else if(story=="merchant")
                CommitProgress(()=>{
                    Record.flags.Remove(PendingMerchant);
                    Record.Flag("greeted"+chapter);
                },()=>Show("shop",""));
            else if(story=="rescue")CommitProgress(()=>Record.flags.Remove(PendingRescue),Close);
            else if(story=="gift")FinishChapter(true);
            else CommitProgress(()=>Record.Flag(story+chapter),Close);
        }
    }
}

