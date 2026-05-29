using System.Collections.Generic;
using UnityEngine;

namespace StealthAI.AI
{

    public enum NodeStatus { Success, Failure, Running }


    public abstract class BTNode
    {
        protected Blackboard blackboard;

        public BTNode(Blackboard blackboard)
        {
            this.blackboard = blackboard;
        }

        public abstract NodeStatus Evaluate();
    }


    public class Sequence : BTNode
    {
        private List<BTNode> children;

        public Sequence(Blackboard bb, List<BTNode> children) : base(bb)
        {
            this.children = children;
        }

        public override NodeStatus Evaluate()
        {
            foreach (var child in children)
            {
                var status = child.Evaluate();
                if (status != NodeStatus.Success)
                    return status; // Failure or Running stops sequence
            }
            return NodeStatus.Success;
        }
    }


    public class Selector : BTNode
    {
        private List<BTNode> children;

        public Selector(Blackboard bb, List<BTNode> children) : base(bb)
        {
            this.children = children;
        }

        public override NodeStatus Evaluate()
        {
            foreach (var child in children)
            {
                var status = child.Evaluate();
                if (status != NodeStatus.Failure)
                    return status; // Success or Running stops selector
            }
            return NodeStatus.Failure;
        }
    }


    public class Inverter : BTNode
    {
        private BTNode child;

        public Inverter(Blackboard bb, BTNode child) : base(bb)
        {
            this.child = child;
        }

        public override NodeStatus Evaluate()
        {
            return child.Evaluate() switch
            {
                NodeStatus.Success => NodeStatus.Failure,
                NodeStatus.Failure => NodeStatus.Success,
                _ => NodeStatus.Running
            };
        }
    }


    public class Repeater : BTNode
    {
        private BTNode child;
        private int maxRepeats;
        private int count;

        public Repeater(Blackboard bb, BTNode child, int maxRepeats = -1) : base(bb)
        {
            this.child = child;
            this.maxRepeats = maxRepeats;
        }

        public override NodeStatus Evaluate()
        {
            if (maxRepeats > 0 && count >= maxRepeats) return NodeStatus.Success;
            var status = child.Evaluate();
            if (status == NodeStatus.Failure) return NodeStatus.Failure;
            count++;
            return NodeStatus.Running;
        }
    }


    public class MoveToTarget : BTNode
    {
        private GuardController guard;
        private float arrivalThreshold;

        public MoveToTarget(Blackboard bb, GuardController guard, float arrivalThreshold = 0.5f) : base(bb)
        {
            this.guard = guard;
            this.arrivalThreshold = arrivalThreshold;
        }

        public override NodeStatus Evaluate()
        {
            Vector3 target = blackboard.Get<Vector3>(BBKey.MoveTarget);
            float dist = Vector3.Distance(guard.transform.position, target);

            if (dist <= arrivalThreshold)
                return NodeStatus.Success;

            guard.MoveAlongPath(target);
            return NodeStatus.Running;
        }
    }

    public class PatrolAction : BTNode
    {
        private GuardController guard;

        public PatrolAction(Blackboard bb, GuardController guard) : base(bb)
        {
            this.guard = guard;
        }

        public override NodeStatus Evaluate()
        {
            var points = blackboard.Get<List<Vector3>>(BBKey.PatrolPoints);
            if (points == null || points.Count == 0) return NodeStatus.Failure;

            int idx = blackboard.Get<int>(BBKey.PatrolIndex, 0);
            float waitTime = blackboard.Get<float>(BBKey.PatrolWaitTime, 2f);
            float waitTimer = blackboard.Get<float>(BBKey.PatrolWaitTimer, 0f);

            Vector3 target = points[idx];
            float dist = Vector3.Distance(guard.transform.position, target);

            if (dist <= 0.5f)
            {
                waitTimer += Time.deltaTime;
                blackboard.Set(BBKey.PatrolWaitTimer, waitTimer);

                if (waitTimer >= waitTime)
                {
                    blackboard.Set(BBKey.PatrolWaitTimer, 0f);
                    blackboard.Set(BBKey.PatrolIndex, (idx + 1) % points.Count);
                }

                guard.LookAround();
                return NodeStatus.Running;
            }

            blackboard.Set(BBKey.MoveTarget, target);
            guard.MoveAlongPath(target);
            return NodeStatus.Running;
        }
    }


    public class IsPlayerVisible : BTNode
    {
        private GuardController guard;

        public IsPlayerVisible(Blackboard bb, GuardController guard) : base(bb)
        {
            this.guard = guard;
        }

        public override NodeStatus Evaluate()
        {
            return guard.CanSeePlayer() ? NodeStatus.Success : NodeStatus.Failure;
        }
    }


