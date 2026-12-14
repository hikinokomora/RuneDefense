using System;
using RuneDefense.Gameplay.Core;
using RuneDefense.Gameplay.Data;
using UnityEngine;

namespace RuneDefense.Gameplay.Combat
{
    /// <summary>
    /// Pooled enemy that walks a precomputed route. Movement is pure arithmetic on a distance scalar;
    /// no physics, no NavMesh, no allocations in <see cref="Tick"/>.
    /// </summary>
    public sealed class Enemy : MonoBehaviour
    {
        private const float MinCellSize = 0.001f;

        private EnemyDefinition definition;
        private PathRoute route;
        private EnemyRegistry registry;
        private EnemyEventRouter router;
        private int portalIndex;

        private float hp;
        private float maxHp;
        private float routeDistance;
        private float slowPercent;
        private float slowTimeLeft;
        private float hastePercent;
        private float hasteTimeLeft;
        private bool alive;

        /// <summary>Current health.</summary>
        public float Hp => hp;

        /// <summary>Health at spawn, taken from the definition.</summary>
        public float MaxHp => maxHp;

        /// <summary>False once killed or after reaching the crystal.</summary>
        public bool IsAlive => alive;

        /// <summary>Distance walked along the route in metres.</summary>
        internal void RescaleProgress(float ratio) => routeDistance *= ratio;

        public float RouteDistance => routeDistance;

        /// <summary>Balance data this enemy was spawned from.</summary>
        public EnemyDefinition Definition => definition;

        /// <summary>Index of the portal (route) the enemy walks from.</summary>
        public int PortalIndex => portalIndex;

        /// <summary>Active slow strength, 0.45 means -45% speed.</summary>
        public float SlowPercent => slowPercent;

        /// <summary>Total route length; zero when no route was supplied.</summary>
        public float RouteLength => route != null ? route.Length : 0f;

        /// <summary>Resets state, registers in the registry and places the enemy at the portal.</summary>
        public void Initialize(EnemyDefinition definition, PathRoute route, int portalIndex,
            EnemyRegistry registry, EnemyEventRouter router, float healthMultiplier = 1f)
        {
            this.definition = definition;
            this.route = route;
            this.portalIndex = portalIndex;
            this.registry = registry;
            this.router = router;

            maxHp = definition != null ? Mathf.Max(1f, definition.maxHealth * Mathf.Max(0.01f, healthMultiplier)) : 1f;
            hp = maxHp;
            routeDistance = 0f;
            slowPercent = 0f;
            slowTimeLeft = 0f;
            hastePercent = 0f;
            hasteTimeLeft = 0f;
            alive = true;

            gameObject.SetActive(true);
            if (route != null)
            {
                transform.position = route.EvaluatePosition(0f);
                Vector3 forward = route.EvaluateForward(0f);
                if (forward.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            }

            if (registry != null) registry.Register(this);
        }

        /// <summary>Advances along the route, expires slow and reports arrival at the crystal.</summary>
        public void Tick(float deltaTime)
        {
            if (!alive || definition == null || route == null) return;

            float dt = deltaTime > 0f ? deltaTime : 0f;

            if (slowTimeLeft > 0f)
            {
                slowTimeLeft -= dt;
                if (slowTimeLeft <= 0f)
                {
                    slowTimeLeft = 0f;
                    slowPercent = 0f;
                }
            }

            if (hasteTimeLeft > 0f)
            {
                hasteTimeLeft -= dt;
                if (hasteTimeLeft <= 0f)
                {
                    hasteTimeLeft = 0f;
                    hastePercent = 0f;
                }
            }

            float cellSize = registry != null ? registry.CellSize : 0.08f;
            if (cellSize < MinCellSize) cellSize = MinCellSize;

            float metersPerSecond = definition.speedCellsPerSecond * (1f - slowPercent) * (1f + hastePercent) * cellSize;
            routeDistance += metersPerSecond * dt;

            transform.position = route.EvaluatePosition(routeDistance);

            Vector3 forward = route.EvaluateForward(routeDistance);
            if (forward.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(forward, Vector3.up);

            if (routeDistance >= route.Length) ReachedCrystal();
        }

        /// <summary>Flies above the road (bats); only some defenders reach it.</summary>
        public bool IsFlying => definition != null && definition.flying;

        /// <summary>Unit hit: a shield blocks part of arrows and bolts, then armor reduces it.</summary>
        public void ApplyHit(float amount, bool projectile = false)
        {
            if (definition != null)
            {
                if (projectile && definition.projectileBlock > 0f) amount *= 1f - definition.projectileBlock;
                amount = definition.DamageAfterArmor(amount);
            }

            ApplyDamage(amount);
        }

        /// <summary>Applies damage as is (armor ignored); kills the enemy when health reaches zero.</summary>
        public void ApplyDamage(float amount)
        {
            if (!alive || amount <= 0f) return;

            float applied = amount < hp ? amount : hp;
            hp -= applied;

            EnemyEventRouter r = router;
            if (r != null && r.OnDamaged != null) r.OnDamaged(this, applied);

            if (hp <= 0f) Die();
        }

        /// <summary>Weakest-wins slow: the strongest factor and the longest remaining time are kept.</summary>
        public void ApplySlow(float slowFactorChange, float durationSeconds)
        {
            if (!alive || definition == null) return;
            if (definition.immuneToSlow) return;
            if (slowFactorChange <= 0f || durationSeconds <= 0f) return;

            float strength = Mathf.Clamp(slowFactorChange, 0f, 0.95f);
            if (strength > slowPercent) slowPercent = strength;
            if (durationSeconds > slowTimeLeft) slowTimeLeft = durationSeconds;
        }

        /// <summary>Speed-up (dragon fire on the road): the strongest bonus and the longest time are kept.</summary>
        public void ApplyHaste(float bonus, float durationSeconds)
        {
            if (!alive || bonus <= 0f || durationSeconds <= 0f) return;
            if (bonus > hastePercent) hastePercent = bonus;
            if (durationSeconds > hasteTimeLeft) hasteTimeLeft = durationSeconds;
        }

        /// <summary>Clears every runtime reference and value; called before the object returns to its pool.</summary>
        public void ResetForPool()
        {
            definition = null;
            route = null;
            registry = null;
            portalIndex = 0;
            hp = 0f;
            maxHp = 0f;
            routeDistance = 0f;
            slowPercent = 0f;
            slowTimeLeft = 0f;
            hastePercent = 0f;
            hasteTimeLeft = 0f;
            alive = false;
        }

        private void Die()
        {
            alive = false;
            hp = 0f;

            if (registry != null) registry.Unregister(this);

            EnemyEventRouter r = router;
            if (r != null && r.OnDied != null)
            {
                r.OnDied(this);
                return;
            }

            gameObject.SetActive(false);
        }

        private void ReachedCrystal()
        {
            alive = false;

            if (registry != null) registry.Unregister(this);

            EnemyEventRouter r = router;
            if (r != null && r.OnReachedCrystal != null)
            {
                r.OnReachedCrystal(this);
                return;
            }

            gameObject.SetActive(false);
        }
    }
}
