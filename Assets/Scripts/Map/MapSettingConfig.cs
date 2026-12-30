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
        [Serializable]
        public sealed class MapSetting
        {
            public int mapId;
            public string name;
            public int roomCount;
            public int pickCount;
            public int[] mapStructure;
        }
        public sealed class MapSettingJson
        {
            public List<MapSetting> items;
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
        public sealed class MapLevelStructureSettingJson
        {
            public List<MapLevelStructureSetting> items;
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
        public sealed class RoomSettingJson
        {
            public List<RoomSetting> items;
        }
        public List<MapSetting> maps = new List<MapSetting>()   ;
        public List<MapLevelStructureSetting> levelStructures;
        public RoomSetting[] rooms;
        
        public static List<MapSetting> GetMapSetting()
        {
            var rcMapSetting = Config.Instantiate.GetRCSetting(MapSettingKey);
            var mapSettingJson = rcMapSetting.Get<TextAsset>(MapSettingKey);
            MapSettingJson mapConfig = JsonUtility.FromJson<MapSettingJson>(mapSettingJson.text);
            return mapConfig.items;
        }
        public static List<MapLevelStructureSetting> GetMapLevelStructureSetting()
        {
            var rcMapSetting = Config.Instantiate.GetRCSetting(MapLevelStructureSettingKey);
            var mapSettingJson = rcMapSetting.Get<TextAsset>(MapLevelStructureSettingKey);
            MapLevelStructureSettingJson mapConfig = JsonUtility.FromJson<MapLevelStructureSettingJson>(mapSettingJson.text);
            return mapConfig.items;
        }
        public static List<RoomSetting> GetRoomSetting() 
        {
            var rcMapSetting = Config.Instantiate.GetRCSetting(RoomSettingKey);
            var roomSettingJson = rcMapSetting.Get<TextAsset>(RoomSettingKey);
            RoomSettingJson roomConfig = JsonUtility.FromJson<RoomSettingJson>(roomSettingJson.text);

            return roomConfig.items;
        }
        public MapSettingConfig Load(string stringKey)
        {
            return null;
            //return configAsset.GetRCSetting(MapSettingKey).Get<MapConfig>(MapSettingKey);
        }
        public MapSettingConfig Load(Config configAsset)
        {
            return null;
            //return configAsset.GetRCSetting(MapSettingKey).Get<MapConfig>(MapSettingKey);
        }
    }
}
