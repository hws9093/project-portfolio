using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Casing : MonoBehaviour
{
    [SerializeField]
    private float deactiveTime = 5.0f;  // 탄피가 생성된 후 자동 비활성화되는 시간
    [SerializeField]
    private float casingSpin = 1.0f;    // 탄피 회전 속도 범위
    [SerializeField]
    private AudioClip[] audioClips;     // 탄피가 충돌할 때 재생할 사운드 목록

    private Rigidbody rigidbody3D;
    private AudioSource audioSource;
    private MemoryPool memoryPool;

    private void Awake()
    {
        rigidbody3D = GetComponent<Rigidbody>();
        audioSource = GetComponent<AudioSource>();
    }

    public void Setup(MemoryPool pool, Vector3 direction)
    {
        memoryPool = pool;

        // 탄피의 이동 속도와 회전 속도를 설정한다.
        rigidbody3D.velocity = new Vector3(direction.x, 1.0f, direction.z);
        rigidbody3D.angularVelocity = new Vector3(Random.Range(-casingSpin, casingSpin), Random.Range(-casingSpin, casingSpin), Random.Range(-casingSpin, casingSpin));

        // 일정 시간이 지나면 탄피를 자동 비활성화한다.
        StartCoroutine("DeactivateAfterTime");
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (audioSource == null || audioClips == null || audioClips.Length == 0) return;

        int index=Random.Range(0, audioClips.Length);
        if (audioClips[index] == null) return;

        audioSource.clip = audioClips[index];
        audioSource.Play();
    }

    private IEnumerator DeactivateAfterTime()
    {
        yield return new WaitForSeconds(deactiveTime);

        memoryPool.DeactivatePoolItem(this.gameObject);
    }
}
