using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    public class ToggleDungeonButton : MonoBehaviour
    {
        private DungeonStateManager dsm;
        private Button closeDungeonButton;
        private TextMeshProUGUI closeDungeonLabel;

        private void Awake()
        {
            dsm = GameManager.Instance?.DungeonState;
            closeDungeonButton = GetComponent<Button>();
            closeDungeonLabel = GetComponentInChildren<TextMeshProUGUI>();

            GameManager.OnWaveStarted += OnWaveStarted;
            GameManager.OnHeroDied += OnHeroResolved;
            GameManager.OnHeroFled += OnHeroResolved;

            UpdateState();
            
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            GameManager.OnWaveStarted -= OnWaveStarted;
            GameManager.OnHeroDied -= OnHeroResolved;
            GameManager.OnHeroFled -= OnHeroResolved;
        }

        private void OnWaveStarted(int _)
        {
            if (closeDungeonButton != null)
                closeDungeonButton.interactable = false;
        }

        private void OnHeroResolved(HeroController _)
        {
            if (closeDungeonButton != null)
                closeDungeonButton.interactable = true;
            UpdateState();
        }

        public void CloseDungeon()
        {
            if (dsm.Mode == DungeonMode.Open)
                dsm.TryCloseDungeon();
            else
                dsm.OpenDungeon();

            UpdateState();
        }

        private void UpdateState()
        {
            if (dsm == null) return;
            bool isOpen = dsm.Mode == DungeonMode.Open;
            closeDungeonLabel.text = isOpen ? "Close Dungeon" : "Open Dungeon";
        }
    }
}
