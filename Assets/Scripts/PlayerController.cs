using UnityEngine;
using StealthAI.Grid;

namespace StealthAI.AI
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement")]
        public float moveSpeed = 4f;
        public float crouchSpeed = 2f;
        public bool isCrouching = false;

        [Header("Health")]
        public float maxHealth = 100f;
        public float health = 100f;

        [Header("Stealth")]
        [Tooltip("Player is harder to detect in dark tiles")]
        public float darkStealthBonus = 0.6f; // Reduces enemy view range by this factor

        private CharacterController cc;
        private Camera cam;

        public bool IsInDark => GridManager.Instance != null &&
                                GridManager.Instance.IsDarkTile(transform.position);

        public bool IsDead => health <= 0;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            cam = Camera.main;
        }

        void Update()
        {
            if (IsDead) return;
            HandleInput();
        }

        void HandleInput()
        {
            float h = Input.GetAxis("Horizontal");
            float v = Input.GetAxis("Vertical");

            // Crouch toggle
            if (Input.GetKeyDown(KeyCode.C))
                isCrouching = !isCrouching;

            // Camera-relative movement
            Vector3 camForward = cam != null ? cam.transform.forward : Vector3.forward;
            Vector3 camRight = cam != null ? cam.transform.right : Vector3.right;
            camForward.y = 0; camForward.Normalize();
            camRight.y = 0; camRight.Normalize();

            Vector3 move = (camForward * v + camRight * h).normalized;
            float speed = isCrouching ? crouchSpeed : moveSpeed;

            if (move.sqrMagnitude > 0)
            {
                cc.Move(move * speed * Time.deltaTime);

                // Smooth rotation
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    Quaternion.LookRotation(move),
                    10f * Time.deltaTime);
            }

            // Gravity
            if (!cc.isGrounded)
                cc.Move(Vector3.down * 9.81f * Time.deltaTime);
        }

        public void TakeDamage(float amount)
        {
            if (IsDead) return;
            health -= amount;
            health = Mathf.Max(0, health);

            if (IsDead)
            {
                GameManager.Instance?.OnPlayerDeath();
            }
        }

        public void Heal(float amount)
        {
            health = Mathf.Min(maxHealth, health + amount);
        }
    }
}