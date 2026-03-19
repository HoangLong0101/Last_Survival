using Fusion;
using UnityEngine;

namespace Projectiles
{
	/// <summary>
	/// Networked enemy AI with a simple FSM:
	/// Patrol -> Attack -> Search -> Patrol, and Attack -> Flee -> Heal -> Patrol/Attack.
	/// </summary>
	[RequireComponent(typeof(Health))]
	public class EnemyPatrol : NetworkBehaviour
	{
		private enum EnemyState : byte
		{
			Patrol,
			Attack,
			Search,
			Flee,
			Heal,
		}

		[Header("Patrol")]
		[SerializeField]
		private Transform[] _waypoints;
		[SerializeField]
		private float _moveSpeed = 2.5f;
		[SerializeField]
		private float _reachDistance = 0.2f;
		[SerializeField]
		private bool _pingPong = true;
		[SerializeField]
		private bool _faceMoveDirection = true;
		[SerializeField]
		private float _rotationSpeed = 360f;

		[Header("Sight")]
		[SerializeField]
		private Transform _eyePivot;
		[SerializeField]
		private float _viewDistance = 12f;
		[SerializeField, Range(0f, 180f)]
		private float _viewAngle = 110f;
		[SerializeField]
		private LayerMask _lineOfSightMask = ~0;

		[Header("Combat")]
		[SerializeField]
		private float _attackDistance = 6f;
		[SerializeField]
		private float _attackDamage = 8f;
		[SerializeField]
		private float _attacksPerSecond = 1.5f;

		[Header("Search")]
		[SerializeField]
		private float _searchDuration = 3f;

		[Header("Flee + Heal")]
		[SerializeField, Range(0.01f, 1f)]
		private float _fleeHealthPercent = 0.25f;
		[SerializeField]
		private float _safeDistance = 10f;
		[SerializeField]
		private float _fleeSpeedMultiplier = 1.35f;
		[SerializeField]
		private float _healPerSecond = 12f;
		[SerializeField, Range(0.01f, 1f)]
		private float _healExitHealthPercent = 0.85f;

		[Header("Grounding")]
		[SerializeField]
		private LayerMask _groundMask = -1;
		[SerializeField]
		private float _groundCheckHeight = 3f;
		[SerializeField]
		private float _groundCheckDistance = 10f;
		[SerializeField]
		private float _groundOffset = 0f;

		[Header("Collision")]
		[SerializeField]
		private LayerMask _obstacleMask = -1;
		[SerializeField]
		private float _obstacleCheckHeight = 1.0f;
		[SerializeField]
		private float _obstacleRadius = 0.35f;
		[SerializeField]
		private float _obstacleSkin = 0.05f;
		[SerializeField]
		private float _stuckTimeout = 0.6f;

		[Header("Animation")]
		[SerializeField]
		private Animator _animator;
		[SerializeField]
		private string _walkingBoolParameter = "IsWalking";
		[SerializeField]
		private string _attackingBoolParameter = "IsAttacking";

		[Networked]
		private EnemyState _state { get; set; }
		[Networked]
		private int _waypointIndex { get; set; }
		[Networked]
		private NetworkBool _forward { get; set; }
		[Networked]
		private TickTimer _attackCooldown { get; set; }
		[Networked]
		private TickTimer _searchTimer { get; set; }
		[Networked]
		private Vector3 _lastSeenPosition { get; set; }
		[Networked]
		private NetworkBool _isMoving { get; set; }
		[Networked]
		private NetworkBool _isAttacking { get; set; }

		private Health _health;
		private PlayerAgent _target;
		private float _stuckTime;

		public override void Spawned()
		{
			if (_eyePivot == null)
			{
				_eyePivot = transform;
			}

			if (HasStateAuthority == false)
				return;

			_waypointIndex = 0;
			_forward = true;
			_state = EnemyState.Patrol;

			// Teleporting to the first waypoint on start often causes issues 
			// like enemies falling through the floor or disappearing. 
			// It has been disabled so they start exactly where you placed them in the editor.
			/*
			if (_waypoints != null && _waypoints.Length > 0 && _waypoints[0] != null)
			{
				transform.position = _waypoints[0].position;
			}
			*/

			SnapToGround();
		}

