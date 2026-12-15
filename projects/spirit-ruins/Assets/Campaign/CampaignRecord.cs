// 면접 공부 · 파일에 남길 진행 데이터와 읽기·검증·복구 규약이다. 저장 요청의 순서 조정은 CampaignSaves에 있다.
// System의 타입을 전체 이름 없이 사용한다.
using System;
// System.Collections.Generic의 타입을 전체 이름 없이 사용한다.
using System.Collections.Generic;
// System.IO의 타입을 전체 이름 없이 사용한다.
using System.IO;
// System.Text의 타입을 전체 이름 없이 사용한다.
using System.Text;
// System.Threading.Tasks의 타입을 전체 이름 없이 사용한다.
using System.Threading.Tasks;
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    [Serializable]
    public sealed class CampaignRecord
    {
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
        // Independently launched retry measurements can be in the same chapter
        // at the same time. Each process needs its own durable test save.
        // 실패와 재시도 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private static readonly string RetryAuditId=Guid.NewGuid().ToString("N");
#endif
        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        internal const int CurrentSchema = 3;
        public int schemaVersion = CurrentSchema;
        // 진행 저장 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public long revision;
        public string runId = Guid.NewGuid().ToString("N");
        // 게임 진행 위치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public int chapter, checkpoint = 2, equipped, unlocked, wallet, earned;
        // unlocked tracks the last liberated shrine. Permanent companions arrive in a different order.
        // 식별과 필터 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public int spiritMask = -1;
        // 비트마스크에서 해당 속성 비트가 켜졌는지 확인해 정령 보유 여부를 계산한다.
        public bool HasSpirit(int element) => spiritMask>=0 && element>=1 && element<=6 && (spiritMask & (1 << (element-1)))!=0;
        // 진행 수치로 해당 속성까지 구출했는지 판정한다.
        public bool HasRescued(int element) => element>=1 && element<=6 && unlocked>=element;
        public int SpiritCount
        {
            get { int count=0; for(int bits=spiritMask; bits>0; bits&=bits-1)count++; return count; }
        }
        // 현재 선택과 방향을 기준으로 소유한 다음 정령을 찾는다.
        public int NextSpirit(int from, int direction)
        {
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(int step=0;step<6;step++)
            {
                from=1+(from-1+direction+6)%6;
                // 'HasSpirit(from)'이 성립할 때 이 분기의 처리를 실행한다.
                if(HasSpirit(from))return from;
            }
            return 0;
        }
        // 해당 정령 비트를 켜 보유 정보를 진행 데이터에 반영한다.
        public void GrantSpirit(int element)
        {
            // 'spiritMask<0'이 성립할 때 이 분기의 처리를 실행한다.
            if(spiritMask<0)ImportLegacySpirits();
            // 'element>=1 && element<=6'이 성립할 때 이 분기의 처리를 실행한다.
            if(element>=1 && element<=6)spiritMask |= 1 << (element-1);
        }
        internal static int EntrySpirits(int chapter)
        {
            // 식별과 필터 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            int mask=0;
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for(int opponent=1;opponent<=chapter && opponent<=6;opponent++)
                // 식별과 필터 처리에 사용할 mask의 상태를 갱신한다.
                mask |= 1 << (CampaignEnemy.WeaknessOf(opponent)-1);
            return mask;
        }
        // 구버전 기록의 정령 정보를 현재 저장 구조로 옮긴다.
        private void ImportLegacySpirits()
        {
            // 'spiritMask!=-1 || unlocked<0 || unlocked>6 || chapter<0 || chapter>7 || equipped<0 || equipped>unlocked'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(spiritMask!=-1 || unlocked<0 || unlocked>6 || chapter<0 || chapter>7 || equipped<0 || equipped>unlocked)return;
            // 식별과 필터 처리에 사용할 spiritMask의 상태를 갱신한다.
            spiritMask=((1<<unlocked)-1) | EntrySpirits(chapter);
            // 'chapter>=1 && chapter<6 && (screen=="shop" || screen=="result" || flags!=null && flags.Contains("boss"+chapter))'이 성립할 때 이 분기의 처리를 실행한다.
            if(chapter>=1 && chapter<6 && (screen=="shop" || screen=="result" || flags!=null && flags.Contains("boss"+chapter)))
                GrantSpirit(CampaignEnemy.WeaknessOf(chapter+1));
            // 'equipped==0'이 성립할 때 이 분기의 처리를 실행한다.
            if(equipped==0)equipped=unlocked>0?unlocked:NextSpirit(0,1);
        }
        public bool vessel, seed, feather, ending, complete;
        public bool packedVessel, packedSeed;
        public float magnet;
        public string screen = "";
        public List<string> collected = new List<string>();
        // 식별과 필터 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public List<string> flags = new List<string>();
        // 게임 진행 위치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public List<string> itemsAtCheckpoint = new List<string>();

        internal static string FilePath
        {
            get
            {
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
                // 'CampaignInput.Replay'이 성립할 때 이 분기의 처리를 실행한다.
                if (CampaignInput.Replay)
                {
                    var args = Environment.GetCommandLineArgs();
                    string file = Array.IndexOf(args, "-uiAudit") >= 0 ? "campaign-ui-audit.json" :
                                  Array.IndexOf(args, "-motorAudit") >= 0 ? "campaign-motor-audit.json" :
                                  Array.IndexOf(args, "-guardianAudit") >= 0 ? "campaign-guardian-audit.json" :
                                  Array.IndexOf(args, "-fieldAudit") >= 0 ? "campaign-field-audit.json" :
                                  Array.IndexOf(args, "-abilityAudit") >= 0 ? "campaign-ability-audit.json" :
                                  Array.IndexOf(args, "-treasureAudit") >= 0 ? "campaign-treasure-audit.json" :
                                  Array.IndexOf(args, "-inventoryAudit") >= 0 ? "campaign-inventory-audit.json" : "campaign-playthrough.json";
                    // 'Array.IndexOf(args,"-noPurchase")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-noPurchase")>=0)file="campaign-no-purchase-trial.json";
                    // 'Array.IndexOf(args,"-presentationAudit")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-presentationAudit")>=0)
                        file=Array.IndexOf(args,"-noPurchase")>=0?"story-campaign-free.json":"story-campaign-shop.json";
                    // 게임 진행 위치 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                    var chapterOption=Array.Find(args,arg=>arg.StartsWith("-specChapter="));
                    // 'chapterOption!=null && int.TryParse(chapterOption.Substring("-specChapter=".Length),out var chapter) && chapter>...'이 성립할 때 이 분기의 처리를 실행한다.
                    if(chapterOption!=null && int.TryParse(chapterOption.Substring("-specChapter=".Length),out var chapter) && chapter>=0 && chapter<=7)
                        file="campaign-route-"+chapter+".json";
                    var solo=Array.Find(args,arg=>arg.StartsWith("-soloBoss="));
                    // 'solo!=null && chapterOption!=null && int.TryParse(solo.Substring(10),out var soloElement) && soloElement>=1 && s...'이 성립할 때 이 분기의 처리를 실행한다.
                    if(solo!=null && chapterOption!=null && int.TryParse(solo.Substring(10),out var soloElement) && soloElement>=1 && soloElement<=6)
                        file=Path.GetFileNameWithoutExtension(file)+"-solo-"+soloElement+".json";
                    // 'Array.IndexOf(args,"-chapterCounterPlay")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-chapterCounterPlay")>=0)file="counter-"+file;
                    // 'Array.IndexOf(args,"-lureCrownRay")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-lureCrownRay")>=0)file="campaign-lure-crown-ray.json";
                    // 'Array.IndexOf(args,"-claspAudit")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-claspAudit")>=0)file="campaign-clasp-audit.json";
                    // 'Array.IndexOf(args,"-guardianMovie")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-guardianMovie")>=0)file="campaign-final-movie.json";
                    // 'Array.IndexOf(args,"-campaignMovie")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-campaignMovie")>=0)file="campaign-full-movie.json";
                    // 'chapterOption!=null && Array.IndexOf(args,"-campaignMovie")>=0 && Array.IndexOf(args,"-chapterCounterPlay")>=0 &...'이 성립할 때 이 분기의 처리를 실행한다.
                    if (chapterOption!=null && Array.IndexOf(args,"-campaignMovie")>=0 &&
                        Array.IndexOf(args,"-chapterCounterPlay")>=0 &&
                        int.TryParse(chapterOption.Substring("-specChapter=".Length),out int movieChapter) &&
                        movieChapter>=1 && movieChapter<=6)
                    {
                        var take = Environment.GetEnvironmentVariable("SPIRIT_MOVIE_RUN_ID");
                        string suffix = Guid.TryParseExact(take, "N", out var session) ? "-"+session.ToString("N") : "";
                        file="chapter-counter-movie-"+movieChapter+suffix+".json";
                    }
                    // 'Array.IndexOf(args,"-spiritCombatAudit")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-spiritCombatAudit")>=0)file="campaign-spirit-combat-audit.json";
                    // 'Array.IndexOf(args,"-entryAudit")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-entryAudit")>=0)file="entrance-"+file;
                    // 'Array.IndexOf(args,"-escapeAudit")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-escapeAudit")>=0)file="retreat-"+file;
                    // 'Array.IndexOf(args,"-missingMemoryAudit")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-missingMemoryAudit")>=0)file="memory-return-"+file;
                    // 'Array.IndexOf(args,"-escapeAudit")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-escapeAudit")>=0)file="escape-"+file;
                    // 'Array.IndexOf(args,"-arenaDamageProof")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-arenaDamageProof")>=0)file="stationary-"+file;
                    // 'Array.IndexOf(args,"-climaxStillProbe")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-climaxStillProbe")>=0)file="climax-still-"+file;
                    // 'Array.IndexOf(args,"-fieldProof")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-fieldProof")>=0)file="spike-probe-"+file;
                    // 'Array.IndexOf(args,"-trapDevices")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-trapDevices")>=0)file="trap-devices-"+file;
                    // 'Array.IndexOf(args,"-checkpointSafety")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-checkpointSafety")>=0)file="checkpoint-safety-"+file;
                    // 'Array.IndexOf(args,"-retryPacing")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-retryPacing")>=0)
                    {
                        var leg=Array.Find(args,arg=>arg.StartsWith("-retrySegment="));
                        string suffix=leg!=null && int.TryParse(leg.Substring("-retrySegment=".Length),out int segment)?segment+"-":"";
                        file="retry-pacing-"+RetryAuditId+"-"+suffix+file;
                    }
                    // 'Array.IndexOf(args,"-vesselRoute")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-vesselRoute")>=0)file="vessel-route-"+file;
                    // 'Array.IndexOf(args,"-fieldMovie")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-fieldMovie")>=0)file="field-movie-"+file;
                    // 'Array.IndexOf(args,"-sightJumpMovie")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-sightJumpMovie")>=0)file="jump-"+file;
                    // 'Array.IndexOf(args,"-sightRetryMovie")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-sightRetryMovie")>=0)file="retry-"+file;
                    // 'Array.IndexOf(args,"-legacyFieldCamera")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-legacyFieldCamera")>=0)file="baseline-"+file;
                    // 'Array.IndexOf(args,"-audioCueAudit")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-audioCueAudit")>=0)file="campaign-audio-"+file;
                    // 'Array.IndexOf(args,"-firstSight")>=0'이 성립할 때 이 분기의 처리를 실행한다.
                    if(Array.IndexOf(args,"-firstSight")>=0)
                        file=Array.IndexOf(args,"-legacyFieldCamera")>=0?"first-sight-before.json":"first-sight-after.json";
                    return Path.Combine(Application.temporaryCachePath, file);
                }
#endif
                return Path.Combine(Application.persistentDataPath, "campaign-v2.json");
            }
        }

        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public static bool HasFiles => File.Exists(FilePath) || File.Exists(BackupPath(FilePath)) || File.Exists(FilePath+".bak");
        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        public static bool Exists => TryReadSlot(out _);

        // 기본 기록과 백업을 순서대로 살펴 읽을 수 있는 첫 기록을 선택한다.
        private static bool TryReadSlot(out CampaignRecord data)
        {
            string path=FilePath;
            // | TryRead(BackupPath(path),out data)|앞의 파일을 유효하게 읽으면 뒤 파일을 검사하지 않는다. 기본 파일을 못 읽었을 때만 백업 순서로 넘어간다.
            return TryRead(path,out data) || TryRead(BackupPath(path),out data) || TryRead(path+".bak",out data);
        }

        // 저장을 읽을 수 있으면 복구하고, 유효한 진행 기록이 없으면 새 진행 기록을 돌려준다.
        public static CampaignRecord Read()
        {
            // 'TryReadSlot(out var record)'이 성립할 때 이 분기의 처리를 실행한다.
            if (TryReadSlot(out var record)) return record;
            return new CampaignRecord { spiritMask=0 };
        }

        // JSON을 읽고 필요한 필드·버전·내용을 검사하며 호환 처리를 적용한다.
        private static bool TryRead(string path, out CampaignRecord record)
        {
            // 진행 저장 처리에 사용할 record의 상태를 갱신한다.
            record = null;
            // '!File.Exists(path)'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if (!File.Exists(path)) return false;
            // 실패할 수 있는 작업과 오류·정리 처리를 연결한다.
            try
            {
                string json = File.ReadAllText(path);
                // Existing campaign-v2 saves predate the explicit version and run ID.
                // '!json.Contains("\"chapter\"") || !json.Contains("\"checkpoint\"") || !json.Contains("\"collected\"") || !json.Co...'이 성립할 때 이 분기의 처리를 실행한다.
                if (!json.Contains("\"chapter\"") || !json.Contains("\"checkpoint\"") ||
                    !json.Contains("\"collected\"") || !json.Contains("\"flags\"") || !json.Contains("\"itemsAtCheckpoint\"")) return false;
                var data = new CampaignRecord { schemaVersion = 2 };
                JsonUtility.FromJsonOverwrite(json, data);
                // Older builds persisted the king's defeat before saving the human epilogue.
                // 'data.chapter==7 && data.flags!=null && (data.flags.Contains("boss7") || data.flags.Contains("crown.unbound"))'이 성립할 때 이 분기의 처리를 실행한다.
                if (data.chapter==7 && data.flags!=null && (data.flags.Contains("boss7") || data.flags.Contains("crown.unbound")))
                {
                    data.Flag("boss7");
                    data.ending=true;
                }
                // 정령이나 속성 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                bool previousAffinity = data.schemaVersion == 2;
                // 식별과 필터 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                bool missingMask = data.spiritMask == -1;
                data.ImportLegacySpirits();
                // 'previousAffinity'이 성립할 때 이 분기의 처리를 실행한다.
                if (previousAffinity) data.schemaVersion = CurrentSchema;
                data.RestoreRetiredCheckpoint();
                // '!data.Valid()'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
                if (!data.Valid()) return false;
                // 'previousAffinity'이 성립할 때 이 분기의 처리를 실행한다.
                if (previousAffinity)
                {
                    bool settled = data.screen == "shop" || data.screen == "result";
                    // 'settled'이 성립할 때 이 분기의 처리를 실행한다.
                    if (settled) data.Flag("settled"+data.chapter);
                    // 소지와 구매 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                    bool earnedFirstGift = data.chapter >= 2 || data.flags.Contains("settled1");
                    // 소지와 구매 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                    bool earnedThirdGift = data.chapter >= 4 || data.flags.Contains("settled3");
                    // 'earnedFirstGift'이 성립할 때 이 분기의 처리를 실행한다.
                    if (earnedFirstGift)
                    {
                        // 'missingMask'이 성립할 때 이 분기의 처리를 실행한다.
                        if (missingMask) data.GrantSpirit(3); // The old earth chapter awarded fire.
                        data.GrantSpirit(CampaignEnemy.WeaknessOf(2));
                    }
                    // 'earnedThirdGift'이 성립할 때 이 분기의 처리를 실행한다.
                    if (earnedThirdGift) data.GrantSpirit(CampaignEnemy.WeaknessOf(4));
                    // 'data.equipped == 0 && data.spiritMask != 0'이 성립할 때 이 분기의 처리를 실행한다.
                    if (data.equipped == 0 && data.spiritMask != 0) data.equipped = data.NextSpirit(0,1);
                }
                // 진행 저장 처리에 사용할 record의 상태를 갱신한다.
                record = data;
                return true;
            }
            // 지정한 종류의 예외를 받아 실패 처리로 이어간다.
            catch (Exception e) when (e is ArgumentException || e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Cannot read campaign save: " + e.Message);
                return false;
            }
        }

        // 진행 기록에 성립해야 할 조건을 확인해 깨진 데이터가 게임에 들어가지 않도록 한다.
        private bool Valid()
        {
            return schemaVersion == CurrentSchema && Guid.TryParseExact(runId, "N", out _) && revision >= 0 &&
                chapter >= 0 && chapter < Checkpoints.Length && (checkpoint==2 || chapter==3 && checkpoint==55 || Array.IndexOf(Checkpoints[chapter],checkpoint)>=0) &&
                unlocked >= 0 && unlocked <= 6 && spiritMask>=0 && spiritMask<=63 &&
                (equipped==0 ? spiritMask==0 : HasSpirit(equipped)) &&
                wallet >= 0 && earned >= 0 && magnet >= 0 && magnet <= 8 && !float.IsNaN(magnet) &&
                (screen == "" || (chapter > 0 && chapter < 7 && (screen == "result" || screen == "shop"))) &&
                (!ending || chapter == 7) && (!complete || ending) &&
                ValidIds(collected) && ValidIds(flags) && ValidIds(itemsAtCheckpoint);
        }

        // 게임 진행 위치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        public static readonly int[][] Checkpoints = {
            new[]{12}, new[]{61,118}, new[]{53,128}, new[]{71,136},
            new[]{56,146}, new[]{53,136}, new[]{55,145}, new[]{52,100,162}
        };

        // Only positions shipped in earlier campaign-v2 files qualify for migration.
        // 게임 진행 위치 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private static readonly int[][] RetiredCheckpoints = {
            new[]{25}, new[]{84,99,117,124}, new[]{18,90,121}, new[]{55,93,130},
            new[]{94,120,139}, new[]{20,91,113,130}, new[]{21,99,138}, new[]{32,85,134,155}
        };

        // 맵 변경으로 사라진 이전 체크포인트를 현재 위치 규칙에 맞춘다.
        private void RestoreRetiredCheckpoint()
        {
            // 'chapter<0 || chapter>=RetiredCheckpoints.Length || Array.IndexOf(RetiredCheckpoints[chapter],checkpoint)<0'이 성립할 때 이 분기의 처리를 실행한다.
            if(chapter<0 || chapter>=RetiredCheckpoints.Length ||
               Array.IndexOf(RetiredCheckpoints[chapter],checkpoint)<0)return;
            // Keep an earned furnace approach until the old player has finished the
            // vine and its memory. New runs only encounter the standard beyond them.
            // 'chapter==3 && checkpoint==55'이 성립할 때 이 분기의 처리를 실행한다.
            if(chapter==3 && checkpoint==55)
            {
                // 'flags!=null && flags.Contains("3.device.62.used") && flags.Contains("clue3")'이 성립할 때 이 분기의 처리를 실행한다.
                if(flags!=null && flags.Contains("3.device.62.used") && flags.Contains("clue3"))checkpoint=71;
                return;
            }
            // The old last stop already shared a vestibule with the new one. At the
            // furnace and mine entrances a guard must have opened the bridge first.
            bool vestibule = chapter==1 && checkpoint>=117 || chapter==2 && checkpoint==121 ||
                chapter==4 && checkpoint==139 || chapter==6 && checkpoint==138 || chapter==7 && checkpoint==155 ||
                (chapter==3 || chapter==5) && checkpoint==130 && flags!=null && flags.Contains("guard."+chapter+".127");
            var markers=Checkpoints[chapter];
            // 'vestibule'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if(vestibule){checkpoint=markers[markers.Length-1];return;}
            int reached=2;
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach(int marker in markers)
                // 'marker<=checkpoint'이 성립할 때 이 분기의 처리를 실행한다.
                if(marker<=checkpoint)reached=marker;
            // 게임 진행 위치 처리에 사용할 checkpoint의 상태를 갱신한다.
            checkpoint=reached;
        }
        private static bool ValidIds(List<string> ids) =>
            ids != null && !ids.Exists(string.IsNullOrWhiteSpace) && new HashSet<string>(ids).Count == ids.Count;

        // 저장 후보와 플레이 중 읽는 상태가 서로 값을 공유하며 바뀌지 않도록 기록 복사본을 만든다.
        internal CampaignRecord Copy()
        {
            var copy=(CampaignRecord)MemberwiseClone();
            copy.collected=collected==null?null:new List<string>(collected);
            // 식별과 필터 처리에 사용할 copy.flags의 상태를 갱신한다.
            copy.flags=flags==null?null:new List<string>(flags);
            // 게임 진행 위치 처리에 사용할 copy.itemsAtCheckpoint의 상태를 갱신한다.
            copy.itemsAtCheckpoint=itemsAtCheckpoint==null?null:new List<string>(itemsAtCheckpoint);
            return copy;
        }

        // Capture the Unity-dependent path on the game thread. Only an isolated
        // snapshot and filesystem operations reach the worker.
        // 현재 진행 스냅샷을 파일에 쓰는 작업을 백그라운드로 보낸다.
        internal Task<string> WriteInBackground()
        {
            string path=FilePath;
            // 진행 저장 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            var snapshot=Copy();
            return Task.Run(()=>snapshot.WriteSnapshot(path));
        }

        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private static readonly object DiskWriter=new object();
        // 스냅샷을 기록하고 실패한 경우 호출자가 처리할 오류 내용을 돌려준다.
        private string WriteSnapshot(string path)
        {
            lock(DiskWriter)return WriteSaveToDisk(path);
        }

        // 새 데이터를 임시 경로에 쓴다. 검증하기 전까지 기존 진행 파일이 유지된다.
        private void WriteTempSave(string tempPath)
        {
            string json = JsonUtility.ToJson(this);
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            // 범위를 벗어날 때 스트림 등의 리소스가 정리되도록 사용 구간을 지정한다.
            using (var file = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                file.Write(bytes, 0, bytes.Length);
                // 버퍼에 남은 출력까지 기록 대상으로 보낸다.
                file.Flush(true);
            }
        }

        // 임시 저장의 쓰기·읽기 확인을 거친 후 실제 저장 파일을 교체한다.
        private string WriteSaveToDisk(string savePath)
        {
            string tempPath = savePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            // 실패할 수 있는 작업과 오류·정리 처리를 연결한다.
            try
            {
                // '!Valid()'이 성립할 때 이 분기의 처리를 실행한다.
                if (!Valid()) throw new InvalidDataException("진행 기록을 검증할 수 없습니다.");
                Directory.CreateDirectory(Path.GetDirectoryName(savePath));

                WriteTempSave(tempPath);
                // 임시 파일의 실행 ID와 순번이 저장하려던 값과 다르면 기존 파일을 교체하지 않는다.
                if (!MatchesSaveRevision(tempPath))
                    throw new InvalidDataException("새 진행 기록을 확인할 수 없습니다.");

                ReplaceSaveFile(tempPath, savePath);
                return null;
            }
            // 지정한 종류의 예외를 받아 실패 처리로 이어간다.
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException || e is System.Security.SecurityException)
            {
                return e.Message;
            }
            // 성공하거나 예외가 나도 이 구간을 실행해 임시 상태나 리소스를 정리한다.
            finally
            {
                // 실패할 수 있는 작업과 오류·정리 처리를 연결한다.
                try { if (File.Exists(tempPath)) File.Delete(tempPath); }
                // 지정한 종류의 예외를 받아 실패 처리로 이어간다.
                catch (IOException) { }
                // 지정한 종류의 예외를 받아 실패 처리로 이어간다.
                catch (UnauthorizedAccessException) { }
            }
        }

        // 임시 파일을 다시 읽어 실행 식별값과 순번이 방금 쓴 진행 데이터와 일치하는지 검증한다.
        private bool MatchesSaveRevision(string tempPath)
        {
            // '!TryRead(tempPath, out var saved)'이 성립할 때 이 분기의 처리를 실행한다.
            if (!TryRead(tempPath, out var saved))
                return false;

            return saved.runId == runId && saved.revision == revision;
        }

        private static string BackupPath(string path) => Path.ChangeExtension(path, ".bak");

        // 대상 파일의 존재에 맞는 교체·이동을 사용한다. 기존 기록을 교체하는 경우 백업도 남긴다.
        private static void ReplaceSaveFile(string tempPath, string savePath)
        {
            // '!File.Exists(savePath)'이 성립할 때 이 분기의 처리를 실행한다.
            if (!File.Exists(savePath))
            {
                File.Move(tempPath, savePath);
                return;
            }

            string backup = BackupPath(savePath);
            // '!TryRead(savePath, out _)'이 성립할 때 이 분기의 처리를 실행한다.
            if (!TryRead(savePath, out _))
                backup = savePath + ".damaged-" + Guid.NewGuid().ToString("N");
            // 검증된 임시 기록을 기본 저장으로 바꾸고 이전 기록을 백업 위치에 보관한다.
            File.Replace(tempPath, savePath, backup);
        }

        // 동기 저장 결과와 오류를 호출자에게 알린다.
        public bool TryWrite(out string error)
        {
            ImportLegacySpirits();
            // 진행 저장 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            var snapshot=Copy();
            // 진행 저장 처리에 사용할 snapshot.revision의 상태를 갱신한다.
            snapshot.revision++;
            // 실패와 재시도 처리에 사용할 error의 상태를 갱신한다.
            error=snapshot.WriteSnapshot(FilePath);
            // 'error!=null'에 해당하면 기능이 성립할 조건이 아니므로 곧바로 실패로 끝낸다.
            if(error!=null)return false;
            // 진행 저장 처리에 사용할 revision의 상태를 갱신한다.
            revision=snapshot.revision;
            return true;
        }

        public void Write()
        {
            // '!TryWrite(out var error)'이 성립할 때 이 분기의 처리를 실행한다.
            if (!TryWrite(out var error)) throw new IOException(error);
        }

        // 같은 진행 플래그가 목록에 중복 추가되지 않게 한다.
        public void Flag(string key) { if (!flags.Contains(key)) flags.Add(key); }
    }
}
