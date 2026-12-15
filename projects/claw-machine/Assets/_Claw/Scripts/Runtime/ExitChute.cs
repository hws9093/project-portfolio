using System;
using System.Collections;
using UnityEngine;

namespace Claw
{
    /// <summary>출구 아래 트리거. 인형이 들어오면 성공 처리.</summary>
    [RequireComponent(typeof(Collider))]
    public class ExitChute : MonoBehaviour
    {
        public ClawMachine machine;
        [Tooltip("성공한 인형을 내려놓을 경품 배출구 위치")]
        public Transform prizeTray;

        void OnTriggerEnter(Collider other)
        {
            var prize = other.attachedRigidbody != null ? other.attachedRigidbody.GetComponent<Prize>() : null;
            if (prize == null || prize.Won) return;
            if (machine != null)
            {
                machine.NotifyPrizeWon(prize);
                if (machine.clawAudio != null) machine.clawAudio.PlayDrop();
            }
            Haptics.Play(HapticKind.Drop);
            StartCoroutine(MoveToTray(prize));
        }

        IEnumerator MoveToTray(Prize prize)
        {
            yield return new WaitForSeconds(0.6f);
            if (prize == null || prize.Body.isKinematic) yield break;
            var rb = prize.Body;
            if (prizeTray != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = prizeTray.position;
                prize.transform.position = prizeTray.position;
            }
        }
    }

}