		public override void FixedUpdateNetwork()
		{
			if (HasStateAuthority == false)
				return;

			if (_health == null)
			{
				_health = GetComponent<Health>();
			}

			if (_health == null || _health.IsAlive == false)
			{
				_isMoving = false;
				return;
			}

			UpdateTarget();

			// Reset moving state each tick, methods below will set it to true if moving
			_isMoving = false;
			_isAttacking = false;

			switch (_state)
			{
				case EnemyState.Patrol:
					TickPatrol();
					break;
				case EnemyState.Attack:
					TickAttack();
					break;
				case EnemyState.Search:
					TickSearch();
					break;
				case EnemyState.Flee:
					TickFlee();
					break;
				case EnemyState.Heal:
					TickHeal();
					break;
			}
		}

		public override void Render()
		{
			if (_animator != null)
			{
				_animator.SetBool(_walkingBoolParameter, _isMoving);

				if (!string.IsNullOrEmpty(_attackingBoolParameter))
				{
					_animator.SetBool(_attackingBoolParameter, _isAttacking);
				}
			}
		}

		private void TickPatrol()
		{
			if (_target != null && IsPlayerInSight(_target))
			{
				ChangeState(EnemyState.Attack);
				return;
			}

			MovePatrol();
		}

		private void TickAttack()
		{
			if (IsHealthLow())
			{
				ChangeState(EnemyState.Flee);
				return;
			}

			if (_target == null)
			{
				BeginSearch();
				return;
			}

			if (IsPlayerInSight(_target) == false)
			{
				_lastSeenPosition = _target.transform.position;
				BeginSearch();
				return;
			}

			Vector3 toTarget = _target.transform.position - transform.position;
			toTarget.y = 0f;
			float distance = toTarget.magnitude;

			if (distance > _attackDistance)
			{
				MoveTowards(_target.transform.position, _moveSpeed);
			}
			else
			{
				if (_faceMoveDirection == true && toTarget.sqrMagnitude > 0.0001f)
				{
					RotateTowards(toTarget.normalized);
				}

				_isAttacking = true;
				TryAttack();
			}
		}

		private void TickSearch()
		{
			if (_target != null && IsPlayerInSight(_target))
			{
				ChangeState(EnemyState.Attack);
				return;
			}

			MoveTowards(_lastSeenPosition, _moveSpeed);

			if (_searchTimer.ExpiredOrNotRunning(Runner))
			{
				ChangeState(EnemyState.Patrol);
			}
		}

		private void TickFlee()
		{
			if (_target == null)
			{
				ChangeState(EnemyState.Heal);
				return;
			}

			Vector3 away = transform.position - _target.transform.position;
			away.y = 0f;

			if (away.sqrMagnitude < 0.0001f)
			{
				away = -transform.forward;
			}

			MoveDirection(away.normalized, _moveSpeed * _fleeSpeedMultiplier);

			if (Vector3.Distance(transform.position, _target.transform.position) >= _safeDistance)
			{
				ChangeState(EnemyState.Heal);
			}
		}

		private void TickHeal()
		{
			if (_target != null && IsPlayerInSight(_target))
			{
				ChangeState(EnemyState.Attack);
				return;
			}

			TryHeal();

			if (_health.CurrentHealth >= _health.MaxHealth * _healExitHealthPercent)
			{
				ChangeState(EnemyState.Patrol);
			}
		}

		private void BeginSearch()
		{
			_searchTimer = TickTimer.CreateFromSeconds(Runner, _searchDuration);
			ChangeState(EnemyState.Search);
		}

