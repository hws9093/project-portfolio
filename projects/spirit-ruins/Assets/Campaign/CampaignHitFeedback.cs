// 면접 공부 · 파편과 피해 숫자 이펙트를 재사용하고 서로 겹치지 않도록 배치한다.
// System.Collections.Generic의 타입을 전체 이름 없이 사용한다.
using System.Collections.Generic;
// UnityEngine의 타입을 전체 이름 없이 사용한다.
using UnityEngine;

// 프로젝트 타입을 같은 이름의 다른 라이브러리 코드와 구분한다.
namespace SpiritRuins.Campaign
{
    // partial로 나뉜 파일들이 컴파일 시 하나의 클래스로 합쳐진다.
    public partial class CampaignStage
    {
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private readonly List<CampaignHitFeedback> hitEffectPool = new List<CampaignHitFeedback>();
        // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float hitKickUntil;
        // 접촉이나 명중 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float hitKickSide;
        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        private const float HitKickDuration = .085f;

        // 꺼져 있는 타격 효과를 찾아 재사용하고, 여분이 없을 때 새로 추가한다. 같은 대상의 기존 숫자 위치도 정리한다.
        internal void ShowDamage(Component target, int amount, Vector2 contact, Vector2 numberPosition)
        {
            // 'amount <= 0'일 때 뒤쪽 갱신을 건너뛰고 현재 호출을 끝낸다.
            if (amount <= 0) return;
            // 시각 효과 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            CampaignHitFeedback effectToPlay = null;
            // 'follow'이 성립할 때 이 분기의 처리를 실행한다.
            if (follow) numberPosition.y = Mathf.Min(numberPosition.y, follow.transform.position.y + follow.orthographicSize - 2.2f);
            // 현재 후보와 결과를 구분해서 처리하기 위해 컬렉션을 하나씩 순회한다.
            foreach (var effect in hitEffectPool)
            {
                // 표시를 끝내 비활성화된 기존 이펙트를 고른다. 한 타격마다 새 객체를 만들 필요가 없다.
                if (!effect.gameObject.activeSelf) effectToPlay = effect;
                else if (effect.Target == target) effect.MakeRoomAbove(numberPosition.y + 1.5f);
            }
            // '!effectToPlay'이 성립할 때 이 분기의 처리를 실행한다.
            if (!effectToPlay)
            {
                // 시각 효과 처리에 사용할 effectToPlay의 상태를 갱신한다.
                effectToPlay = new GameObject("Hit feedback").AddComponent<CampaignHitFeedback>();
                effectToPlay.transform.SetParent(transform, false);
                // 새로 만든 객체도 이후 타격에서 꺼내 쓸 수 있도록 목록에 넣는다.
                hitEffectPool.Add(effectToPlay);
            }
            // 접촉이나 명중 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float hitDirection = contact.x >= body.position.x ? 1f : -1f;
            effectToPlay.Play(target, amount, contact, numberPosition, hitDirection);
            // 'SpiritRuins.Title.TitleSession.ScreenShake'이 성립할 때 이 분기의 처리를 실행한다.
            if (SpiritRuins.Title.TitleSession.ScreenShake)
            {
                // 접촉이나 명중 처리에 사용할 hitKickSide의 상태를 갱신한다.
                hitKickSide = hitDirection;
                // 타이밍 처리에 사용할 hitKickUntil의 상태를 갱신한다.
                hitKickUntil = Time.time + HitKickDuration;
            }
        }
    }

    // GameObject에 붙이며 Unity가 정해진 시점에 이 클래스의 메서드를 호출한다.
    public sealed class CampaignHitFeedback : MonoBehaviour
    {
        // 여러 곳에서 기준을 일관되게 적용하도록 고정값에 이름을 붙인다.
        private const float Lifetime = .67f;
        private static Sprite[] glyphs;
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private readonly List<SpriteRenderer> digits = new List<SpriteRenderer>();
        private SpriteRenderer spark;
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private readonly SpriteRenderer[] chips = new SpriteRenderer[5];
        // 초기화한 저장 공간을 재사용한다. readonly는 이 필드에 다른 객체를 다시 대입하는 것을 막는다.
        private readonly Vector2[] chipVelocity = new Vector2[5];
        // 시각 효과 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private static Sprite chipSprite;
        // 시각 효과 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private Vector2 chipOrigin;
        private int burstIndex;
        private Vector2 origin;
        // 타이밍 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private float elapsed;
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal Component Target { get; private set; }
        // 외부에서는 읽을 수 있고 쓰기는 내부에서만 하도록 상태 변경 위치를 제한한다.
        internal int Amount { get; private set; }
        // 같은 대상에 겹칠 수 있는 이전 숫자를 위로 보내 읽을 공간을 만든다.
        internal void MakeRoomAbove(float minimumY)
        {
            origin.y = Mathf.Max(origin.y + 1.05f, minimumY);
            PositionDigits(digitCount, elapsed / Lifetime);
        }

