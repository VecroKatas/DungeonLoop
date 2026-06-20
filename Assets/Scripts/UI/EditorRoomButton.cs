using TMPro;
using UnityEngine;

public class EditorRoomButton : MonoBehaviour
{
    public TextMeshProUGUI text;
    public PaletteMode PaletteMode;
    public RoomType RoomType;
    public MonsterData MonsterData;
    public RoomType DisguiseAs = RoomType.Empty; // RoomType.Empty = no disguise
}
