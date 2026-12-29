using System;
using System.Collections.Generic;

namespace Game.Battle
{
    public enum BattleOutcome { Ongoing, Won, Lost }

    // 九宮格編號為 1–9，從左到右、從上到下。只有玩家佔據格子。
    public sealed class BattleData
    {
        public Combatant Player { get; }
        public Combatant Enemy { get; }
        public int PlayerCell { get; internal set; }
        public int Round { get; internal set; } = 1;
        public int EnemyHitsOnCurrentIntent { get; internal set; }
        public int HitsToAdvance => EnemyDefinition.hitsToAdvance;
        public BattleOutcome Outcome => !Player.IsAlive ? BattleOutcome.Lost :
            !Enemy.IsAlive ? BattleOutcome.Won : BattleOutcome.Ongoing;

        internal EnemyDefinition EnemyDefinition { get; }
        internal int NextActionIndex { get; set; }
        internal bool CurrentIntentRevealed { get; set; }
        internal BattleData(Combatant player, Combatant enemy, EnemyDefinition definition, int playerCell)
        {
            Player = player;
            Enemy = enemy;
            EnemyDefinition = definition;
            PlayerCell = playerCell;
        }
    }

    public sealed class Combatant
    {
        private readonly Dictionary<string, ActiveStatus> statuses = new Dictionary<string, ActiveStatus>();

        public string Id { get; }
        public int MaxHp { get; }
        public int Hp { get; private set; }
        public int Armor { get; internal set; }
        public bool IsAlive => Hp > 0;

        internal Combatant(string id, int maxHp)
        {
            Id = id;
            MaxHp = maxHp;
            Hp = maxHp;
        }

        public int GetStatusStacks(string id) => statuses.TryGetValue(id, out var status) ? status.Stacks : 0;

        public int GetStatusTurns(string id) => statuses.TryGetValue(id, out var status) ? status.TurnsLeft : 0;

        internal bool HasStatusRule(StatusRule rule)
        {
            foreach (var status in statuses.Values)
                if (status.Definition.effect == rule) return true;
            return false;
        }

        internal int TakeAttack(int damage)
        {
            int absorbed = Math.Min(Armor, damage);
            Armor -= absorbed;
            return LoseHp(damage - absorbed);
        }

        internal int ModifyAttack(int baseDamage)
        {
            long damage = baseDamage;
            foreach (var status in statuses.Values)
            {
                if (status.Definition.effect == StatusRule.AttackDamage)
                    damage += (long)status.Stacks * status.Definition.amountPerStack;
            }
            return (int)Math.Clamp(damage, 0, int.MaxValue);
        }

        internal void ApplyStatus(StatusDefinition definition, int stacks, bool appliedOnOwnTurn)
        {
            if (!statuses.TryGetValue(definition.id, out var active))
            {
                active = new ActiveStatus(definition);
                statuses.Add(definition.id, active);
            }
            active.Stacks = (int)Math.Min((long)active.Stacks + stacks, definition.maxStacks);
            active.TurnsLeft = definition.durationTurns;
            active.AppliedOnOwnTurn = appliedOnOwnTurn;
        }

        // 新施加或刷新的自身狀態從下次自身回合才開始計時。
        internal int EndTurn()
        {
            int damageTaken = 0;
            var expired = new List<string>();
            foreach (var pair in statuses)
            {
                var status = pair.Value;
                if (status.AppliedOnOwnTurn)
                {
                    status.AppliedOnOwnTurn = false;
                    continue;
                }

                if (status.Definition.effect == StatusRule.TurnEndDamage)
                {
                    long damage = (long)status.Stacks * status.Definition.amountPerStack;
                    damageTaken += LoseHp((int)Math.Min(damage, int.MaxValue));
                }

                if (--status.TurnsLeft == 0) expired.Add(pair.Key);
            }

            foreach (string id in expired) statuses.Remove(id);
            return damageTaken;
        }

        private int LoseHp(int damage)
        {
            int lost = Math.Min(Hp, damage);
            Hp -= lost;
            return lost;
        }

        private sealed class ActiveStatus
        {
            public StatusDefinition Definition { get; }
            public int Stacks { get; set; }
            public int TurnsLeft { get; set; }
            public bool AppliedOnOwnTurn { get; set; }

            public ActiveStatus(StatusDefinition definition) => Definition = definition;
        }
    }
}
