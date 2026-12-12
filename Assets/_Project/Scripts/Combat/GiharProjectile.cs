using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Inanna.Combat
{
    public struct GiharFlightSettings
    {
        public float Speed;
        public float HitRadius;
        public float BaseDamage;
        public float DamageFalloffPerHit;
        public float MinDamage;
        public float Knockback;
        public bool HitOnReturn;
        public float MaxFlightTime;
        public float CatchDistance;
        public float SpinSpeed;
        public LayerMask TargetMask;
        public LayerMask ObstacleMask;
        public float FloorHeightTolerance;
        public float FlightHeight;
        public int NavigationAreaMask;
    }

    public class GiharProjectile : MonoBehaviour
    {
        enum Phase { Outbound, Return, Done }

        struct Waypoint
        {
            public Collider Collider;
            public IDamageable Damageable;
            public Vector3 Point;
        }

        Transform _owner;
        Transform _visual;
        GiharFlightSettings _settings;
        readonly List<Waypoint> _waypoints = new();
        readonly List<Vector3> _route = new();
        readonly HashSet<IDamageable> _hitOut = new();
        readonly HashSet<IDamageable> _hitBack = new();
        readonly Collider[] _buffer = new Collider[32];
        int _index;
        int _routeIndex;
        Phase _phase;
        float _flightTime;
        float _flightY;
        float _nextRouteRefresh;
        int _hitCount;
        Vector3 _routeDestination;
        bool _routeReady;
        bool _directPathBlockedAtBuild;
        Action<GiharProjectile> _onReturned;
        Action _onHit;

        public void Launch(Transform owner, Transform visual, Vector3 startPosition, List<Collider> targets,
            Vector3 straightPoint, GiharFlightSettings settings, Action<GiharProjectile> onReturned, Action onHit)
        {
            _owner = owner;
            _visual = visual;
            _settings = settings;
            _onReturned = onReturned;
            _onHit = onHit;
            transform.position = startPosition;

            if (targets != null)
            {
                foreach (Collider collider in targets)
                {
                    if (!collider) continue;
                    IDamageable damageable = collider.GetComponentInParent<IDamageable>();
                    if (damageable == null) continue;
                    _waypoints.Add(new Waypoint { Collider = collider, Damageable = damageable });
                }
            }
            if (_waypoints.Count == 0)
                _waypoints.Add(new Waypoint { Point = straightPoint });

            _phase = Phase.Outbound;
        }

        void Update()
        {
            if (_phase == Phase.Done) return;
            if (!_owner)
            {
                Destroy(gameObject);
                return;
            }

            _flightTime += Time.deltaTime;
            if (_visual) _visual.Rotate(Vector3.up, _settings.SpinSpeed * Time.deltaTime, Space.Self);

            if (_phase == Phase.Outbound)
                UpdateOutbound();
            else
                UpdateReturn();

            HitCheck();
        }

        void UpdateOutbound()
        {
            if (_flightTime > _settings.MaxFlightTime)
            {
                _phase = Phase.Return;
                _routeReady = false;
                return;
            }

            while (TryGetDestination(out Vector3 destination))
            {
                bool blockageChanged = _routeReady && IsDirectPathBlocked(destination) != _directPathBlockedAtBuild;
                bool routeRefreshDue = Time.time >= _nextRouteRefresh;
                if (!_routeReady || (destination - _routeDestination).sqrMagnitude > 0.25f || blockageChanged || routeRefreshDue)
                {
                    if (!BuildRoute(destination))
                    {
                        _index++;
                        _routeReady = false;
                        continue;
                    }
                }

                if (MoveAlongRoute())
                {
                    _index++;
                    _routeReady = false;
                    continue;
                }
                return;
            }

            _phase = Phase.Return;
            _routeReady = false;
        }

        bool TryGetDestination(out Vector3 destination)
        {
            while (_index < _waypoints.Count)
            {
                Waypoint waypoint = _waypoints[_index];
                if (waypoint.Collider)
                {
                    if (!waypoint.Collider.enabled || waypoint.Damageable.IsDead ||
                        Mathf.Abs(waypoint.Collider.bounds.center.y - _owner.position.y) > _settings.FloorHeightTolerance)
                    {
                        _index++;
                        continue;
                    }
                    destination = waypoint.Collider.bounds.center;
                    return true;
                }

                destination = waypoint.Point;
                return true;
            }

            destination = default;
            return false;
        }

        void UpdateReturn()
        {
            Vector3 home = _owner.position + Vector3.up;
            if (!_routeReady || (home - _routeDestination).sqrMagnitude > 0.25f)
            {
                if (!BuildRoute(home))
                {
                    Vector3 direction = home - transform.position;
                    if (direction.sqrMagnitude > 0.01f && !Physics.SphereCast(transform.position, _settings.HitRadius * 0.35f,
                        direction.normalized, out _, direction.magnitude, _settings.ObstacleMask, QueryTriggerInteraction.Ignore))
                    {
                        _route.Clear();
                        _route.Add(home);
                        _routeIndex = 0;
                        _routeDestination = home;
                        _routeReady = true;
                    }
                    else return;
                }
            }

            if (MoveAlongRoute() && Vector3.Distance(transform.position, home) <= _settings.CatchDistance)
                Finish();
        }

        bool BuildRoute(Vector3 destination)
        {
            _directPathBlockedAtBuild = IsDirectPathBlocked(destination);
            _nextRouteRefresh = Time.time + 0.3f;
            Vector3 source = new Vector3(transform.position.x, _owner.position.y, transform.position.z);
            Vector3 target = new Vector3(destination.x, _owner.position.y, destination.z);
            if (!NavMesh.SamplePosition(source, out NavMeshHit sourceHit, 3f, _settings.NavigationAreaMask) ||
                !NavMesh.SamplePosition(target, out NavMeshHit targetHit, 4f, _settings.NavigationAreaMask))
                return BuildDirectRoute(destination);

            if (Mathf.Abs(sourceHit.position.y - targetHit.position.y) > _settings.FloorHeightTolerance)
                return false;

            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(sourceHit.position, targetHit.position, _settings.NavigationAreaMask, path) ||
                path.status != NavMeshPathStatus.PathComplete || path.corners.Length == 0)
                return BuildDirectRoute(destination);

            _route.Clear();
            _flightY = sourceHit.position.y + _settings.FlightHeight;
            for (int i = 0; i < path.corners.Length; i++)
                _route.Add(new Vector3(path.corners[i].x, _flightY, path.corners[i].z));
            _route[_route.Count - 1] = new Vector3(destination.x, _flightY, destination.z);
            _routeIndex = 0;
            _routeDestination = destination;
            _routeReady = true;
            SkipReachedCorners();
            return true;
        }

        bool IsDirectPathBlocked(Vector3 destination)
        {
            Vector3 direction = destination - transform.position;
            float distance = direction.magnitude;
            return distance > 0.05f && Physics.SphereCast(transform.position, _settings.HitRadius * 0.35f,
                direction / distance, out _, distance, _settings.ObstacleMask, QueryTriggerInteraction.Ignore);
        }

        bool BuildDirectRoute(Vector3 destination)
        {
            if (IsDirectPathBlocked(destination)) return false;

            _route.Clear();
            _route.Add(new Vector3(destination.x, transform.position.y, destination.z));
            _routeIndex = 0;
            _routeDestination = destination;
            _routeReady = true;
            return true;
        }

        bool MoveAlongRoute()
        {
            SkipReachedCorners();
            if (_routeIndex >= _route.Count) return true;

            Vector3 destination = _route[_routeIndex];
            Vector3 delta = destination - transform.position;
            float step = _settings.Speed * Time.deltaTime;
            if (delta.magnitude <= step)
                transform.position = destination;
            else
                transform.position += delta.normalized * step;

            if (delta.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(delta.normalized, Vector3.up);

            SkipReachedCorners();
            return _routeIndex >= _route.Count;
        }

        void SkipReachedCorners()
        {
            while (_routeIndex < _route.Count &&
                   (new Vector2(_route[_routeIndex].x - transform.position.x, _route[_routeIndex].z - transform.position.z)).sqrMagnitude < 0.04f)
                _routeIndex++;
        }

        void HitCheck()
        {
            if (_phase == Phase.Return && !_settings.HitOnReturn) return;
            HashSet<IDamageable> hitSet = _phase == Phase.Outbound ? _hitOut : _hitBack;
            int count = Physics.OverlapSphereNonAlloc(transform.position, _settings.HitRadius, _buffer,
                _settings.TargetMask, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                Collider collider = _buffer[i];
                if (Mathf.Abs(collider.bounds.center.y - _owner.position.y) > _settings.FloorHeightTolerance) continue;
                Vector3 targetPoint = collider.bounds.center;
                Vector3 sight = targetPoint - transform.position;
                float sightDistance = sight.magnitude;
                if (sightDistance > 0.1f && Physics.Raycast(transform.position, sight / sightDistance, sightDistance,
                    _settings.ObstacleMask, QueryTriggerInteraction.Ignore)) continue;
                IDamageable damageable = collider.GetComponentInParent<IDamageable>();
                if (damageable == null || damageable.IsDead || hitSet.Contains(damageable)) continue;

                hitSet.Add(damageable);
                float amount = Mathf.Max(_settings.MinDamage, _settings.BaseDamage - _settings.DamageFalloffPerHit * _hitCount);
                _hitCount++;
                Vector3 direction = collider.bounds.center - transform.position;
                direction.y = 0f;
                direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : _owner.forward;
                damageable.TakeDamage(new DamageInfo(amount, transform.position, direction, _settings.Knockback, _owner.gameObject));
                _onHit?.Invoke();
            }
        }

        void Finish()
        {
            _phase = Phase.Done;
            _onReturned?.Invoke(this);
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (_phase != Phase.Done && _onReturned != null && _owner)
            {
                _phase = Phase.Done;
                _onReturned.Invoke(this);
            }
        }
    }
}
