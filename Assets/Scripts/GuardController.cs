using System.Collections.Generic;
using UnityEngine;
using StealthAI.Grid;

namespace StealthAI.AI
{
    public enum GuardState { Patrol, Alert, Chase, Attack, Investigate }

    [RequireComponent(typeof(CharacterController))]
    public class GuardController : MonoBehaviour
    {
        [Header("Identity")]
        public int guardId = 0;
        public Color guardColor = Color.red;

        [Header("Movement")]
        public float patrolSpeed = 2.5f;
        public float chaseSpeed = 5f;
        public float rotationSpeed = 5f;

        [Header("Detection")]
        public float viewDistance = 7f;
        public float viewAngle = 90f;
        public float darkViewFactor = 0.4f; // Multiplier for view in dark tiles
        public LayerMask obstacleLayer;
        public LayerMask playerLayer;

        [Header("Attack")]
        public float attackRange = 1.2f;
        public float attackDamage = 10f;

        [Header("Patrol Points")]
        public List<Transform> patrolPointTransforms = new List<Transform>();


        private Blackboard blackboard = new Blackboard();
        private BTNode behaviorTree;
        private CharacterController cc;
        private Transform playerTransform;

        private List<Vector3> currentPath = new List<Vector3>();
        private int pathIndex = 0;
        private float pathRefreshTimer = 0f;
        private const float PATH_REFRESH_INTERVAL = 0.3f;

        private Vector3 lastPathTarget = Vector3.positiveInfinity;
        private float lookAngle = 0f;
        private float lookTimer = 0f;

        public GuardState CurrentState { get; private set; } = GuardState.Patrol;
        public bool IsAlerted => CurrentState == GuardState.Alert ||
                                 CurrentState == GuardState.Chase ||
                                 CurrentState == GuardState.Investigate;


        void Awake()
        {
            cc = GetComponent<CharacterController>();

            // Apply color to renderer
            var rend = GetComponentInChildren<Renderer>();
            if (rend != null) rend.material.color = guardColor;
        }

        void Start()
        {
            // Find player
            playerTransform = GameObject.FindGameObjectWithTag("Player")?.transform;
            if (playerTransform == null)
                Debug.LogWarning("[GuardController] No GameObject tagged 'Player' found.");

            // Register with AlertSystem
            AlertSystem.Instance?.RegisterGuard(this);

            // Setup blackboard
            blackboard.Set(BBKey.GuardId, guardId);
            blackboard.Set(BBKey.PlayerTransform, playerTransform);
            blackboard.Set(BBKey.PatrolIndex, 0);
            blackboard.Set(BBKey.PatrolWaitTime, 2f);

            // Build patrol point list
            var patrolPoints = new List<Vector3>();
            foreach (var pt in patrolPointTransforms)
                if (pt != null) patrolPoints.Add(pt.position);

            if (patrolPoints.Count == 0)
            {
                // Auto-generate patrol points from walkable tiles
                patrolPoints.Add(transform.position);
                for (int i = 0; i < 3; i++)
                    patrolPoints.Add(GridManager.Instance?.GetRandomWalkableTile() ?? transform.position);
            }

            blackboard.Set(BBKey.PatrolPoints, patrolPoints);

            // Build Behavior Tree
            behaviorTree = BuildBehaviorTree();
        }

        void Update()
        {
            if (playerTransform != null)
                blackboard.Set(BBKey.PlayerTransform, playerTransform);

            // Refresh path periodically when chasing
            pathRefreshTimer -= Time.deltaTime;

            // Tick behavior tree
            behaviorTree?.Evaluate();

            // Update visual state
            UpdateStateColor();

            // Apply gravity
            if (!cc.isGrounded)
                cc.Move(Vector3.down * 9.81f * Time.deltaTime);
        }

        void OnDestroy()
        {
            AlertSystem.Instance?.UnregisterGuard(this);
        }

        BTNode BuildBehaviorTree()
        {

            var attackBranch = new Sequence(blackboard, new List<BTNode>
            {
                new IsPlayerInAttackRange(blackboard, this, attackRange),
                new AttackPlayerAction(blackboard, this, 1.0f)
            });

            // Combat selector: attack if close, else chase
            var combatSelector = new Selector(blackboard, new List<BTNode>
            {
                attackBranch,
                new ChasePlayerAction(blackboard, this)
            });

            // Full combat branch
            var combatBranch = new Sequence(blackboard, new List<BTNode>
            {
                new IsPlayerVisible(blackboard, this),
                new UpdateDetectionAction(blackboard, this),
                new AlertOthersAction(blackboard, this),
                combatSelector
            });

            // Alert investigation branch
            var alertBranch = new Sequence(blackboard, new List<BTNode>
            {
                new IsAlertReceived(blackboard),
                new InvestigateAlertAction(blackboard, this)
            });

            // Root
            return new Selector(blackboard, new List<BTNode>
            {
                combatBranch,
                alertBranch,
                new PatrolAction(blackboard, this)
            });
        }

