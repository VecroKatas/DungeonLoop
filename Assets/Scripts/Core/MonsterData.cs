using UnityEngine;

[CreateAssetMenu(fileName = "NewMonster", menuName = "DungeonLoop/MonsterData")]
public class MonsterData : ScriptableObject
{
    [Header("Identity")]
    public string monsterName;
    public Color displayColor = Color.red;

    [Header("Stats")]
    public float maxHp = 30f;
    public float atk = 8f;
    public float def = 1f;
    public float spd = 1.5f;   // attacks per second
    public int terror = 5;     // Fear added to hero on encounter start

    [Header("Economy")]
    public int dreadCost = 1;
}
