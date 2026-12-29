using System;
using Game.Core;
using UnityEngine;

namespace Game.Battle
{
    // 沿用 Config.prefab 的 ReferenceCollector 結構。Addressables 載入成功後傳入 GameObject。
    public static class BattleConfig
    {
        public const string Key = "BattleSetting";

        public static BattleSettings LoadFromPrefab(GameObject configPrefab)
        {
            if (!configPrefab) throw new ArgumentNullException(nameof(configPrefab));
            var root = configPrefab.GetComponent<ReferenceCollector>();
            if (!root) throw new InvalidOperationException("Config.prefab 缺少根 ReferenceCollector。");
            return Load(root.Get<ReferenceCollector>(Key));
        }

        // 已透過 Config.asset 取得子 Collector 時，也能直接傳入。
        public static BattleSettings Load(ReferenceCollector battleSettings)
        {
            if (!battleSettings) throw new ArgumentNullException(nameof(battleSettings));
            return BattleSettings.FromJson(
                Read(battleSettings, "EnemyBattleSetting"), Read(battleSettings, "EnemyAttackSetting"),
                Read(battleSettings, "EnemyActionType"), Read(battleSettings, "StatusEffectSetting"));
        }

        private static string Read(ReferenceCollector collector, string key)
        {
            if (collector.TryGet<TextAsset>(key, out var asset)) return asset.text;
            throw new InvalidOperationException($"BattleSetting 缺少 JSON 引用「{key}」。");
        }
    }
}
