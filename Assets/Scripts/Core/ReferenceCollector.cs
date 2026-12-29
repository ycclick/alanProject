using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Core
{
    // 集中保存物件引用，讓其他腳本透過名稱取得資源或元件。
    [DisallowMultipleComponent]
    [AddComponentMenu("Game/Reference Collector")]
    public sealed class ReferenceCollector : MonoBehaviour, ISerializationCallbackReceiver
    {
        // 保存一組識別名稱及其對應的 Unity 物件。
        [Serializable]
        private sealed class Entry
        {
            public string key = "";
            public Object value = null;
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();
        private Dictionary<string, Object> cache;

        public void OnBeforeSerialize() { }
        public void OnAfterDeserialize() => cache = null;
        private void OnValidate() => cache = null;

        public bool TryGet<T>(string key, out T result) where T : Object
        {
            result = null;
            if (string.IsNullOrWhiteSpace(key)) return false;
            if (!GetLookup().TryGetValue(key.Trim(), out var obj) || !obj) return false;
            result = obj as T;
            if (result) return true;
            var go = obj as GameObject;
            if (!go && obj is Component component) go = component.gameObject;
            if (!go) return false;
            if (typeof(T) == typeof(GameObject)) result = go as T;
            else if (typeof(Component).IsAssignableFrom(typeof(T)))
                result = go.GetComponent(typeof(T)) as T;
            return result != null;
        }

        public IReadOnlyDictionary<string, Object> GetAll()
        {
            var references = new Dictionary<string, Object>(StringComparer.Ordinal);
            foreach (var entry in GetLookup())
            {
                if (entry.Value) references.Add(entry.Key, entry.Value);
            }

            return new ReadOnlyDictionary<string, Object>(references);
        }

        private Dictionary<string, Object> GetLookup()
        {
            if (cache != null) return cache;

            var lookup = new Dictionary<string, Object>(StringComparer.Ordinal);
            foreach (var item in entries)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.key)) continue;
                string id = item.key.Trim();
                if (!lookup.TryAdd(id, item.value)) lookup[id] = null;
            }

            cache = lookup;
            return lookup;
        }

        public T Get<T>(string key) where T : Object
        {
            if (TryGet<T>(key, out var value)) return value;
            Debug.LogError($"ReferenceCollector [{name}] 無法取得 {key} ({typeof(T).Name})，請檢查名稱、重複項目及引用類型。", this);
            return null;
        }
    }
}
