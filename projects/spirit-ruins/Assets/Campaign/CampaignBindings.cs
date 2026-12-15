// 면접 공부 · 행동별 키를 정의하고 설정을 읽고 저장한다. 입력 쪽에서는 Get을, 설정 쪽에서는 변경 검사를 먼저 본다.
// System의 타입을 전체 이름 없이 사용한다.
using System;
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // 가능한 상태나 분류에 이름을 붙여 조건문의 의미를 드러낸다.
    internal enum CampaignAction
    {
        Left, Right, AimUp, AimDown, Jump, Attack, Skill, PreviousSpirit, NextSpirit, Interact, UseVessel, UseSeed
    }

    // 객체를 생성하지 않고 클래스 이름으로 공통 기능을 사용한다.
    internal static class CampaignBindings
    {
        internal static readonly (string Label, KeyCode Primary, KeyCode Alternate)[] Defaults =
        {
            ("왼쪽 이동", KeyCode.LeftArrow, KeyCode.A),
            ("오른쪽 이동", KeyCode.RightArrow, KeyCode.D),
            ("위 조준", KeyCode.UpArrow, KeyCode.W),
            ("아래 조준", KeyCode.DownArrow, KeyCode.S),
            ("점프 · 찍기", KeyCode.Space, KeyCode.None),
            ("베기", KeyCode.Mouse0, KeyCode.Z),
            ("정령 기술", KeyCode.X, KeyCode.Mouse1),
            ("이전 정령", KeyCode.Q, KeyCode.None),
            ("다음 정령", KeyCode.E, KeyCode.None),
            ("조사", KeyCode.F, KeyCode.None),
            ("생명 그릇 사용", KeyCode.Alpha1, KeyCode.None),
            ("스프링 씨앗 사용", KeyCode.Alpha2, KeyCode.None)
        };

        // 대상 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        internal static readonly KeyCode[] Candidates = Array.FindAll(
            (KeyCode[])Enum.GetValues(typeof(KeyCode)),
            key => key != KeyCode.None && (int)key <= (int)KeyCode.Mouse6);

        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        private const string Preference = "SpiritRuins.Controls.v1";
        // 진행 저장 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private static KeyCode[] saved, audit;

        private static bool IsAudit
        {
            get
            {
#if UNITY_EDITOR || CAMPAIGN_PLAYER_QA
                return CampaignInput.Replay;
#else
                return false;
#endif
            }
        }

        // 호출자가 값을 읽는 시점에 오른쪽 식을 계산해 전달한다.
        private static KeyCode[] Current => IsAudit ? (audit ?? (audit = Load("Audit." + Preference))) :
                                                      (saved ?? (saved = Load(Preference)));

        // 저장된 설정이 없을 때 사용할 행동별 기본 키를 정의한다.
        private static KeyCode[] DefaultKeys()
        {
            // 식별과 필터 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            var keys = new KeyCode[Defaults.Length * 2];
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for (int i = 0; i < Defaults.Length; i++)
            {
                keys[i * 2] = Defaults[i].Primary;
                keys[i * 2 + 1] = Defaults[i].Alternate;
            }
            return keys;
        }

        // 기본 매핑을 출발점으로 삼아 이전에 저장한 사용자 설정을 반영한다.
        private static KeyCode[] Load(string preference)
        {
            var fields = PlayerPrefs.GetString(preference).Split(',');
            // 식별과 필터 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            var keys = DefaultKeys();
            // 판정 크기 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            int legacyLength = (int)CampaignAction.UseVessel * 2;
            // 'fields.Length != keys.Length && fields.Length != legacyLength'이 성립할 때 이 분기의 처리를 실행한다.
            if (fields.Length != keys.Length && fields.Length != legacyLength) return keys;
            var loaded = new KeyCode[keys.Length];
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for (int i = 0; i < fields.Length; i++)
            {
                // '!int.TryParse(fields[i], out int value)'이 성립할 때 이 분기의 처리를 실행한다.
                if (!int.TryParse(fields[i], out int value)) return keys;
                // 식별과 필터 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                var key = (KeyCode)value;
                // 'i % 2 == 1 && key == KeyCode.None'에 해당하는 후보를 제외하고 다음 후보로 간다.
                if (i % 2 == 1 && key == KeyCode.None) continue;
                // '!CanBind(key) || Array.IndexOf(loaded, key, 0, i) >= 0'이 성립할 때 이 분기의 처리를 실행한다.
                if (!CanBind(key) || Array.IndexOf(loaded, key, 0, i) >= 0) return keys;
                loaded[i] = key;
            }
            // Older profiles may already use 1 or 2. Keep their assignments and choose a free shortcut.
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for (int i = fields.Length; i < loaded.Length; i += 2)
            {
                // 대상 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                KeyCode candidate = keys[i];
                // 'Array.IndexOf(loaded, candidate) >= 0'이 성립할 때 이 분기의 처리를 실행한다.
                if (Array.IndexOf(loaded, candidate) >= 0)
                {
                    // 대상 처리에 사용할 candidate의 상태를 갱신한다.
                    candidate = KeyCode.Alpha3;
                    // 조건이 유지되는 동안 반복하고 조건이 끝나면 다음 단계로 넘어간다.
                    while (Array.IndexOf(loaded, candidate) >= 0 || !CanBind(candidate))
                        // 대상 처리에 사용할 candidate의 상태를 갱신한다.
                        candidate = (KeyCode)((int)candidate + 1);
                }
                loaded[i] = candidate;
            }
            return loaded;
        }

        // 행동과 슬롯을 키에 매핑해 입력 코드가 물리 키를 하드코딩하지 않게 한다.
        internal static KeyCode Get(CampaignAction action, int slot = 0) => Current[(int)action * 2 + slot];
        // 키를 새로 지정해도 되는지 확인한다. 설정 UI와 실제 변경에서 같은 규칙을 이용할 수 있다.
        internal static bool CanBind(KeyCode key) => key != KeyCode.Escape && key != KeyCode.Return &&
            key != KeyCode.KeypadEnter && Array.IndexOf(Candidates, key) >= 0;

        // 검사한 키를 지정하고 이후 실행에서도 설정을 쓸 수 있도록 처리한다.
        internal static bool Set(CampaignAction action, int slot, KeyCode key, out string detail)
        {
            detail = "";
            int index = (int)action * 2 + slot;
            // 식별과 필터 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            var keys = Current;
            // 'key == keys[index]'을 충족하면 다른 후보를 검사할 필요 없이 성공을 알린다.
            if (key == keys[index]) return true;
            // 'key != KeyCode.None && !CanBind(key)'이 성립할 때 이 분기의 처리를 실행한다.
            if (key != KeyCode.None && !CanBind(key))
            {
                detail = "Esc와 Enter는 메뉴에서 사용합니다.";
                return false;
            }
            // 'key == KeyCode.None && slot == 0'이 성립할 때 이 분기의 처리를 실행한다.
            if (key == KeyCode.None && slot == 0)
            {
                detail = "기본 키는 비워 둘 수 없습니다.";
                return false;
            }
            // Swap existing assignments so that a common left/right hand switch needs one edit.
            int occupied = key == KeyCode.None ? -1 : Array.IndexOf(keys, key);
            // 'occupied >= 0 && occupied % 2 == 0 && keys[index] == KeyCode.None'이 성립할 때 이 분기의 처리를 실행한다.
            if (occupied >= 0 && occupied % 2 == 0 && keys[index] == KeyCode.None)
            {
                detail = Defaults[occupied / 2].Label + "의 기본 키입니다.";
                return false;
            }
            // 'occupied >= 0'이 성립할 때 이 분기의 처리를 실행한다.
            if (occupied >= 0) keys[occupied] = keys[index];
            // 식별과 필터 처리에 사용할 keys[index]의 상태를 갱신한다.
            keys[index] = key;
            Store(keys);
            return true;
        }

        // 사용자 지정값을 기본값으로 복귀한다.
        internal static void Reset()
        {
            // 식별과 필터 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            var keys = DefaultKeys();
            // 'IsAudit'이 성립할 때 이 분기의 처리를 실행한다.
            if (IsAudit) audit = keys;
            else saved = keys;
            Store(keys);
        }

        // 현재 매핑을 설정 저장소에 기록한다.
        private static void Store(KeyCode[] keys)
        {
            string preference = IsAudit ? "Audit." + Preference : Preference;
            PlayerPrefs.SetString(preference, string.Join(",", Array.ConvertAll(keys, key => (int)key)));
            PlayerPrefs.Save();
        }

        // 키나 행동에 사용자에게 보여줄 이름을 만든다.
        internal static string Label(CampaignAction action, int slot = 0) => Label(Get(action, slot));
        // 키나 행동에 사용자에게 보여줄 이름을 만든다.
        private static string Label(KeyCode key)
        {
            // 하나의 상태나 종류에 따라 여러 동작 중 현재 경우를 고른다.
            switch (key)
            {
                case KeyCode.None: return "—";
                case KeyCode.Mouse0: return "좌클릭";
                case KeyCode.Mouse1: return "우클릭";
                case KeyCode.Mouse2: return "휠 클릭";
                case KeyCode.LeftArrow: return "←";
                case KeyCode.RightArrow: return "→";
                case KeyCode.UpArrow: return "↑";
                case KeyCode.DownArrow: return "↓";
                case KeyCode.LeftShift: return "왼쪽 Shift";
                case KeyCode.RightShift: return "오른쪽 Shift";
                case KeyCode.LeftControl: return "왼쪽 Ctrl";
                case KeyCode.RightControl: return "오른쪽 Ctrl";
                default:
                    string name = key.ToString();
                    return name.StartsWith("Alpha", StringComparison.Ordinal) ? name.Substring(5) : name;
            }
        }
    }
}
