using System;
using System.Collections;
using UnityEngine;

namespace Claw
{
    /// <summary>
    /// 지폐 교환기: 천원권을 넣으면 '위잉' 빨아들이고 표시창에 금액이 뜬 뒤, 아래 동전 받이로 코인이 '촤르륵' 떨어진다.
    /// 받이에 떨어진 코인은 잠시 뒤 손님이 집어 간 것으로 보고 사라진다.
    /// </summary>
    public class BillChanger : MonoBehaviour
    {
        [Tooltip("지폐 투입구(앞쪽이 기계 안)")] public Transform billSlot;
        [Tooltip("동전 받이 바닥 가운데")] public Transform tray;
        [Tooltip("LED 숫자 표시창")] public TextMesh display;
        [Tooltip("지폐 투입구 둘레 초록 불빛")] public Renderer slotLight;
        public AudioClip exchangeClip;
        [Range(0f, 1f)] public float volume = 0.9f;

        AudioSource _source;
        Transform _coinPile;
        float _clearDisplayAt;
        public bool Busy { get; private set; }

        void Awake()
        {
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0.9f;
            _source.minDistance = 1f;
            _source.maxDistance = 8f;
            _source.rolloffMode = AudioRolloffMode.Linear;
            SetDisplay("0");
        }

        void SetDisplay(string text)
        {
            if (display != null) display.text = text;
        }

        /// <summary>손이 지폐를 넣는 애니메이션부터 코인이 나올 때까지. 코인이 받이에 떨어지는 순간 coinOut을 부른다.</summary>
        public bool Exchange(CoinHand hand, int price, Action coinOut)
            => Exchange(hand, price, coinOut, 1, null);

        public bool Exchange(CoinHand hand, int price, Action coinOut, int coins, float? duration, ShopPlayHands controls = null)
        {
            if (Busy) return false;
            Busy = true;
            ClearDisplay();
            float? deadline = duration.HasValue ? Time.time + duration.Value : null;
            void Inserted() => StartCoroutine(Process(price, coinOut, coins, deadline));
            if (hand == null || !hand.InsertBill(billSlot, Inserted, controls)) Inserted();
            return true;
        }

        IEnumerator Process(int price, Action coinOut, int coins, float? deadline)
        {
            // 지폐가 들어간 직후: 인식 중(초록 불 깜빡임) → 금액 표시 → 코인 배출
            if (exchangeClip != null) _source.PlayOneShot(exchangeClip, volume);
            float t = 0f;
            while (t < 0.6f && (!deadline.HasValue || Time.time < deadline.Value - 0.18f))
            {
                t += Time.deltaTime;
                if (slotLight != null) slotLight.enabled = Mathf.Repeat(t, 0.16f) < 0.08f;
                yield return null;
            }
            if (slotLight != null) slotLight.enabled = true;
            SetDisplay(price.ToString("N0"));
            float wait = deadline.HasValue ? deadline.Value - Time.time : 0.18f;
            if (wait > 0) yield return new WaitForSeconds(wait);
            DropCoins(coins);
            coinOut?.Invoke();
            if (deadline.HasValue)
            {
                _clearDisplayAt = Time.time + 0.9f;
                Busy = false;
                yield break;
            }
            yield return new WaitForSeconds(0.9f);
            ClearDisplay();
            Busy = false;
        }

        void Update()
        {
            if (_clearDisplayAt > 0 && Time.time >= _clearDisplayAt) ClearDisplay();
        }

        void ClearDisplay()
        {
            _clearDisplayAt = 0;
            SetDisplay("0");
            if (_coinPile != null) _coinPile.gameObject.SetActive(false);
        }

        void DropCoins(int count)
        {
            if (tray == null) return;
            if (_coinPile == null)
            {
                _coinPile = new GameObject("TrayCoin").transform;
                _coinPile.SetParent(tray, false);
            }
            var silver = ClawMaterials.Lit(new Color(0.86f, 0.86f, 0.88f), 0.85f, 1f);
            for (int i = _coinPile.childCount; i < count; i++)
                Shapes.Visual(PrimitiveType.Cylinder, _coinPile, new Vector3(0.01f - i * 0.032f, 0.001f, 0f),
                    new Vector3(0.0265f, 0.001f, 0.0265f), silver, "Coin", Quaternion.Euler(0, 0, 4f));
            _coinPile.gameObject.SetActive(true);
        }
    }
}
