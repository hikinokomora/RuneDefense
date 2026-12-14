using System.Collections.Generic;
using RuneDefense.Gameplay.Core;
using RuneDefense.Gameplay.Data;
using UnityEngine;

namespace RuneDefense.Gameplay.Combat
{
    /// <summary>
    /// Pooled defender standing on one board cell. Tick does cooldown, progress-first targeting and
    /// the attack itself; no physics, no allocations, no engine callbacks.
    /// </summary>
    public sealed class Unit : MonoBehaviour
    {
        private const float MinCellSize = 0.001f;

        private UnitDefinition definition;
        private BoardGrid grid;
        private EnemyRegistry registry;
        private UnitEventRouter router;

        private Vector2Int cell;
        private Vector3 worldPosition;
        private float cellSize;
        private int level;
        private float cooldown;
        private bool active;
        private bool carried;
        private bool pendingImpact;
        private float impactTimer;

        /// <summary>Definition this pooled instance was created for (set by the scene-side pool).</summary>
        public UnitDefinition PoolDefinition { get; set; }

        /// <summary>Merge level, 1..3.</summary>
        public int Level => level;

        /// <summary>Balance data this unit was built from.</summary>
        public UnitDefinition Definition => definition;

        /// <summary>Board cell occupied by the unit.</summary>
        public Vector2Int Cell => cell;

        /// <summary>False once the unit returned to the pool or merged into another unit.</summary>
        public bool IsActive => active;

        /// <summary>Snaps the unit onto its cell and starts the cooldown fresh.</summary>
        public void Initialize(UnitDefinition definition, BoardGrid grid, Vector2Int cell,
            EnemyRegistry registry, UnitEventRouter router)
        {
            this.definition = definition;
            this.grid = grid;
            this.cell = cell;
            this.registry = registry;
            this.router = router;

            cellSize = grid != null ? grid.CellSize : 0.08f;
            if (cellSize < MinCellSize) cellSize = MinCellSize;

            worldPosition = grid != null ? grid.CellToWorld(cell) : transform.position;
            transform.position = worldPosition;

            level = 1;
            cooldown = 0f;
            active = true;
            carried = false;
            pendingImpact = false;
            transform.localScale = Vector3.one;

            gameObject.SetActive(true);
        }

        /// <summary>Runs cooldown, target selection and the attack or aura tick for this frame.</summary>
        public void Tick(float deltaTime)
        {
            if (!active || carried || definition == null) return;

            float dt = deltaTime > 0f ? deltaTime : 0f;

            if (pendingImpact)
            {
                impactTimer -= dt;
                if (impactTimer <= 0f) LandImpact();
            }

            switch (definition.attackKind)
            {
                case UnitAttackKind.SingleTarget:
                case UnitAttackKind.SplashAtTarget:
                    TickSingleTarget(dt);
                    break;
                case UnitAttackKind.Meteor:
                    TickMeteor(dt);
                    break;
                case UnitAttackKind.AreaOfEffect:
                    TickAreaOfEffect(dt);
                    break;
                case UnitAttackKind.SlowAura:
                    TickSlowAura(dt);
                    break;
            }
        }

        /// <summary>World position of the last enemy this unit hit (for projectile visuals).</summary>
        internal void Reposition(Matrix4x4 delta)
        {
            worldPosition = grid.CellToWorld(cell);
            cellSize = grid.CellSize;
            LastTargetPosition = delta.MultiplyPoint3x4(LastTargetPosition);
        }

        public Vector3 LastTargetPosition { get; private set; }

        /// <summary>True while a hand or pointer carries the unit; it does not attack meanwhile.</summary>
        public bool IsCarried => carried;

        /// <summary>Adds merge levels (result of merging), capped at the maximum level.</summary>
        public void AddLevels(int amount)
        {
            if (!active || definition == null || amount <= 0) return;
            level = Mathf.Min(UnitStats.MaxLevel, level + amount);
            var scale = 1f + 0.12f * (level - 1);
            transform.localScale = new Vector3(scale, scale, scale);
        }

        public void SetCarried(bool value)
        {
            carried = value;
            if (!value) cooldown = 0f;
        }

        /// <summary>Snaps the unit onto a cell; the grid occupancy is handled by the caller.</summary>
        public void Relocate(Vector2Int newCell)
        {
            cell = newCell;
            worldPosition = grid != null ? grid.CellToWorld(newCell) : transform.position;
            transform.position = worldPosition;
        }

        /// <summary>Clears runtime references and values; called before the object returns to its pool.</summary>
        public void ResetForPool()
        {
            definition = null;
            grid = null;
            registry = null;
            cell = Vector2Int.zero;
            worldPosition = Vector3.zero;
            level = 1;
            cooldown = 0f;
            active = false;
            carried = false;
            pendingImpact = false;
        }