        private SpriteRenderer Part(string label, int order)
        {
            var part = new GameObject(label).AddComponent<SpriteRenderer>();
            part.transform.SetParent(transform, false);
            part.sortingOrder = order;
            return part;
        }

        // 재사용하는 효과에 타격 위치, 피해 값, 방향, 시작 시간을 새로 설정한다.
        internal void Play(Component target, int amount, Vector2 contact, Vector2 above, float side)
        {
            // 'glyphs == null'이 성립할 때 이 분기의 처리를 실행한다.
            if (glyphs == null)
            {
                var atlas = Resources.Load<Texture2D>("ImpactGlyphs");
                glyphs = new Sprite[11];
                // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
                for (int i = 0; i < glyphs.Length; i++)
                    glyphs[i] = Sprite.Create(atlas, new Rect(i * 11, 0, 11, 13), new Vector2(.5f,.5f),
                        16, 0, SpriteMeshType.FullRect);
                // 시각 효과 처리에 사용할 chipSprite의 상태를 갱신한다.
                chipSprite = CreateChip();
            }
            // 대상 처리에 사용할 Target의 상태를 갱신한다.
            Target = target;
            Amount = amount;
            // 타이밍 처리에 사용할 elapsed의 상태를 갱신한다.
            elapsed = 0;
            origin = above + Vector2.up * .30f;
            // GameObject의 활성 상태를 바꿔 표시와 컴포넌트 동작을 갱신한다.
            gameObject.SetActive(true);
            // '!spark'이 성립할 때 이 분기의 처리를 실행한다.
            if (!spark) spark = Part("Impact flash", 12);
            // 화면 표현 처리에 사용할 spark.sprite의 상태를 갱신한다.
            spark.sprite = glyphs[10];
            // 위치 또는 방향 처리에 사용할 spark.transform.position의 상태를 갱신한다.
            spark.transform.position = contact;
            // 화면 표현 처리에 사용할 spark.transform.localScale의 상태를 갱신한다.
            spark.transform.localScale = Vector3.one * 1.25f;
            spark.enabled = true;
            // 시각 효과 처리에 사용할 chipOrigin의 상태를 갱신한다.
            chipOrigin = contact;
            burstIndex = (burstIndex + 1) % 5;
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for (int i = 0; i < chips.Length; i++)
            {
                // '!chips[i]'이 성립할 때 이 분기의 처리를 실행한다.
                if (!chips[i]) chips[i] = Part("Impact chip", 16);
                // 시각 효과 처리에 사용할 chips[i].sprite의 상태를 갱신한다.
                chips[i].sprite = chipSprite;
                // 시각 효과 처리에 사용할 chips[i].transform.localScale의 상태를 갱신한다.
                chips[i].transform.localScale = Vector3.one * (i % 2 == 0 ? 1f : .76f);
                float speed = 4.6f + ((i + burstIndex) % 3) * .7f;
                // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                float angle = (18f + i * 32f + burstIndex * 2f) * Mathf.Deg2Rad;
                // 속도 처리에 사용할 chipVelocity[i]의 상태를 갱신한다.
                chipVelocity[i] = new Vector2(side * Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
            }
            PositionChips();
            string value = amount.ToString(System.Globalization.CultureInfo.InvariantCulture);
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for (int i = 0; i < value.Length; i++)
            {
                // 'i == digits.Count'이 성립할 때 이 분기의 처리를 실행한다.
                if (i == digits.Count) digits.Add(Part("Damage digit", 21));
                // 시각 효과 처리에 사용할 digits[i].sprite의 상태를 갱신한다.
                digits[i].sprite = glyphs[value[i] - '0'];
            }
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for (int i = 0; i < digits.Count; i++) digits[i].enabled = i < value.Length;
            PositionDigits(value.Length, 0);
        }

        // 시각 효과 관련 상태를 필드에 두어 다음 호출과 프레임에서도 읽는다.
        private int digitCount;
        private static Sprite CreateChip()
        {
            // A chipped corner, a lit edge and a dark underside stay legible against both soil and sky.
            var texture = new Texture2D(5, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            Color32 clear = default, edge = new Color32(55, 41, 48, 255), ochre = new Color32(211, 151, 86, 255),
                ivory = new Color32(255, 239, 192, 255);
            texture.SetPixels32(new[] {
                clear, edge, edge, clear, clear,
                edge, ochre, ochre, edge, clear,
                clear, ivory, ivory, ochre, edge,
                clear, clear, ivory, edge, clear
            });
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, 5, 4), Vector2.one * .5f, 16, 0, SpriteMeshType.FullRect);
        }

