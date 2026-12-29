using Game.Core;
using System;
using UnityEngine;
using static Game.Map.MapSettingConfig;
using System.Collections.Generic;
namespace Game.Map
{
    [Serializable]
    public class MapSettingConfig
    {
        private const string MapSettingKey = "MapSetting";
        private const string MapLevelStructureSettingKey = "MapLevelStructureSetting";
        private const string RoomSettingKey = "RoomSetting";
        // 將 rcMapSetting 宣告為 static，因為在 static 方法中使用
        private ReferenceCollector rcMapSetting = new ReferenceCollector();
        [Serializable]
        public sealed class MapSetting
        {
            public int mapId;
            public string name;
            public int roomCount;
            public int pickCount;
            public int[] mapStructure;
        }

        [Serializable]
        public sealed class MapLevelStructureSetting
        {
            public string Id;
            public int mapID;
            public int roomStructure;
            public int pickCount;
            public RoomWeight[] roomProportion;
            public bool roomEndFixed;
            public int[] roomEndID;
        }

        [Serializable]
        public sealed class RoomWeight
        {
            public int roomId;
            public float weight;
        }

        [Serializable]
        public sealed class RoomSetting
        {
            public string id;
            public string name;
            public string icon;
            public bool IsContinuous;
        }

        public List<MapSetting> maps = new List<MapSetting>()   ;
        public List<MapLevelStructureSetting> levelStructures;
        public RoomSetting[] rooms;
        
        public MapSetting GetMapSetting()
        {
            rcMapSetting = Config.Instantiate.GetRCSetting(MapSettingKey);
            var mapSettingJson = rcMapSetting.Get<TextAsset>(MapSettingKey);
            MapSetting mapConfig = JsonUtility.FromJson<MapSetting>(mapSettingJson.text);
            return mapConfig;
        }

        public MapSettingConfig Load(Config configAsset)
        {
            return null;
            //return configAsset.GetRCSetting(MapSettingKey).Get<MapConfig>(MapSettingKey);
        }
    }
}
