// 무기마다 필요한 설정값을 하나의 구조체로 묶어 관리한다.
// 새 무기를 추가하거나 설정을 변경할 때 구조를 쉽게 확장할 수 있다.

public enum WeaponName
{
    AssaultRifle = 0,
    Revolver,
    Knife,
    Grenade
}

[System.Serializable]
public struct WeaponSetting
{
    public WeaponName weaponName;   // 무기 이름
    public int currentMagazine;     // 현재 탄창 수
    public int maxMagazine;         // 최대 탄창 수
    public int currentAmmo;         // 현재 탄약 수
    public int maxAmmo;             // 최대 탄약 수
    public float attackRate;        // 공격 속도
    public float attackDistance;    // 공격 사거리
    public bool isAutomaticAttack;  // 연속 공격 여부
}