    public class IsAlertReceived : BTNode
    {
        public IsAlertReceived(Blackboard bb) : base(bb) { }

        public override NodeStatus Evaluate()
        {
            return blackboard.Get<bool>(BBKey.AlertReceived) ? NodeStatus.Success : NodeStatus.Failure;
        }
    }


    public class IsPlayerInAttackRange : BTNode
    {
        private GuardController guard;
        private float attackRange;

        public IsPlayerInAttackRange(Blackboard bb, GuardController guard, float range) : base(bb)
        {
            this.guard = guard;
            this.attackRange = range;
        }

        public override NodeStatus Evaluate()
        {
            var player = blackboard.Get<Transform>(BBKey.PlayerTransform);
            if (player == null) return NodeStatus.Failure;

            float dist = Vector3.Distance(guard.transform.position, player.position);
            return dist <= attackRange ? NodeStatus.Success : NodeStatus.Failure;
        }
    }

    public class AlertOthersAction : BTNode
    {
        private GuardController guard;

        public AlertOthersAction(Blackboard bb, GuardController guard) : base(bb)
        {
            this.guard = guard;
        }

        public override NodeStatus Evaluate()
        {
            Vector3 playerPos = blackboard.Get<Vector3>(BBKey.LastKnownPosition);
            AlertSystem.Instance?.BroadcastAlert(guard, playerPos);
            return NodeStatus.Success;
        }
    }


    public class ChasePlayerAction : BTNode
    {
        private GuardController guard;

        public ChasePlayerAction(Blackboard bb, GuardController guard) : base(bb)
        {
            this.guard = guard;
        }

        public override NodeStatus Evaluate()
        {
            var player = blackboard.Get<Transform>(BBKey.PlayerTransform);
            if (player == null) return NodeStatus.Failure;

            Vector3 target = player.position;
            blackboard.Set(BBKey.LastKnownPosition, target);
            blackboard.Set(BBKey.MoveTarget, target);

            float dist = Vector3.Distance(guard.transform.position, target);
            if (dist <= 0.8f) return NodeStatus.Success;

            guard.MoveAlongPath(target);
            return NodeStatus.Running;
        }
    }

    public class AttackPlayerAction : BTNode
    {
        private GuardController guard;
        private float attackCooldown;

        public AttackPlayerAction(Blackboard bb, GuardController guard, float cooldown = 1f) : base(bb)
        {
            this.guard = guard;
            this.attackCooldown = cooldown;
        }

        public override NodeStatus Evaluate()
        {
            float timer = blackboard.Get<float>(BBKey.AttackCooldown, 0f);
            timer -= Time.deltaTime;

            if (timer <= 0f)
            {
                guard.PerformAttack();
                blackboard.Set(BBKey.AttackCooldown, attackCooldown);
            }
            else
            {
                blackboard.Set(BBKey.AttackCooldown, timer);
            }

            return NodeStatus.Running;
        }
    }

    public class InvestigateAlertAction : BTNode
    {
        private GuardController guard;

        public InvestigateAlertAction(Blackboard bb, GuardController guard) : base(bb)
        {
            this.guard = guard;
        }

        public override NodeStatus Evaluate()
        {
            Vector3 alertPos = blackboard.Get<Vector3>(BBKey.AlertPosition);
            float dist = Vector3.Distance(guard.transform.position, alertPos);

            if (dist <= 0.5f)
            {
                // Arrived at alert position — clear alert, start searching
                float searchTimer = blackboard.Get<float>(BBKey.SearchTimer, 0f) + Time.deltaTime;
                blackboard.Set(BBKey.SearchTimer, searchTimer);

                guard.LookAround();

                if (searchTimer >= 4f)
                {
                    blackboard.Set(BBKey.AlertReceived, false);
                    blackboard.Set(BBKey.SearchTimer, 0f);
                    blackboard.Remove(BBKey.AlertPosition);
                }
                return NodeStatus.Running;
            }

            blackboard.Set(BBKey.MoveTarget, alertPos);
            guard.MoveAlongPath(alertPos);
            return NodeStatus.Running;
        }
    }

    public class UpdateDetectionAction : BTNode
    {
        private GuardController guard;

        public UpdateDetectionAction(Blackboard bb, GuardController guard) : base(bb)
        {
            this.guard = guard;
        }

        public override NodeStatus Evaluate()
        {
            if (guard.CanSeePlayer())
            {
                blackboard.Set(BBKey.PlayerDetected, true);
                blackboard.Set(BBKey.LastKnownPosition, guard.GetPlayerPosition());
            }
            return NodeStatus.Success;
        }
    }
}