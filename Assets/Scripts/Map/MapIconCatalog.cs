using System;
using UnityEngine;

namespace Game.Map
{
    [Serializable]
    // 載入地點圖標對照表，依地點編號取得對應的 Sprite。
    public sealed class MapIconCatalog
    {
        [Serializable]
        // 記錄單一地點的編號、名稱與圖標資源路徑。
        public sealed class Entry
        {
            public string id;
            public string name;
            public string icon;
        }

        public Entry[] nodes;

        public static MapIconCatalog Load()
        {
            return MapSettingConfig.LoadFromResource<MapIconCatalog>();
        }

        public Sprite GetIcon(string nodeId)
        {
            var entry = Array.Find(nodes, item => item.id == nodeId);
            return entry == null ? null : Resources.Load<Sprite>(entry.icon);
        }
    }
}
