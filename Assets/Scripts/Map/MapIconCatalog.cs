using System;
using System.Collections.Generic;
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

        public List<Entry> nodes = new List<Entry>();

        public void Load()
        {
            // 需要先建立 MapSettingConfig 實例，才能呼叫 GetRoomSetting()
            var roomSettingList = MapSettingConfig.GetRoomSetting();
            foreach (var roomsetting in roomSettingList) 
            {
                nodes.Add(new Entry()
                {
                    id = roomsetting.id,
                    name = roomsetting.name,
                    icon = roomsetting.icon,
                });
            }
        }

        public Sprite GetIcon(string nodeId)
        {
            var entry = nodes.Find(item => item.id == nodeId);
            return entry == null ? null : Resources.Load<Sprite>(entry.icon);
        }
    }
}