        private void TickSingleTarget(float dt)
        {
            cooldown -= dt;
            if (cooldown > 0f || pendingImpact) return;

            float radiusMeters = UnitStats.Radius(definition, level) * cellSize;
            Enemy target = registry != null ? registry.FindBestTarget(worldPosition, radiusMeters, definition.hitsFlying) : null;
            if (target == null || !target.IsAlive) return;

            cooldown = UnitStats.AttackInterval(definition, level);

            // Turn to face the target (yaw only); the model's +Z is its front.
            LastTargetPosition = target.transform.position;
            Vector3 toTarget = LastTargetPosition - worldPosition;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(toTarget, Vector3.up);

            float damage = UnitStats.Damage(definition, level);
            if (definition.attackKind == UnitAttackKind.SplashAtTarget && definition.castDelaySeconds > 0f)
            {
                // Lobbed shot: aim where the target will be when the stone lands.
                EnemyDefinition enemyDefinition = target.Definition;
                float lead = enemyDefinition != null ? enemyDefinition.speedCellsPerSecond * cellSize * definition.castDelaySeconds : 0f;
                LastTargetPosition += target.transform.forward * lead;
                impactTimer = definition.castDelaySeconds;
                pendingImpact = true;
            }
            else if (definition.attackKind == UnitAttackKind.SplashAtTarget)
            {
                HitArea(LastTargetPosition, definition.aoeRadiusCells * cellSize, damage);
            }
            else
            {
                if (damage > 0f) target.ApplyHit(damage, definition.projectile);
                if (definition.slowFactor > 0f) target.ApplySlow(definition.slowFactor, 1.5f);
            }

            UnitEventRouter r = router;
            if (r != null && r.OnAttack != null) r.OnAttack(this);

            if (target.Hp <= 0f && r != null && r.OnKill != null) r.OnKill(this, target);
        }

        /// <summary>Meteor: pick the enemy with the most neighbours in range, land after the cast delay.</summary>
        private void TickMeteor(float dt)
        {
            cooldown -= dt;
            if (cooldown > 0f || pendingImpact || registry == null) return;

            float range = UnitStats.Radius(definition, level) * cellSize;
            float sqrRange = range * range;
            float splash = definition.aoeRadiusCells * cellSize;
            float sqrSplash = splash * splash;
            List<Enemy> enemies = registry.Active;
            Enemy best = null;
            int bestCount = 0;

            for (int i = 0; i < enemies.Count; i++)
            {
                Enemy candidate = enemies[i];
                if (candidate == null || !candidate.IsAlive) continue;
                if (candidate.IsFlying && !definition.hitsFlying) continue;
                Vector3 p = candidate.transform.position;
                if ((p - worldPosition).sqrMagnitude > sqrRange) continue;

                int count = 0;
                for (int j = 0; j < enemies.Count; j++)
                {
                    Enemy other = enemies[j];
                    if (other != null && other.IsAlive && (other.transform.position - p).sqrMagnitude <= sqrSplash) count++;
                }

                if (count <= bestCount) continue;
                bestCount = count;
                best = candidate;
            }

            if (best == null) return;
            cooldown = UnitStats.AttackInterval(definition, level);
            // Aim ahead along the walking direction so the meteor meets the group.
            LastTargetPosition = best.transform.position + best.transform.forward * (cellSize * 0.4f);
            impactTimer = definition.castDelaySeconds;
            pendingImpact = true;

            Vector3 toTarget = LastTargetPosition - worldPosition;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(toTarget, Vector3.up);

            UnitEventRouter r = router;
            if (r != null && r.OnAttack != null) r.OnAttack(this);
        }

        private void LandImpact()
        {
            pendingImpact = false;
            HitArea(LastTargetPosition, definition.aoeRadiusCells * cellSize, UnitStats.Damage(definition, level));
            UnitEventRouter r = router;
            if (r != null && r.OnImpact != null) r.OnImpact(this, LastTargetPosition);
        }

        private void HitArea(Vector3 center, float radius, float damage)
        {
            if (registry == null || damage <= 0f) return;
            float sqr = radius * radius;
            List<Enemy> enemies = registry.Active;
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                Enemy enemy = enemies[i];
                if (enemy == null || !enemy.IsAlive) continue;
                if (enemy.IsFlying && !definition.hitsFlying) continue;
                Vector3 d = enemy.transform.position - center;
                d.y = 0f;
                if (d.sqrMagnitude > sqr) continue;
                enemy.ApplyHit(damage, definition.projectile);
            }
        }

        private void TickAreaOfEffect(float dt)
        {
            cooldown -= dt;
            if (cooldown > 0f) return;

            cooldown = UnitStats.AttackInterval(definition, level);

            float damage = UnitStats.Damage(definition, level);
            if (damage <= 0f || registry == null) return;

            float aoeMeters = UnitStats.Radius(definition, level) * cellSize;
            float sqrRadius = aoeMeters * aoeMeters;
            List<Enemy> enemies = registry.Active;
            bool hitAny = false;

            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                Enemy enemy = enemies[i];
                if (enemy == null || !enemy.IsAlive) continue;
                if (enemy.IsFlying && !definition.hitsFlying) continue;
                if ((enemy.transform.position - worldPosition).sqrMagnitude > sqrRadius) continue;

                enemy.ApplyHit(damage);
                hitAny = true;
            }

            if (!hitAny) return;

            UnitEventRouter r = router;
            if (r != null && r.OnAttack != null) r.OnAttack(this);
        }

        private void TickSlowAura(float dt)
        {
            float radiusMeters = UnitStats.Radius(definition, level) * cellSize;
            float sqrRadius = radiusMeters * radiusMeters;
            float duration = UnitStats.AttackInterval(definition, level);
            float strength = definition.slowFactor;
            List<Enemy> enemies = registry != null ? registry.Active : null;
            bool slowedAny = false;

            if (enemies != null && strength > 0f)
            {
                for (int i = enemies.Count - 1; i >= 0; i--)
                {
                    Enemy enemy = enemies[i];
                    if (enemy == null || !enemy.IsAlive) continue;
                    if (enemy.IsFlying && !definition.hitsFlying) continue;
                    if ((enemy.transform.position - worldPosition).sqrMagnitude > sqrRadius) continue;

                    enemy.ApplySlow(strength, duration * 1.5f);
                    slowedAny = true;
                }
            }

            cooldown -= dt;
            if (!slowedAny || cooldown > 0f) return;

            cooldown = duration;

            UnitEventRouter r = router;
            if (r != null && r.OnAttack != null) r.OnAttack(this);
        }
    }
}
