using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PlayerHUD : MonoBehaviour
{
    [Header("Components")]
    [SerializeField]
    private WeaponBase weapon;              // 현재 정보를 표시할 무기
    [SerializeField]
    private WeaponSwitchingSystem weaponSwitchingSystem;

    [Header("Weapon Base")]
    [SerializeField]
    private TextMeshProUGUI textWeaponName; // 무기 이름
    [SerializeField]
    private Image imageWeaponIcon;          // 무기 아이콘
    [SerializeField]
    private Sprite[] spriteWeaponIcons;     // 무기 아이콘에 사용할 Sprite 배열

    [Header("Ammo")]
    [SerializeField]
    private TextMeshProUGUI textAmmo;       // 현재/최대 탄약 수 Text

    [Header("Magazine")]
    [SerializeField]
    private GameObject magazineUIPrefab;    // 탄창 UI 프리팹
    [SerializeField]
    public Transform magazineParent;        // 탄창 UI가 배치되는 Panel

    [Header("Health")]
    [SerializeField]
    private PlayerHealth playerHealth;       // Player 체력 이벤트를 제공하는 컴포넌트
    [SerializeField]
    private TextMeshProUGUI textHealth;      // 현재/최대 체력 Text
    [SerializeField]
    private Image imageDamageOverlay;        // 피격 시 잠깐 표시할 빨간색 투명 Image
    [SerializeField]
    private float damageOverlayAlpha = 0.45f;
    [SerializeField]
    private float damageOverlayDuration = 0.25f;
    [SerializeField]
    private bool createHealthUIWhenMissing = true;

    private List<GameObject> magazineList;  // 탄창 UI 목록
    private Coroutine damageOverlayCoroutine;

    private void Awake()
    {
        magazineList = new List<GameObject>();
        SetupWeaponSwitchingSystem();

        WeaponBase initialWeapon = weaponSwitchingSystem != null
            ? weaponSwitchingSystem.CurrentWeapon
            : weapon;

        if(initialWeapon == null)
        {
            initialWeapon = weapon;
        }

        SwitchingWeapon(initialWeapon);

        SetupHealth();
    }

    private void Start()
    {
        if(weaponSwitchingSystem != null)
        {
            SwitchingWeapon(weaponSwitchingSystem.CurrentWeapon);
        }
    }

    private void OnDestroy()
    {
        if(weaponSwitchingSystem != null)
        {
            weaponSwitchingSystem.OnWeaponChanged -= SwitchingWeapon;
        }

        UnsubscribeWeaponEvents();

        if(playerHealth != null)
        {
            playerHealth.OnHealthChanged -= UpdateHealthHUD;
            playerHealth.OnDamaged -= PlayDamageOverlay;
        }
    }

    private void SetupWeapon()
    {
        if(textWeaponName != null)
        {
            textWeaponName.text = weapon != null ? weapon.WeaponName.ToString() : "-";
        }

        if(imageWeaponIcon == null) return;

        Sprite weaponIcon = GetWeaponIcon();
        imageWeaponIcon.sprite = weaponIcon;
        imageWeaponIcon.enabled = weaponIcon != null;
        imageWeaponIcon.preserveAspect = true;

        if(weapon != null)
        {
            imageWeaponIcon.rectTransform.sizeDelta = weapon.IconSize;
        }
    }

    private void UpdateAmmoHUD(int currentAmmo, int maxAmmo)
    {
        if(textAmmo == null) return;

        if(weapon == null || weapon.UsesAmmo == false)
        {
            textAmmo.text = "-";
            return;
        }

        textAmmo.text = $"<size=40>{currentAmmo}/</size>{maxAmmo}";
    }

    private void SetupMagazine()
    {
        int maxMagazine = weapon != null && weapon.UsesAmmo
            ? weapon.MaxMagazine
            : 0;

        while(magazineList.Count < maxMagazine && magazineUIPrefab != null && magazineParent != null)
        {
            GameObject clone = Instantiate(magazineUIPrefab);
            clone.transform.SetParent(magazineParent);
            clone.SetActive(false);

            magazineList.Add(clone);
        }

        UpdateMagazineHUD(weapon != null ? weapon.CurrentMagazine : 0);
    }

    private void UpdateMagazineHUD(int currentMagazine)
    {
        if(magazineList == null) return;

        int activeMagazineCount = weapon != null && weapon.UsesAmmo
            ? Mathf.Clamp(currentMagazine, 0, magazineList.Count)
            : 0;
        for(int i = 0; i < magazineList.Count; i++)
        {
            magazineList[i].SetActive(i < activeMagazineCount);
        }
    }

    private void SetupWeaponSwitchingSystem()
    {
        if(weaponSwitchingSystem == null)
        {
            weaponSwitchingSystem = FindObjectOfType<WeaponSwitchingSystem>();
        }

        if(weaponSwitchingSystem != null)
        {
            weaponSwitchingSystem.OnWeaponChanged -= SwitchingWeapon;
            weaponSwitchingSystem.OnWeaponChanged += SwitchingWeapon;
        }
    }

    private void SwitchingWeapon(WeaponBase newWeapon)
    {
        UnsubscribeWeaponEvents();

        weapon = newWeapon;
        SubscribeWeaponEvents();

        SetupWeapon();
        SetupMagazine();
        UpdateAmmoHUD(
            weapon != null ? weapon.CurrentAmmo : 0,
            weapon != null ? weapon.MaxAmmo : 0);
    }

    private Sprite GetWeaponIcon()
    {
        if(weapon == null)
        {
            return null;
        }

        if(weapon.WeaponIcon != null)
        {
            return weapon.WeaponIcon;
        }

        if(spriteWeaponIcons == null || spriteWeaponIcons.Length == 0)
        {
            return null;
        }

        int weaponIconIndex = (int)weapon.WeaponName;
        if(weaponIconIndex >= 0
            && weaponIconIndex < spriteWeaponIcons.Length
            && spriteWeaponIcons[weaponIconIndex] != null)
        {
            return spriteWeaponIcons[weaponIconIndex];
        }

        return spriteWeaponIcons[0];
    }

    private void SubscribeWeaponEvents()
    {
        if(weapon == null) return;

        weapon.onAmmoEvent.RemoveListener(UpdateAmmoHUD);
        weapon.onMagazineEvent.RemoveListener(UpdateMagazineHUD);
        weapon.onAmmoEvent.AddListener(UpdateAmmoHUD);
        weapon.onMagazineEvent.AddListener(UpdateMagazineHUD);
    }

    private void UnsubscribeWeaponEvents()
    {
        if(weapon == null) return;

        weapon.onAmmoEvent.RemoveListener(UpdateAmmoHUD);
        weapon.onMagazineEvent.RemoveListener(UpdateMagazineHUD);
    }

    private void SetupHealth()
    {
        SetupPlayerHealth();
        SetupHealthUIIfMissing();

        SetDamageOverlayAlpha(0);

        if(playerHealth == null) return;

        playerHealth.OnHealthChanged += UpdateHealthHUD;
        playerHealth.OnDamaged += PlayDamageOverlay;
        UpdateHealthHUD(playerHealth.CurrentHealth, playerHealth.MaxHealth);
    }

    private void SetupPlayerHealth()
    {
        if(playerHealth != null) return;

        if(weapon != null)
        {
            playerHealth = weapon.GetComponentInParent<PlayerHealth>();
        }

        if(playerHealth != null) return;

        PlayerController playerController = weapon != null
            ? weapon.GetComponentInParent<PlayerController>()
            : FindObjectOfType<PlayerController>();

        if(playerController != null)
        {
            playerHealth = playerController.GetComponent<PlayerHealth>();
            if(playerHealth == null)
            {
                playerHealth = playerController.gameObject.AddComponent<PlayerHealth>();
            }
        }
    }

    private void SetupHealthUIIfMissing()
    {
        if(createHealthUIWhenMissing == false) return;

        Transform canvasTransform = GetCanvasTransform();
        if(canvasTransform == null) return;

        if(textHealth == null)
        {
            textHealth = CreateHealthText(canvasTransform);
        }

        SetupHealthTextStyle();

        if(imageDamageOverlay == null)
        {
            imageDamageOverlay = CreateDamageOverlay(canvasTransform);
        }
    }

    private Transform GetCanvasTransform()
    {
        Canvas canvas = null;

        if(textAmmo != null)
        {
            canvas = textAmmo.GetComponentInParent<Canvas>();
        }

        if(canvas == null && magazineParent != null)
        {
            canvas = magazineParent.GetComponentInParent<Canvas>();
        }

        if(canvas == null)
        {
            canvas = FindObjectOfType<Canvas>();
        }

        return canvas != null ? canvas.transform : null;
    }

    private TextMeshProUGUI CreateHealthText(Transform canvasTransform)
    {
        GameObject textObject = new GameObject("TextHealth");
        textObject.transform.SetParent(canvasTransform, false);

        TextMeshProUGUI healthText = textObject.AddComponent<TextMeshProUGUI>();
        healthText.raycastTarget = false;

        return healthText;
    }

    private void SetupHealthTextStyle()
    {
        if(textHealth == null) return;

        textHealth.fontSize = 40;
        textHealth.alignment = TextAlignmentOptions.Left;
        textHealth.color = Color.black;
        textHealth.raycastTarget = false;

        RectTransform rectTransform = textHealth.rectTransform;
        rectTransform.anchorMin = new Vector2(0, 0);
        rectTransform.anchorMax = new Vector2(0, 0);
        rectTransform.pivot = new Vector2(0, 0);
        rectTransform.anchoredPosition = new Vector2(20, 20);
        rectTransform.sizeDelta = new Vector2(260, 60);
    }

    private Image CreateDamageOverlay(Transform canvasTransform)
    {
        GameObject overlayObject = new GameObject("ImageDamageOverlay");
        overlayObject.transform.SetParent(canvasTransform, false);

        Image overlayImage = overlayObject.AddComponent<Image>();
        overlayImage.color = new Color(1, 0, 0, 0);
        overlayImage.raycastTarget = false;

        RectTransform rectTransform = overlayImage.rectTransform;
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
        rectTransform.anchoredPosition = Vector2.zero;
        rectTransform.sizeDelta = Vector2.zero;

        overlayObject.transform.SetAsLastSibling();

        return overlayImage;
    }

    private void UpdateHealthHUD(int currentHealth, int maxHealth)
    {
        if(textHealth == null) return;

        textHealth.text = $"HP {currentHealth}/{maxHealth}";
    }

    private void PlayDamageOverlay(int damage)
    {
        if(imageDamageOverlay == null) return;

        if(damageOverlayCoroutine != null)
        {
            StopCoroutine(damageOverlayCoroutine);
        }

        damageOverlayCoroutine = StartCoroutine(DamageOverlayEffect());
    }

    private IEnumerator DamageOverlayEffect()
    {
        float current = 0;
        float duration = Mathf.Max(0.01f, damageOverlayDuration);

        while(current < duration)
        {
            current += Time.deltaTime;
            float percent = current / duration;
            SetDamageOverlayAlpha(Mathf.Lerp(damageOverlayAlpha, 0, percent));

            yield return null;
        }

        SetDamageOverlayAlpha(0);
        damageOverlayCoroutine = null;
    }

    private void SetDamageOverlayAlpha(float alpha)
    {
        if(imageDamageOverlay == null) return;

        Color color = imageDamageOverlay.color;
        color.a = Mathf.Clamp01(alpha);
        imageDamageOverlay.color = color;
    }

    private void OnValidate()
    {
        damageOverlayAlpha = Mathf.Clamp01(damageOverlayAlpha);
        damageOverlayDuration = Mathf.Max(0.01f, damageOverlayDuration);
    }
}
