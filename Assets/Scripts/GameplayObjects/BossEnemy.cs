using Fusion;
using UnityEngine;

namespace Projectiles
{
	[RequireComponent(typeof(Health))]
	public class BossEnemy : NetworkBehaviour
	{
		private enum BossState : byte
		{
			Idle,
			MoveToTarget,
			AttackBoxing,
			AttackElbow,
			AttackQuad,
			AttackKick
		}

		[Header("Movement")]
		[SerializeField] private float _moveSpeed = 3f;
		[SerializeField] private float _rotationSpeed = 360f;
		[SerializeField] private float _stopDistance = 2.5f;

		[Header("Targeting")]
		[SerializeField] private float _visionRange = 25f;
		[SerializeField] private LayerMask _visionMask = ~0;

		[Header("Attacks")]
		[SerializeField] private float _meleeRange = 3f;
		
		[SerializeField] private float _boxingDamage = 15f;
		[SerializeField] private float _elbowDamage = 20f;
		[SerializeField] private float _quadDamage = 35f;
		[SerializeField] private float _kickDamage = 25f;
		
		[SerializeField] private float _timeBetweenAttacks = 1.0f; // Reduced from 2f to 1f

		[Header("Animation")]
		[SerializeField] private Animator _animator;
		[SerializeField] private string _movingParam = "IsMoving";
		[SerializeField] private string _boxingParam = "AttackBoxing";
		[SerializeField] private string _elbowParam = "AttackElbow";
		[SerializeField] private string _quadParam = "AttackQuad";
		[SerializeField] private string _kickParam = "AttackKick";

		[Networked] private BossState _state { get; set; }
		[Networked] private TickTimer _actionCooldown { get; set; }
		[Networked] private NetworkBool _isMoving { get; set; }
		[Networked] private int _comboStep { get; set; }

		private Health _health;
		private PlayerAgent _target;

		public override void Spawned()
		{
			if (HasStateAuthority == false) return;
			_state = BossState.Idle;
			_comboStep = 0;
		}

		public override void FixedUpdateNetwork()
		{
			if (HasStateAuthority == false) return;

			if (_health == null) _health = GetComponent<Health>();
			if (_health == null || _health.IsAlive == false)
			{
				_isMoving = false;
				return;
			}

			UpdateTarget();
			_isMoving = false; // Reset visually

			switch (_state)
			{
				case BossState.Idle:
					TickIdle();
					break;
				case BossState.MoveToTarget:
					TickMoveToTarget();
					break;
				case BossState.AttackBoxing:
				case BossState.AttackElbow:
				case BossState.AttackQuad:
				case BossState.AttackKick:
					TickAttackWait();
					break;
			}
		}

		public override void Render()
		{
			if (_animator != null)
			{
				_animator.SetBool(_movingParam, _isMoving);
			}
		}

		private void TickIdle()
		{
			if (_target != null)
			{
				_state = BossState.MoveToTarget;
			}
		}

		private void TickMoveToTarget()
		{
			if (_target == null)
			{
				_state = BossState.Idle;
				return;
			}

			Vector3 toTarget = _target.transform.position - transform.position;
			toTarget.y = 0;
			float distance = toTarget.magnitude;

			RotateTowards(toTarget.normalized);

			if (_actionCooldown.ExpiredOrNotRunning(Runner))
			{
				ChooseAttack(distance);
				return;
			}

			if (distance > _stopDistance)
			{
				transform.position += toTarget.normalized * _moveSpeed * Runner.DeltaTime;
				_isMoving = true;
			}
		}

		private void ChooseAttack(float distToTarget)
		{
			if (distToTarget <= _meleeRange)
			{
				switch (_comboStep)
				{
					case 0: PerformAttack(BossState.AttackBoxing, _boxingParam, _boxingDamage); break;
					case 1: PerformAttack(BossState.AttackElbow, _elbowParam, _elbowDamage); break;
					case 2: PerformAttack(BossState.AttackQuad, _quadParam, _quadDamage); break;
					case 3: PerformAttack(BossState.AttackKick, _kickParam, _kickDamage); break;
				}

				// Move to the next attack in the combo
				_comboStep++;
				if (_comboStep > 3)
				{
					_comboStep = 0; // Reset back to Punch after Kick
				}
			}
			else
			{
				// Target is out of melee range, keep moving
			}
		}

		private void PerformAttack(BossState attackState, string animTrigger, float immediateDamage)
		{
			_state = attackState;
			
			// Fire Trigger Animator via RPC or Networked variable depending on your exact setup
			// Since triggers are one-frames, we often set a networked Action ID or rely on an RPC. 
			// For simplicity in Fusion, you can broadcast an RPC to clients to play the animation:
			if (Runner.IsResimulation == false)
			{
				RpcPlayAnimation(animTrigger);
			}

			// Apply immediate damage logic here or sync it to the animation events later
			if (immediateDamage > 0 && _target != null)
			{
				var hitData = new HitData
				{
					Action = EHitAction.Damage,
					Amount = immediateDamage,
					Target = _target.Health,
					InstigatorRef = Object.InputAuthority,
					Instigator = _health
				};
				HitUtility.ProcessHit(ref hitData);
			}

			// Lock the boss from doing other things for X seconds
			_actionCooldown = TickTimer.CreateFromSeconds(Runner, _timeBetweenAttacks);
		}

		private void TickAttackWait()
		{
			// Wait for cooldown to end before chasing/attacking again
			if (_actionCooldown.ExpiredOrNotRunning(Runner))
			{
				_state = BossState.MoveToTarget;
			}
		}

		[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
		private void RpcPlayAnimation(string triggerParam)
		{
			if (_animator != null)
			{
				_animator.SetTrigger(triggerParam);
			}
		}

		private void UpdateTarget()
		{
			// Simplest targeting - Find first player within vision range
			var agents = ListPool.Get<PlayerAgent>(8);
			Runner.GetAllBehaviours(agents);

			float bestDist = _visionRange;
			_target = null;

			foreach (var agent in agents)
			{
				if (agent == null || agent.Health == null || !agent.Health.IsAlive) continue;

				float dist = Vector3.Distance(transform.position, agent.transform.position);
				if (dist < bestDist)
				{
					bestDist = dist;
					_target = agent;
				}
			}
			ListPool.Return(agents);
		}

		private void RotateTowards(Vector3 direction)
		{
			if (direction.sqrMagnitude < 0.0001f) return;
			Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
			transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, _rotationSpeed * Runner.DeltaTime);
		}
	}
}