using System;
using System.Collections.Generic;

namespace Game.Battle
{
    public enum EnemyIntentIndicator { Attack, StrongAttack, Guard, Buff, Debuff, Stunned, Unknown }

    // 顯示用的意圖快照。未知與暈眩都不揭示原本的行動資料。
    public readonly struct EnemyIntent
    {
        public string Id { get; }
        public EnemyActionKind? Kind { get; }
        public EnemyIntentIndicator Indicator { get; }
        public IReadOnlyList<int> Cells { get; }
        public int DamageMin { get; }
        public int DamageMax { get; }
        public bool GenerateArmor { get; }
        public int Armor { get; }

        internal EnemyIntent(EnemyIntentIndicator indicator)
        {
            this = default;
            Indicator = indicator;
            Cells = Array.Empty<int>();
        }

        internal EnemyIntent(EnemyActionDefinition action, Combatant enemy)
        {
            Id = action.id;
            Kind = action.actionType;
            Cells = Array.AsReadOnly(action.cells);
            Indicator = action.actionType switch
            {
                EnemyActionKind.Attack => action.strongAttack ? EnemyIntentIndicator.StrongAttack : EnemyIntentIndicator.Attack,
                EnemyActionKind.Guard => EnemyIntentIndicator.Guard,
                EnemyActionKind.Buff => EnemyIntentIndicator.Buff,
                EnemyActionKind.Debuff => EnemyIntentIndicator.Debuff,
                _ => throw new ArgumentOutOfRangeException(nameof(action))
            };
            DamageMin = action.actionType == EnemyActionKind.Attack ? enemy.ModifyAttack(action.damageMin) : 0;
            DamageMax = action.actionType == EnemyActionKind.Attack ? enemy.ModifyAttack(action.damageMax) : 0;
            GenerateArmor = action.generateArmor;
            Armor = GenerateArmor ? action.armor : 0;
        }
    }

    public sealed class BattleRoundResult
    {
        public EnemyIntent? EnemyAction { get; internal set; }
        public bool OutOfRange { get; internal set; }
        public int EnemyAttackDamage { get; internal set; }
        public int PlayerStatusDamage { get; internal set; }
        public int EnemyStatusDamage { get; internal set; }
        public int EnemyArmorGenerated { get; internal set; }
    }

    public sealed class BattleCardResult
    {
        public EnemyIntent? TriggeredIntent { get; internal set; }
        public int DamageToPlayer { get; internal set; }
        public int DamageToEnemy { get; internal set; }
    }

    public sealed class BattleManager
    {
        private const int PreviewCount = 10;
        private readonly BattleSettings settings;
        private readonly Random random;

        public BattleData State { get; private set; }

        public BattleManager(BattleSettings settings, int? seed = null)
        {
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            random = seed.HasValue ? new Random(seed.Value) : new Random();
        }

        public BattleData StartBattle(string enemyId, int playerHp = 30, int playerCell = 5)
        {
            if (playerHp < 1) throw new ArgumentOutOfRangeException(nameof(playerHp));
            if (!IsBoardCell(playerCell)) throw new ArgumentOutOfRangeException(nameof(playerCell));
            var enemy = settings.Enemy(enemyId);
            State = new BattleData(new Combatant("Player", playerHp), new Combatant(enemy.id, enemy.maxHp), enemy, playerCell);
            return State;
        }

        public EnemyIntent? PeekEnemyIntent()
        {
            if (!IsBattleActive) return null;
            if (EnemyIsStunned) return new EnemyIntent(EnemyIntentIndicator.Stunned);
            return PreviewIntent(ActionAtOffset(0), State.CurrentIntentRevealed);
        }

        public IReadOnlyList<EnemyIntent> PeekUpcomingIntents()
        {
            if (!IsBattleActive) return Array.Empty<EnemyIntent>();
            var upcoming = new EnemyIntent[PreviewCount];
            for (int index = 0; index < upcoming.Length; index++)
                upcoming[index] = PreviewIntent(ActionAtOffset(index + 1), revealed: false);
            return Array.AsReadOnly(upcoming);
        }

        // path 填經過的格子，包含目的地，但不包含起點。空路徑以所在格判定。
        // 一張牌經過多個紅格只觸發一次。先結算牌的護甲與紅格，再逐段結算攻擊。
        public BattleCardResult PlayCard(IReadOnlyList<int> path = null, IReadOnlyList<int> attackHits = null, int armor = 0)
        {
            RequireActiveBattle();
            if (armor < 0) throw new ArgumentOutOfRangeException(nameof(armor));

            var action = ActionAtOffset(0);
            int destination = State.PlayerCell;
            bool isStationary = path == null || path.Count == 0;
            bool crossesRedCell = isStationary && action.Covers(destination);
            if (!isStationary)
            {
                foreach (int nextCell in path)
                {
                    if (!IsAdjacent(destination, nextCell))
                        throw new ArgumentException("移動路徑必須依序填入相鄰九宮格。", nameof(path));
                    destination = nextCell;
                    crossesRedCell |= action.Covers(nextCell);
                }
            }

            if (attackHits != null)
            {
                foreach (int hit in attackHits)
                    if (hit <= 0) throw new ArgumentException("每段攻擊的基礎傷害須大於零。", nameof(attackHits));
            }

            var result = new BattleCardResult();
            State.Player.Armor = (int)Math.Min((long)State.Player.Armor + armor, int.MaxValue);
            State.PlayerCell = destination;
            if (!EnemyIsStunned && action.TargetsPlayer && crossesRedCell)
            {
                State.CurrentIntentRevealed = true;
                result.TriggeredIntent = new EnemyIntent(action, State.Enemy);
                result.DamageToPlayer = ResolvePlayerTarget(action, duringPlayerTurn: true);
            }

            if (attackHits == null) return result;
            foreach (int hit in attackHits)
            {
                if (!IsBattleActive) break;
                result.DamageToEnemy += State.Enemy.TakeAttack(State.Player.ModifyAttack(hit));
                // 完全被護甲抵擋的攻擊仍算一段。每次切換會重置受擊計數。
                if (State.Enemy.IsAlive && ++State.EnemyHitsOnCurrentIntent >= State.HitsToAdvance)
                    AdvanceEnemyIntent();
            }

            return result;
        }

