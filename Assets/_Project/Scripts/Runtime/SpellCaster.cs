using System;
using System.Collections.Generic;
using RuneDefense.Gameplay.Combat;
using RuneDefense.Gameplay.Data;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Player spells: mana, cooldowns (on the play clock, so pause freezes them), the meteor's delayed
    /// impact, ice zones that keep slowing whatever walks in, and chain lightning. Hands, pointer and keys
    /// all go through <see cref="TryCast"/>. Fixed arrays, no allocations per cast.
    /// </summary>
    public sealed class SpellCaster : MonoBehaviour
    {
        private const int MaxMeteors = 4;
        private const int MaxZones = 3;
        private const int MaxChain = 8;

        [SerializeField] private GameRuntime runtime;
        [SerializeField] private SpellDefinition[] spells = new SpellDefinition[3];

        private struct PendingMeteor
        {
            public SpellDefinition Spell;
            public Vector3 Point;
            public float At;
            public bool Active;
        }

        private struct Zone
        {
            public SpellDefinition Spell;
            public Vector3 Point;
            public float Until;
            public bool Active;
        }

        private float[] _readyAt;
        private readonly PendingMeteor[] _meteors = new PendingMeteor[MaxMeteors];
        private readonly Zone[] _zones = new Zone[MaxZones];
        private readonly Enemy[] _chain = new Enemy[MaxChain];
        private float _clock;
        private SpellFx _fx;
        private CombatFx _combat;
        private AudioDirector _audio;

        /// <summary>Raised after a successful cast (spell, point).</summary>
        public event Action<SpellDefinition, Vector3> Cast;

        /// <summary>Something besides enemies that spells can hit (the dragon): point, radius, damage → hit.</summary>
        public Func<Vector3, float, float, bool> ExtraTarget { get; set; }

        public SpellDefinition[] Spells => spells;
        public int CastCount { get; private set; }
        /// <summary>Enemies struck by the last chain lightning.</summary>
        public int LastChainHits { get; private set; }

        internal void Reposition(Matrix4x4 delta, float ratio)
        {
            for (var i = 0; i < _meteors.Length; i++)
                if (_meteors[i].Active) _meteors[i].Point = delta.MultiplyPoint3x4(_meteors[i].Point);
            for (var i = 0; i < _zones.Length; i++)
                if (_zones[i].Active) _zones[i].Point = delta.MultiplyPoint3x4(_zones[i].Point);
            _fx?.Reposition(delta, ratio);
        }

        private void Awake()
        {
            _readyAt = new float[spells.Length];
        }

        // Pools are created up front so the first cast does not instantiate anything.
        private void Start() => EnsureFx();

        private void EnsureFx()
        {
            if (_fx == null)
            {
                _fx = GetComponent<SpellFx>();
                if (_fx == null) _fx = gameObject.AddComponent<SpellFx>();
            }

            if (runtime != null) _fx.SetScale(runtime.BoardTransform.lossyScale.x);
            if (_combat == null) _combat = GetComponent<CombatFx>();
            if (_audio == null) _audio = GetComponent<AudioDirector>();
        }

        private int IndexOf(SpellDefinition spell)
        {
            for (var i = 0; i < spells.Length; i++) if (spells[i] == spell) return i;
            return -1;
        }

        /// <summary>Seconds until the spell is ready again.</summary>
        public float CooldownLeft(SpellDefinition spell)
        {
            var i = IndexOf(spell);
            return i < 0 ? 0f : Mathf.Max(0f, _readyAt[i] - _clock);
        }

        public bool CanCast(SpellDefinition spell, out string reason)
        {
            reason = null;
            if (spell == null || runtime == null || !runtime.CanInteract) return false;
            if (!IsOpen(spell)) { reason = spell.displayNameRu + " откроется на следующих заставах"; return false; }
            if (CooldownLeft(spell) > 0f) { reason = spell.displayNameRu + ": ещё " + Mathf.CeilToInt(CooldownLeft(spell)) + " с"; return false; }
            if (!runtime.CanAfford(Cost(spell))) { reason = "Не хватает маны: " + spell.displayNameRu + " — " + Cost(spell); return false; }
            return true;
        }

        /// <summary>Mana cost after the rune-economy talent.</summary>
        public int Cost(SpellDefinition spell) => spell == null ? 0 : Mathf.Max(5, spell.manaCost - (runtime != null ? runtime.SpellDiscount : 0));

        /// <summary>Open on this map (spells unlock in stand order).</summary>
        public bool IsOpen(SpellDefinition spell)
        {
            var index = IndexOf(spell);
            return index >= 0 && (runtime == null || index < runtime.OpenSpells);
        }

        /// <summary>Casts at a point on the board surface; refuses (with a notice) when not possible.</summary>
        public bool TryCast(SpellDefinition spell, Vector3 point)
        {
            if (!CanCast(spell, out var reason))
            {
                if (reason != null) runtime.Notify(reason);
                return false;
            }

            EnsureFx();
            var cell = runtime.Grid.CellSize;
            var radius = spell.radiusCells * cell;
            switch (spell.kind)
            {
                case SpellKind.Meteor:
                    for (var i = 0; i < _meteors.Length; i++)
                    {
                        if (_meteors[i].Active) continue;
                        _meteors[i] = new PendingMeteor { Spell = spell, Point = point, At = _clock + spell.delaySeconds, Active = true };
                        break;
                    }

                    _combat?.Meteor(point, runtime.BoardTransform.forward, radius, spell.delaySeconds, 0.045f);
                    _audio?.Play(AudioDirector.Sfx.MeteorCast, point);
                    break;
                case SpellKind.IceWall:
                    for (var i = 0; i < _zones.Length; i++)
                    {
                        if (_zones[i].Active) continue;
                        _zones[i] = new Zone { Spell = spell, Point = point, Until = _clock + spell.durationSeconds, Active = true };
                        break;
                    }

                    _fx.IceField(point, radius, spell.durationSeconds, spell.color);
                    _audio?.Play(AudioDirector.Sfx.IceWall, point);
                    break;
                case SpellKind.ChainLightning:
                    if (!Lightning(spell, point, radius, cell))
                    {
                        runtime.Notify("Молнии некуда ударить");
                        return false;
                    }

                    _audio?.Play(AudioDirector.Sfx.Lightning, point);
                    break;
            }

            runtime.SpendMana(Cost(spell));
            _readyAt[IndexOf(spell)] = _clock + spell.cooldownSeconds;
            CastCount++;
            Debug.Log($"[Spell] {spell.name} at {point}");
            Cast?.Invoke(spell, point);
            return true;
        }

        private bool Lightning(SpellDefinition spell, Vector3 point, float radius, float cell)
        {
            var count = 0;
            var current = Nearest(point, radius, count);
            var scale = runtime.BoardTransform.lossyScale.x;
            var up = Vector3.up * (0.02f * scale);
            if (current == null)
            {
                // No enemy: the dragon can still be struck.
                if (ExtraTarget == null || !ExtraTarget(point, radius * 2f, spell.damage)) return false;
                _fx.Lightning(point + Vector3.up * (0.45f * scale), point + up, spell.color);
                return true;
            }

            var damage = spell.damage;
            var from = current.transform.position + Vector3.up * (0.45f * scale);
            while (current != null && count < Mathf.Min(MaxChain, spell.chainCount + 1))
            {
                var at = current.transform.position + up;
                _fx.Lightning(from, at, spell.color);
                _combat?.Flash(current.transform.position, cell * 0.8f, spell.color, 0.3f, false);
                _chain[count++] = current;
                current.ApplyDamage(damage);
                damage *= spell.chainFalloff;
                from = at;
                current = Nearest(at, spell.chainRangeCells * cell, count);
            }

            ExtraTarget?.Invoke(point, radius * 2f, spell.damage * 0.5f);
            LastChainHits = count;
            for (var i = 0; i < count; i++) _chain[i] = null;
            return true;
        }

        // Living enemy nearest to the point (horizontally) within the radius, not already in the chain.
        private Enemy Nearest(Vector3 point, float radius, int chained)
        {
            Enemy best = null;
            var bestSqr = radius * radius;
            List<Enemy> active = runtime.Context.Registry.Active;
            for (var i = 0; i < active.Count; i++)
            {
                var enemy = active[i];
                if (enemy == null || !enemy.IsAlive) continue;
                var skip = false;
                for (var c = 0; c < chained; c++) if (_chain[c] == enemy) skip = true;
                if (skip) continue;
                var d = enemy.transform.position - point;
                d.y = 0f;
                var sqr = d.sqrMagnitude;
                if (sqr >= bestSqr) continue;
                bestSqr = sqr;
                best = enemy;
            }

            return best;
        }

        private void Update()
        {
            if (runtime == null || runtime.Context == null || runtime.State != GameRuntime.Flow.Playing) return;
            _clock += Time.deltaTime;
            var cell = runtime.Grid.CellSize;
            List<Enemy> active = runtime.Context.Registry.Active;

            for (var m = 0; m < _meteors.Length; m++)
            {
                if (!_meteors[m].Active || _clock < _meteors[m].At) continue;
                var meteor = _meteors[m];
                _meteors[m].Active = false;
                var radius = meteor.Spell.radiusCells * cell;
                var sqr = radius * radius;
                for (var i = active.Count - 1; i >= 0; i--)
                {
                    var enemy = active[i];
                    if (enemy == null || !enemy.IsAlive) continue;
                    var d = enemy.transform.position - meteor.Point;
                    d.y = 0f;
                    if (d.sqrMagnitude <= sqr) enemy.ApplyHit(meteor.Spell.damage);
                }

                ExtraTarget?.Invoke(meteor.Point, radius, meteor.Spell.damage);
                _combat?.MeteorBlast(meteor.Point, radius);
                _audio?.Play(AudioDirector.Sfx.MeteorImpact, meteor.Point);
            }

            for (var z = 0; z < _zones.Length; z++)
            {
                if (!_zones[z].Active) continue;
                if (_clock >= _zones[z].Until) { _zones[z].Active = false; continue; }
                var zone = _zones[z];
                var radius = zone.Spell.radiusCells * cell;
                var sqr = radius * radius;
                for (var i = 0; i < active.Count; i++)
                {
                    var enemy = active[i];
                    if (enemy == null || !enemy.IsAlive) continue;
                    var d = enemy.transform.position - zone.Point;
                    d.y = 0f;
                    if (d.sqrMagnitude <= sqr) enemy.ApplySlow(zone.Spell.slowFactor, 0.4f);
                }
            }
        }
    }
}
