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

            gameObject.SetActive(true);
        }

        /// <summary>Runs cooldown, target selection and the attack or aura tick for this frame.</summary>
        public void Tick(float deltaTime)
        {
            if (!active || definition == null) return;

            float dt = deltaTime > 0f ? deltaTime : 0f;

            switch (definition.attackKind)
            {
                case UnitAttackKind.SingleTarget:
                    TickSingleTarget(dt);
                    break;
                case UnitAttackKind.AreaOfEffect:
                    TickAreaOfEffect(dt);
                    break;
                case UnitAttackKind.SlowAura:
                    TickSlowAura(dt);
                    break;
            }
        }

        /// <summary>
        /// Merges another unit of the same definition into this one: level +1, the other unit is released.
        /// </summary>
        /// <summary>Raises the unit level by one (merge result); returns false at max level.</summary>
        public bool TryUpgrade()
        {
            if (!active || definition == null) return false;
            if (level >= UnitStats.MaxLevel) return false;

            level++;
            var scale = 1f + 0.08f * (level - 1);
            transform.localScale = new Vector3(scale, scale, scale);
            return true;
        }

        public bool TryMerge(Unit other)
        {
            if (!active || other == null || other == this || !other.active) return false;
            if (definition == null || other.definition != definition) return false;
            if (level >= UnitStats.MaxLevel) return false;

            level++;

            if (grid != null) grid.Release(other.cell);
            other.active = false;

            UnitEventRouter r = router;
            if (r != null && r.OnReleased != null)
            {
                r.OnReleased(other);
                return true;
            }

            other.gameObject.SetActive(false);
            return true;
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
        }

        private void TickSingleTarget(float dt)
        {
            cooldown -= dt;
            if (cooldown > 0f) return;

            float radiusMeters = UnitStats.Radius(definition, level) * cellSize;
            Enemy target = registry != null ? registry.FindBestTarget(worldPosition, radiusMeters) : null;
            if (target == null || !target.IsAlive) return;

            cooldown = UnitStats.AttackInterval(definition, level);

            float damage = UnitStats.Damage(definition, level);
            if (damage > 0f) target.ApplyDamage(damage);

            UnitEventRouter r = router;
            if (r != null && r.OnAttack != null) r.OnAttack(this);

            if (target.Hp <= 0f && r != null && r.OnKill != null) r.OnKill(this, target);
        }

        private void TickAreaOfEffect(float dt)
        {
            cooldown -= dt;
            if (cooldown > 0f) return;

            cooldown = UnitStats.AttackInterval(definition, level);

            float damage = UnitStats.Damage(definition, level);
            if (damage <= 0f || registry == null) return;

            float aoeMeters = Mathf.Max(0f, definition.aoeRadiusCells) * cellSize;
            float sqrRadius = aoeMeters * aoeMeters;
            List<Enemy> enemies = registry.Active;
            bool hitAny = false;

            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                Enemy enemy = enemies[i];
                if (enemy == null || !enemy.IsAlive) continue;
                if ((enemy.transform.position - worldPosition).sqrMagnitude > sqrRadius) continue;

                enemy.ApplyDamage(damage);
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