		private void MovePatrol()
		{
			if (_waypoints == null || _waypoints.Length == 0)
				return;

			var waypoint = _waypoints[_waypointIndex];
			if (waypoint == null)
				return;

			Vector3 toTarget = waypoint.position - transform.position;
			toTarget.y = 0f;

			if (toTarget.magnitude <= _reachDistance)
			{
				_stuckTime = 0f;
				SelectNextWaypoint();
				return;
			}

			bool moved = MoveDirection(toTarget.normalized, _moveSpeed);
			if (moved)
			{
				_stuckTime = 0f;
			}
			else
			{
				_stuckTime += Runner.DeltaTime;
				if (_stuckTime >= _stuckTimeout)
				{
					_stuckTime = 0f;
					SelectNextWaypoint();
				}
			}
		}

		private void MoveTowards(Vector3 worldTarget, float speed)
		{
			Vector3 move = worldTarget - transform.position;
			move.y = 0f;

			if (move.sqrMagnitude < 0.0001f)
				return;

			MoveDirection(move.normalized, speed);
		}

		private bool MoveDirection(Vector3 direction, float speed)
		{
			float desiredDistance = speed * Runner.DeltaTime;
			if (desiredDistance <= 0f)
				return false;

			float moveDistance = GetAllowedMoveDistance(direction, desiredDistance);
			if (moveDistance > 0.0001f)
			{
				transform.position += direction * moveDistance;
				SnapToGround();
				_isMoving = true;
			}

			if (_faceMoveDirection)
			{
				RotateTowards(direction);
			}

			return moveDistance > 0.0001f;
		}

		private void RotateTowards(Vector3 direction)
		{
			if (direction.sqrMagnitude < 0.0001f)
				return;

			Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
			transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, _rotationSpeed * Runner.DeltaTime);
		}

		private void TryAttack()
		{
			if (_target == null || _target.Health == null)
				return;

			if (_attackCooldown.ExpiredOrNotRunning(Runner) == false)
				return;

			_attackCooldown = TickTimer.CreateFromSeconds(Runner, 1f / Mathf.Max(0.01f, _attacksPerSecond));

			var hitData = new HitData
			{
				Action = EHitAction.Damage,
				Amount = _attackDamage,
				Position = _target.transform.position,
				Direction = (_target.transform.position - transform.position).normalized,
				Normal = (transform.position - _target.transform.position).normalized,
				Target = _target.Health,
				InstigatorRef = Object.InputAuthority,
				Instigator = _health,
				HitType = EHitType.Suicide,
			};

			HitUtility.ProcessHit(ref hitData);
		}

		private void TryHeal()
		{
			if (_health.CurrentHealth >= _health.MaxHealth)
				return;

			var healData = new HitData
			{
				Action = EHitAction.Heal,
				Amount = _healPerSecond * Runner.DeltaTime,
				Position = transform.position,
				Direction = Vector3.up,
				Normal = Vector3.up,
				Target = _health,
				InstigatorRef = Object.InputAuthority,
				Instigator = _health,
				HitType = EHitType.Suicide,
			};

			HitUtility.ProcessHit(ref healData);
		}

		private bool IsHealthLow()
		{
			return _health.CurrentHealth <= _health.MaxHealth * _fleeHealthPercent;
		}

		private void UpdateTarget()
		{
			if (_target != null)
			{
				if (_target.Object == null || _target.Health == null || _target.Health.IsAlive == false)
				{
					_target = null;
				}
			}

			if (_target != null && IsPlayerInSight(_target))
			{
				_lastSeenPosition = _target.transform.position;
				return;
			}

			_target = FindBestVisibleTarget();
			if (_target != null)
			{
				_lastSeenPosition = _target.transform.position;
			}
		}

		private PlayerAgent FindBestVisibleTarget()
		{
			var agents = ListPool.Get<PlayerAgent>(8);
			Runner.GetAllBehaviours(agents);

			PlayerAgent bestTarget = null;
			float bestSqr = float.MaxValue;

			for (int i = 0; i < agents.Count; i++)
			{
				var agent = agents[i];
				if (agent == null || agent.Owner == null || agent.Health == null || agent.Health.IsAlive == false)
					continue;

				if (IsPlayerInSight(agent) == false)
					continue;

				float sqr = (agent.transform.position - transform.position).sqrMagnitude;
				if (sqr < bestSqr)
				{
					bestSqr = sqr;
					bestTarget = agent;
				}
			}

			ListPool.Return(agents);
			return bestTarget;
		}

