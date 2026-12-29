using System;
using System.Linq;
using System.Text;
using Game.Battle;
using UnityEditor;
using UnityEngine;

namespace Game.Core.Editor
{
    // 從專案實際的 Prefab 引用讀取資料，在 Console 展示兩套攻擊譜的結算。
    public static class BattlePreview
    {
        [MenuItem("Tools/Battle/Run Sample Battle")]
        public static void Run()
        {
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Config.prefab");
                var battle = new BattleManager(BattleConfig.LoadFromPrefab(prefab), seed: 12);
                var log = new StringBuilder();
                RunEnemy(battle, "E001", log);
                RunEnemy(battle, "E002", log);
                Debug.Log(log.ToString(), prefab);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static void RunEnemy(BattleManager battle, string enemyId, StringBuilder log)
        {
            var state = battle.StartBattle(enemyId, playerCell: 2);
            log.AppendLine($"敵人 {state.Enemy.Id}，HP {state.Enemy.Hp}，受擊門檻 {state.HitsToAdvance}");
            log.AppendLine("後續 10 次意圖：" + string.Join(", ", battle.PeekUpcomingIntents()
                .Select(intent => intent.Id ?? intent.Indicator.ToString())));

            if (enemyId == "E001")
            {
                var card = battle.PlayCard(path: new[] { 5, 8 }, armor: 2);
                log.AppendLine($"出牌經過 5 到 8，觸發 {card.TriggeredIntent?.Id}，玩家扣血 {card.DamageToPlayer}。");
            }

            for (int i = 0; i < 4 && state.Outcome == BattleOutcome.Ongoing; i++)
            {
                int round = state.Round;
                var intent = battle.PeekEnemyIntent();
                var result = battle.EndPlayerTurn();
                string action = result.EnemyAction?.Id ?? result.EnemyAction?.Indicator.ToString() ?? "戰鬥已結束";
                string range = result.OutOfRange ? "，玩家在紅格外" : "";
                log.AppendLine($"第 {round} 回合，預告 {intent?.Indicator}，結算 {action}{range}，" +
                    $"玩家站位 {state.PlayerCell}，扣血 {result.EnemyAttackDamage}，狀態扣血 {result.PlayerStatusDamage}，" +
                    $"玩家 HP {state.Player.Hp}，敵人生成護甲 {result.EnemyArmorGenerated}，現有護甲 {state.Enemy.Armor}。");
            }
        }
    }
}
