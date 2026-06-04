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

        [Header("Stealth")]
        public bool isCrouching = false;

        [Header("Health")]
        public float maxHealth = 100f;
        public float health = 100f;

        private CharacterController cc;
        private Camera cam;

        public bool IsDead => health <= 0;

        public bool IsInDark =>
            GridManager.Instance != null &&
            GridManager.Instance.IsDarkTile(transform.position);

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            cam = Camera.main;
        }

        void Update()
        {
            if (IsDead) return;

            Move();
        }

        void Move()
        {
            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");

            if (Input.GetKeyDown(KeyCode.C))
                isCrouching = !isCrouching;

            Vector3 camForward = cam.transform.forward;
            Vector3 camRight = cam.transform.right;

            camForward.y = 0;
            camRight.y = 0;

            camForward.Normalize();
            camRight.Normalize();

            Vector3 move = (camForward * v + camRight * h).normalized;

            float speed = isCrouching ? crouchSpeed : moveSpeed;

            cc.Move(move * speed * Time.deltaTime);

            if (move.sqrMagnitude > 0.01f)
            {
                Quaternion rot = Quaternion.LookRotation(move);

                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    rot,
                    12f * Time.deltaTime);
            }

            if (!cc.isGrounded)
            {
                cc.Move(Vector3.down * 9.81f * Time.deltaTime);
            }
        }

        public void TakeDamage(float amount)
        {
            if (IsDead) return;

            health -= amount;
            health = Mathf.Clamp(health, 0, maxHealth);

            if (health <= 0)
            {
                GameManager.Instance?.OnPlayerDeath();
            }
        }
    }
}