		private bool IsPlayerInSight(PlayerAgent agent)
		{
			if (agent == null || agent.Health == null || agent.Health.IsAlive == false)
				return false;

			Vector3 eye = _eyePivot != null ? _eyePivot.position : transform.position + Vector3.up * 1.5f;
			Vector3 target = agent.transform.position + Vector3.up * 1.2f;
			Vector3 toTarget = target - eye;
			float distance = toTarget.magnitude;

			if (distance > _viewDistance)
				return false;

			Vector3 flatForward = transform.forward;
			flatForward.y = 0f;
			Vector3 flatToTarget = toTarget;
			flatToTarget.y = 0f;

			if (flatForward.sqrMagnitude > 0.0001f && flatToTarget.sqrMagnitude > 0.0001f)
			{
				float angle = Vector3.Angle(flatForward, flatToTarget);
				if (angle > _viewAngle * 0.5f)
					return false;
			}

			Vector3 rayDirection = toTarget.normalized;
			if (Physics.Raycast(eye, rayDirection, out var hit, distance, _lineOfSightMask, QueryTriggerInteraction.Ignore))
			{
				var hitAgent = hit.collider.GetComponentInParent<PlayerAgent>();
				return hitAgent == agent;
			}

			return false;
		}

		private void ChangeState(EnemyState newState)
		{
			if (_state == newState)
				return;

			_state = newState;
		}

		private void SelectNextWaypoint()
		{
			if (_waypoints == null || _waypoints.Length <= 1)
				return;

			if (_pingPong)
			{
				if (_forward)
				{
					if (_waypointIndex >= _waypoints.Length - 1)
					{
						_forward = false;
						_waypointIndex--;
					}
					else
					{
						_waypointIndex++;
					}
				}
				else
				{
					if (_waypointIndex <= 0)
					{
						_forward = true;
						_waypointIndex++;
					}
					else
					{
						_waypointIndex--;
					}
				}
			}
			else
			{
				_waypointIndex = (_waypointIndex + 1) % _waypoints.Length;
			}
		}

		private void SnapToGround()
		{
			Vector3 origin = transform.position + Vector3.up * _groundCheckHeight;
			var hits = Physics.RaycastAll(origin, Vector3.down, _groundCheckDistance, _groundMask, QueryTriggerInteraction.Ignore);
			if (hits.Length > 0)
			{
				float closestDistance = float.MaxValue;
				bool foundGround = false;
				float groundY = 0f;

				for (int i = 0; i < hits.Length; i++)
				{
					var hit = hits[i];
					if (hit.collider == null || hit.collider.transform.root == transform.root)
						continue;

					if (hit.distance < closestDistance)
					{
						closestDistance = hit.distance;
						groundY = hit.point.y;
						foundGround = true;
					}
				}

				if (foundGround)
				{
					Vector3 position = transform.position;
					position.y = groundY + _groundOffset;
					transform.position = position;
				}
			}
		}

		private float GetAllowedMoveDistance(Vector3 direction, float desiredDistance)
		{
			Vector3 origin = transform.position + Vector3.up * _obstacleCheckHeight;
			float castDistance = desiredDistance + _obstacleSkin;

			var hits = Physics.SphereCastAll(origin, _obstacleRadius, direction, castDistance, _obstacleMask, QueryTriggerInteraction.Ignore);
			if (hits == null || hits.Length == 0)
				return desiredDistance;

			float nearest = float.MaxValue;
			for (int i = 0; i < hits.Length; i++)
			{
				var hit = hits[i];
				if (hit.collider == null)
					continue;

				if (hit.collider.transform.root == transform.root)
					continue;

				if (hit.distance < nearest)
				{
					nearest = hit.distance;
				}
			}

			if (nearest == float.MaxValue)
				return desiredDistance;

			return Mathf.Max(0f, nearest - _obstacleSkin);
		}
	}
}
