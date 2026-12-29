using UnityEngine;
using Game.Core;
using System.Collections.Generic;
using System.Linq;

[CreateAssetMenu(menuName = "Configs/Game Config", fileName = "Config")]
public class Config : ScriptableObject
{
    [SerializeField]
    public UnityEngine.Object objSetting;
    private ReferenceCollector rcSetting;
    private Dictionary<string, ReferenceCollector> dicSetting;
    public static Config Instantiate
    {
        get
        {
            var config = Resources.Load<Config>("Configs/GameConfig");
            if (config == null)
            {
                Debug.LogError("Failed to load GameConfig from Resources/Configs/GameConfig");
            }
            return config;
        }
    }
    private void OnEnable() 
    {
        if (objSetting is GameObject gobjSetting)
        {
            rcSetting = gobjSetting.GetComponent<ReferenceCollector>();
            dicSetting = new Dictionary<string, ReferenceCollector>();

            foreach (var entry in rcSetting.GetAll())
            {
                if (rcSetting.TryGet<ReferenceCollector>(entry.Key, out var collector))
                {
                    dicSetting.Add(entry.Key, collector);
                }
                else 
                {
                    Debug.LogWarning($"ReferenceCollector with key '{entry.Key}' is not of type ReferenceCollector.(Key¬OªÅªº)");
                }
                
            }
        }
        else 
        {
            Debug.LogError("Config prefab is not GameObject");
        }

    }

    public ReferenceCollector GetRCSetting(string key) 
    {
        if (dicSetting.TryGetValue(key, out var collector)) 
        {
           return collector;
        }
        Debug.LogError($"ReferenceCollector with key '{key}' not found in Config.");
        return null;
    }
    public void SetConfig() 
    {

    }

}