        public bool CanSeePlayer()
        {
            if (playerTransform == null) return false;

            Vector3 toPlayer = playerTransform.position - transform.position;
            float dist = toPlayer.magnitude;

            // Effective view distance reduced in dark tiles (player side)
            float effectiveViewDist = viewDistance;
            if (IsPlayerInDark())
                effectiveViewDist *= darkViewFactor;

            if (dist > effectiveViewDist) return false;

            // Check angle
            float angle = Vector3.Angle(transform.forward, toPlayer.normalized);
            if (angle > viewAngle * 0.5f) return false;

            // Check LOS (raycast)
            if (Physics.Raycast(transform.position + Vector3.up * 0.5f,
                                toPlayer.normalized, dist, obstacleLayer))
                return false;

            return true;
        }

        bool IsPlayerInDark()
        {
            return GridManager.Instance != null &&
                   GridManager.Instance.IsDarkTile(playerTransform.position);
        }

        public Vector3 GetPlayerPosition()
        {
            return playerTransform != null ? playerTransform.position : transform.position;
        }


        public void MoveAlongPath(Vector3 destination)
        {
            bool needsNewPath = currentPath == null || currentPath.Count == 0 || pathIndex >= currentPath.Count;
            bool targetChanged = Vector3.Distance(destination, lastPathTarget) > 0.5f;

            if ((needsNewPath || targetChanged || pathRefreshTimer <= 0f) && GridManager.Instance != null)
            {
                currentPath = GridManager.Instance.FindPath(transform.position, destination);
                lastPathTarget = destination;
                pathIndex = 0;
                pathRefreshTimer = PATH_REFRESH_INTERVAL;
            }

            if (currentPath == null || currentPath.Count == 0 || pathIndex >= currentPath.Count)
                return;

            // Move toward next waypoint
            Vector3 waypoint = currentPath[pathIndex];
            waypoint.y = transform.position.y;

            Vector3 dir = (waypoint - transform.position).normalized;
            float speed = CurrentState == GuardState.Chase ? chaseSpeed : patrolSpeed;

            cc.Move(dir * speed * Time.deltaTime);

            // Rotate toward movement direction
            if (dir.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dir);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
            }

            // Advance waypoint
            if (Vector3.Distance(transform.position, waypoint) < 0.3f)
                pathIndex++;
        }

        public void LookAround()
        {
            lookTimer += Time.deltaTime;
            lookAngle = Mathf.Sin(lookTimer * 1.5f) * 60f;
            transform.rotation = Quaternion.Euler(0, lookAngle, 0);
        }


        public void ReceiveAlert(Vector3 position)
        {
            if (CurrentState == GuardState.Chase) return; // Already knows

            blackboard.Set(BBKey.AlertReceived, true);
            blackboard.Set(BBKey.AlertPosition, position);
            blackboard.Set(BBKey.SearchTimer, 0f);
            SetState(GuardState.Investigate);

        }



        public void PerformAttack()
        {
            if (playerTransform == null) return;

            float dist = Vector3.Distance(transform.position, playerTransform.position);
            if (dist <= attackRange + 0.5f)
            {
                var playerHealth = playerTransform.GetComponent<PlayerController>();
                playerHealth?.TakeDamage(attackDamage);
            }
        }

        public void SetState(GuardState newState)
        {
            if (CurrentState == newState) return;
            CurrentState = newState;
        }

        void UpdateStateColor()
        {
            // Update state from blackboard
            if (blackboard.Get<bool>(BBKey.PlayerDetected))
            {
                if (CurrentState != GuardState.Attack && CurrentState != GuardState.Chase)
                    SetState(GuardState.Chase);
            }
            else if (!blackboard.Get<bool>(BBKey.AlertReceived) && CurrentState != GuardState.Patrol)
            {
                if (CurrentState != GuardState.Chase)
                    SetState(GuardState.Patrol);
            }

            // Color feedback
            var rend = GetComponentInChildren<Renderer>();
            if (rend == null) return;

            rend.material.color = CurrentState switch
            {
                GuardState.Patrol => guardColor,
                GuardState.Alert => Color.yellow,
                GuardState.Chase => Color.red,
                GuardState.Attack => new Color(1f, 0f, 0f),
                GuardState.Investigate => new Color(1f, 0.5f, 0f),
                _ => guardColor
            };
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Vector3 leftDir = Quaternion.Euler(0, -viewAngle / 2, 0) * transform.forward;
            Vector3 rightDir = Quaternion.Euler(0, viewAngle / 2, 0) * transform.forward;
            float dist = viewDistance;

            Gizmos.DrawLine(transform.position, transform.position + leftDir * dist);
            Gizmos.DrawLine(transform.position, transform.position + rightDir * dist);
            Gizmos.DrawLine(transform.position + leftDir * dist, transform.position + rightDir * dist);

            // Dark-zone reduced range
            Gizmos.color = new Color(0, 0, 1, 0.4f);
            Gizmos.DrawLine(transform.position, transform.position + leftDir * dist * darkViewFactor);
            Gizmos.DrawLine(transform.position, transform.position + rightDir * dist * darkViewFactor);
        }
    }
}