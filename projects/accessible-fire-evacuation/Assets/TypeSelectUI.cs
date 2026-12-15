// TypeSelectUI.cs 货 颇老 积己
using UnityEngine;

public class TypeSelectUI : MonoBehaviour
{
    public void SelectVisual() => GameManager.Instance.OnTypeSelected(DisabilityType.Visual);
    public void SelectHearing() => GameManager.Instance.OnTypeSelected(DisabilityType.Hearing);
    public void SelectPhysical() => GameManager.Instance.OnTypeSelected(DisabilityType.Physical);
}