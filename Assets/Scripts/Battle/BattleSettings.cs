using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Game.Battle
{
    public enum EnemyActionKind { Attack, Guard, Buff, Debuff }
    public enum StatusCategory { Buff, Debuff }
    public enum StatusRule { AttackDamage, TurnEndDamage, SkipEnemyAction }

    // 資料欄位與 Excel 第一列對應。戰鬥中的生命與層數由 BattleData 另外保存。
    internal sealed class EnemyDefinition
    {
        public string id { get; set; }
        public int maxHp { get; set; }
        public int hitsToAdvance { get; set; }
        public string[] actionIds { get; set; }
    }

    internal sealed class EnemyActionDefinition
    {
        public string id { get; set; }
        [JsonProperty(Required = Required.Always)] public EnemyActionKind actionType { get; set; }
        [JsonProperty(Required = Required.Always)] public int damageMin { get; set; }
        [JsonProperty(Required = Required.Always)] public int damageMax { get; set; }
        public int[] cells { get; set; } = Array.Empty<int>();
        public bool strongAttack { get; set; }
        public bool hidden { get; set; }
        public bool generateArmor { get; set; }
        public int armor { get; set; }
        public string statusId { get; set; }
        public int stacks { get; set; }

        public bool TargetsPlayer => actionType == EnemyActionKind.Attack || actionType == EnemyActionKind.Debuff;
        public bool Covers(int cell) => Array.IndexOf(cells, cell) >= 0;
    }

    internal sealed class ActionTypeDefinition
    {
        public string id { get; set; }
    }

    internal sealed class StatusDefinition
    {
        public string id { get; set; }
        [JsonProperty(Required = Required.Always)] public StatusCategory category { get; set; }
        [JsonProperty(Required = Required.Always)] public StatusRule effect { get; set; }
        public int amountPerStack { get; set; }
        public int maxStacks { get; set; }
        public int durationTurns { get; set; }
    }

    public sealed class BattleSettings
    {
        private sealed class Table<T>
        {
            public T[] items { get; set; }
        }

        private readonly Dictionary<string, EnemyDefinition> enemies;
        private readonly Dictionary<string, EnemyActionDefinition> actions;
        private readonly Dictionary<string, StatusDefinition> statuses;

        private BattleSettings(string enemiesJson, string actionsJson, string actionTypesJson, string statusesJson)
        {
            var types = ReadTable<ActionTypeDefinition>(actionTypesJson, "EnemyActionType", row => row.id);
            enemies = ReadTable<EnemyDefinition>(enemiesJson, "EnemyBattleSetting", row => row.id);
            actions = ReadTable<EnemyActionDefinition>(actionsJson, "EnemyAttackSetting", row => row.id);
            statuses = ReadTable<StatusDefinition>(statusesJson, "StatusEffectSetting", row => row.id);

            foreach (var status in statuses.Values)
            {
                if (status.maxStacks < 1 || status.durationTurns < 1 ||
                    (status.effect == StatusRule.SkipEnemyAction &&
                        (status.amountPerStack != 0 || status.category != StatusCategory.Debuff)) ||
                    (status.effect == StatusRule.TurnEndDamage &&
                        (status.amountPerStack < 1 || status.category != StatusCategory.Debuff)) ||
                    (status.effect == StatusRule.AttackDamage &&
                        (status.amountPerStack == 0 || (status.amountPerStack > 0) != (status.category == StatusCategory.Buff))))
                    throw new InvalidDataException($"StatusEffectSetting/{status.id} 的效果值、類別、層數或回合數無效。");
            }

            foreach (var action in actions.Values)
            {
                if (!types.ContainsKey(action.actionType.ToString()) || action.damageMin < 0 || action.damageMax < action.damageMin ||
                    action.armor < 0 || action.stacks < 0)
                    throw new InvalidDataException($"EnemyAttackSetting/{action.id} 的動作類型或數值範圍無效。");

                ValidateAction(action);
            }

            foreach (var enemy in enemies.Values)
            {
                if (enemy.maxHp < 1 || enemy.hitsToAdvance < 1 || enemy.actionIds == null || enemy.actionIds.Length == 0)
                    throw new InvalidDataException($"EnemyBattleSetting/{enemy.id} 需要正數 HP、受擊門檻及至少一個行動。");

                foreach (string actionId in enemy.actionIds)
                {
                    if (string.IsNullOrWhiteSpace(actionId) || !actions.ContainsKey(actionId))
                        throw new InvalidDataException($"EnemyBattleSetting/{enemy.id} 找不到行動 {actionId}。");
                }
            }
        }

        public static BattleSettings FromJson(string enemies, string actions, string actionTypes, string statuses)
        {
            return new BattleSettings(enemies, actions, actionTypes, statuses);
        }

        internal EnemyDefinition Enemy(string id) => Get(enemies, id, "敵人");
        internal EnemyActionDefinition Action(string id) => Get(actions, id, "行動");
        internal StatusDefinition Status(string id) => Get(statuses, id, "狀態");

        private void ValidateAction(EnemyActionDefinition action)
        {
            bool hasStatus = !string.IsNullOrWhiteSpace(action.statusId);
            bool isAttack = action.actionType == EnemyActionKind.Attack;
            bool isGuard = action.actionType == EnemyActionKind.Guard;
            if (hasStatus != (action.stacks > 0) ||
                (!isGuard && (action.generateArmor || action.armor > 0)) ||
                (action.generateArmor && action.armor == 0) ||
                isAttack != (action.damageMax > 0) || (action.strongAttack && !isAttack) ||
                action.cells == null || action.TargetsPlayer != (action.cells.Length > 0))
                throw new InvalidDataException($"EnemyAttackSetting/{action.id} 的動作與數值欄位不一致。");

            var cells = new HashSet<int>();
            foreach (int cell in action.cells)
            {
                if (cell < 1 || cell > 9 || !cells.Add(cell))
                    throw new InvalidDataException($"EnemyAttackSetting/{action.id} 的紅格 {cell} 超出 1–9 或重複。");
            }

            switch (action.actionType)
            {
                case EnemyActionKind.Buff:
                case EnemyActionKind.Debuff:
                    if (!hasStatus)
                        throw new InvalidDataException($"EnemyAttackSetting/{action.id} 需要填狀態 ID 與層數。");
                    break;
                case EnemyActionKind.Attack:
                    break;
                default:
                    if (hasStatus)
                        throw new InvalidDataException($"EnemyAttackSetting/{action.id} 的動作無法附加狀態。");
                    break;
            }

            if (!hasStatus) return;
            var expected = action.actionType == EnemyActionKind.Buff ? StatusCategory.Buff : StatusCategory.Debuff;
            if (!statuses.TryGetValue(action.statusId, out var status) || status.category != expected ||
                status.effect == StatusRule.SkipEnemyAction)
                throw new InvalidDataException($"EnemyAttackSetting/{action.id} 的狀態 ID 或增減益類別不符。");
        }

        private static T Get<T>(Dictionary<string, T> rows, string id, string label)
        {
            if (!string.IsNullOrWhiteSpace(id) && rows.TryGetValue(id, out var result)) return result;
            throw new ArgumentException($"找不到{label} ID「{id}」。", nameof(id));
        }

        private static Dictionary<string, T> ReadTable<T>(string json, string name, Func<T, string> getId) where T : class
        {
            Table<T> table;
            try
            {
                table = JsonConvert.DeserializeObject<Table<T>>(json, new StringEnumConverter { AllowIntegerValues = false });
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException($"無法讀取 {name}。", exception);
            }

            if (table?.items == null || table.items.Length == 0)
                throw new InvalidDataException($"{name} 需要至少一筆資料。");

            var rows = new Dictionary<string, T>(StringComparer.Ordinal);
            foreach (var row in table.items)
            {
                string id = row == null ? null : getId(row);
                if (string.IsNullOrWhiteSpace(id) || !rows.TryAdd(id, row))
                    throw new InvalidDataException($"{name} 有空白或重複的 ID「{id}」。");
            }

            return rows;
        }
    }
}
