using UnityEngine;
using UnityEngine.SceneManagement;

namespace StealthAI
{
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        private bool gameOver = false;

        private void Awake()
        {
            if (Instance == null)
                Instance = this;
            else
                Destroy(gameObject);
        }

        public void OnPlayerDeath()
        {
            if (gameOver)
                return;

            gameOver = true;

            Debug.Log("[GameManager] GAME OVER");

            Time.timeScale = 0f;
        }

        public void RestartGame()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}