        public bool TryApplyPlayerStatus(string statusId, int stacks)
        {
            if (stacks <= 0) throw new ArgumentOutOfRangeException(nameof(stacks));
            if (!IsBattleActive) return false;
            var definition = settings.Status(statusId);
            bool isBuff = definition.category == StatusCategory.Buff;
            (isBuff ? State.Player : State.Enemy).ApplyStatus(definition, stacks, isBuff);
            return true;
        }

        public BattleRoundResult EndPlayerTurn()
        {
            RequireActiveBattle();
            var result = new BattleRoundResult { PlayerStatusDamage = State.Player.EndTurn() };
            if (!IsBattleActive) return result;

            State.Enemy.Armor = 0;
            ResolveEnemyTurn(result);
            AdvanceEnemyIntent();
            if (!IsBattleActive) return result;

            result.EnemyStatusDamage = State.Enemy.EndTurn();
            if (!IsBattleActive) return result;

            State.Player.Armor = 0;
            State.Round++;
            return result;
        }

        private bool IsBattleActive => State != null && State.Outcome == BattleOutcome.Ongoing;
        private bool EnemyIsStunned => State.Enemy.HasStatusRule(StatusRule.SkipEnemyAction);

        private void RequireActiveBattle()
        {
            if (!IsBattleActive) throw new InvalidOperationException("目前沒有進行中的戰鬥。");
        }

        private EnemyIntent PreviewIntent(EnemyActionDefinition action, bool revealed) => action.hidden && !revealed
            ? new EnemyIntent(EnemyIntentIndicator.Unknown) : new EnemyIntent(action, State.Enemy);

        private EnemyActionDefinition ActionAtOffset(int offset)
        {
            var pattern = State.EnemyDefinition.actionIds;
            return settings.Action(pattern[(State.NextActionIndex + offset) % pattern.Length]);
        }

        private void AdvanceEnemyIntent()
        {
            State.NextActionIndex = (State.NextActionIndex + 1) % State.EnemyDefinition.actionIds.Length;
            State.EnemyHitsOnCurrentIntent = 0;
            State.CurrentIntentRevealed = false;
        }

        private void ResolveEnemyTurn(BattleRoundResult result)
        {
            if (EnemyIsStunned)
            {
                result.EnemyAction = new EnemyIntent(EnemyIntentIndicator.Stunned);
                return;
            }

            var action = ActionAtOffset(0);
            result.EnemyAction = new EnemyIntent(action, State.Enemy);
            if (action.TargetsPlayer)
            {
                result.OutOfRange = !action.Covers(State.PlayerCell);
                if (!result.OutOfRange) result.EnemyAttackDamage = ResolvePlayerTarget(action, duringPlayerTurn: false);
                return;
            }

            if (action.actionType == EnemyActionKind.Guard && action.generateArmor)
            {
                State.Enemy.Armor = action.armor;
                result.EnemyArmorGenerated = action.armor;
            }
            else if (action.actionType == EnemyActionKind.Buff)
            {
                State.Enemy.ApplyStatus(settings.Status(action.statusId), action.stacks, true);
            }
        }

        private int ResolvePlayerTarget(EnemyActionDefinition action, bool duringPlayerTurn)
        {
            int damage = 0;
            if (action.actionType == EnemyActionKind.Attack)
            {
                int roll = action.damageMin + (int)(random.NextDouble() * ((long)action.damageMax - action.damageMin + 1));
                damage = State.Player.TakeAttack(State.Enemy.ModifyAttack(roll));
            }
            if (State.Player.IsAlive && action.stacks > 0)
                State.Player.ApplyStatus(settings.Status(action.statusId), action.stacks, duringPlayerTurn);
            return damage;
        }

        private static bool IsBoardCell(int cell) => cell >= 1 && cell <= 9;

        private static bool IsAdjacent(int first, int second)
        {
            if (!IsBoardCell(second) || first == second) return false;
            int x = Math.Abs((first - 1) % 3 - (second - 1) % 3);
            int y = Math.Abs((first - 1) / 3 - (second - 1) / 3);
            return x <= 1 && y <= 1;
        }
    }
}
