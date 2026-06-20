using UnityEngine;

namespace UI
{
    public enum GameSpeed { x1, x2, x3 }
    
    public class SpeedButton : MonoBehaviour
    {
        public GameSpeed speed;
        
        public void ChangeSpeed()
        {
            Time.timeScale = (float)speed + 1f;
        }
    }
}