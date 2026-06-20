using UnityEngine;

public class VisibilityToggler : MonoBehaviour
{
    public void ToggleVisibility(GameObject go)
    {
        go.SetActive(!go.activeSelf);
    }
}