        // 경과 시간에 맞춰 타격 파편 위치를 갱신한다.
        private void PositionChips()
        {
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for (int i = 0; i < chips.Length; i++)
            {
                // 시각 효과 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                var chip = chips[i];
                // 시각 효과 처리에 사용할 chip.enabled의 상태를 갱신한다.
                chip.enabled = elapsed < .34f + i * .028f;
                // '!chip.enabled'에 해당하는 후보를 제외하고 다음 후보로 간다.
                if (!chip.enabled) continue;
                // 속도 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
                Vector2 velocity = chipVelocity[i];
                // 시각 효과 처리에 사용할 chip.transform.position의 상태를 갱신한다.
                chip.transform.position = chipOrigin + velocity * (.055f + elapsed) + Vector2.down * (9f * elapsed * elapsed);
                float spin = (i % 2 == 0 ? 280f : -320f) * elapsed;
                // 시각 효과 처리에 사용할 chip.transform.rotation의 상태를 갱신한다.
                chip.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Round((i * 33f + spin) / 30f) * 30f);
            }
        }
        // 숫자를 구성하는 그림을 나란히 놓아 피해량이 읽히도록 표시한다.
        private void PositionDigits(int count, float t)
        {
            // 시각 효과 처리에 사용할 digitCount의 상태를 갱신한다.
            digitCount = count;
            // 화면 표현 계산에 쓸 중간값이나 참조를 현재 호출에 보관한다.
            float scale = 1 + .18f * Mathf.Clamp01(1 - t * 6);
            var tint = new Color(1, 1, 1, 1 - Mathf.InverseLerp(.66f, 1, t));
            // 개수나 순서, 인덱스가 필요한 처리이므로 지정한 범위에서 반복한다.
            for (int i = 0; i < count; i++)
            {
                // 시각 효과 처리에 사용할 digits[i].transform.position의 상태를 갱신한다.
                digits[i].transform.position = origin + new Vector2((i - (count - 1) * .5f) * .43f * scale,
                    .70f * (1 - (1 - t) * (1 - t)));
                // 시각 효과 처리에 사용할 digits[i].transform.localScale의 상태를 갱신한다.
                digits[i].transform.localScale = Vector3.one * scale;
                // 시각 효과 처리에 사용할 digits[i].color의 상태를 갱신한다.
                digits[i].color = tint;
            }
        }

        // 이펙트 수명 동안 표시를 갱신하고 끝나면 비활성화해 다시 쓸 수 있게 한다.
        private void Update()
        {
            // 타이밍 처리에 사용할 elapsed의 상태를 갱신한다.
            elapsed += Time.deltaTime;
            // 'elapsed >= Lifetime'이 성립할 때 이 분기의 처리를 실행한다.
            if (elapsed >= Lifetime)
            {
                // 대상 처리에 사용할 Target의 상태를 갱신한다.
                Target = null;
                // GameObject의 활성 상태를 바꿔 표시와 컴포넌트 동작을 갱신한다.
                gameObject.SetActive(false);
                return;
            }
            spark.enabled = elapsed < .16f;
            // 'spark.enabled'이 성립할 때 이 분기의 처리를 실행한다.
            if (spark.enabled) spark.transform.localScale = Vector3.one * (1.25f + elapsed * 3);
            PositionChips();
            PositionDigits(digitCount, elapsed / Lifetime);
        }
    }
}
