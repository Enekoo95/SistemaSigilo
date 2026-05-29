using UnityEngine;
using UnityEngine.UI;
using TMPro;
using StealthAI.AI;

namespace StealthAI
{
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("References")]
        public PlayerController player;

        [Header("HUD")]
        public TextMeshProUGUI healthText;
        public TextMeshProUGUI stealthStatusText;
        public TextMeshProUGUI alertStatusText;
        public TextMeshProUGUI guard1StateText;
        public TextMeshProUGUI guard2StateText;
        public Image healthBar;
        public Image stealthIndicator;

        [Header("Panels")]
        public GameObject gameOverPanel;
        public GameObject victoryPanel;

        private bool gameOver = false;

        void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);
        }

        void Start()
        {
            if (gameOverPanel) gameOverPanel.SetActive(false);
            if (victoryPanel) victoryPanel.SetActive(false);
        }

        void Update()
        {
            if (gameOver) return;
            UpdateHUD();
        }

        void UpdateHUD()
        {
            if (player == null) return;

            // Health
            float hp = player.health / player.maxHealth;
            if (healthBar) healthBar.fillAmount = hp;
            if (healthText) healthText.text = $"HP: {player.health:0}/{player.maxHealth:0}";

            // Stealth status
            bool inDark = player.IsInDark;
            if (stealthStatusText)
            {
                stealthStatusText.text = inDark ? " OSCURIDAD - DIFÍCIL DE DETECTAR" : " ZONA ILUMINADA";
                stealthStatusText.color = inDark ? new Color(0.4f, 0.4f, 1f) : Color.white;
            }
            if (stealthIndicator)
                stealthIndicator.color = inDark ? new Color(0.2f, 0.2f, 0.8f, 0.8f) : new Color(1f, 1f, 0f, 0.8f);

            // Alert count
            int alertedCount = AlertSystem.Instance?.AlertedGuardCount() ?? 0;
            if (alertStatusText)
            {
                alertStatusText.text = alertedCount > 0
                    ? $" {alertedCount} GUARDIA(S) ALERTADO(S)"
                    : " SIN ALERTAS";
                alertStatusText.color = alertedCount > 0 ? Color.red : Color.green;
            }

            // Guard states
            var guards = AlertSystem.Instance?.GetAllGuards();
            if (guards != null)
            {
                if (guards.Count > 0 && guard1StateText)
                    guard1StateText.text = $"Guardia 1: {guards[0].CurrentState}";
                if (guards.Count > 1 && guard2StateText)
                    guard2StateText.text = $"Guardia 2: {guards[1].CurrentState}";
            }
        }

        public void OnPlayerDeath()
        {
            gameOver = true;
            if (gameOverPanel) gameOverPanel.SetActive(true);
            Debug.Log("[GameManager] GAME OVER");
        }

        public void RestartGame()
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }
    }
}