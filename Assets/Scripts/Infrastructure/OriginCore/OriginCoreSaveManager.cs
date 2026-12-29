using System;
using System.Collections.Generic;
using UnityEngine;

using EchoEdge.Domain.OriginCore;

namespace EchoEdge.Infra.OriginCore
{
    /// <summary>
    /// 所持モジュールと源核の配置を PlayerPrefs に JSON で保存する
    /// </summary>
    public sealed class OriginCoreSaveManager : IOriginCoreRepository
    {
        private const string SaveKey = "OriginCore.SaveData";

        [Serializable]
        private class SaveData
        {
            public int nextInstanceId = 1;
            public List<ModuleData> modules = new List<ModuleData>();
            public List<PlacementData> placements = new List<PlacementData>();
        }

        [Serializable]
        private class ModuleData
        {
            public int instanceId;
            public string moduleId;
            public bool isNew;
        }

        [Serializable]
        private class PlacementData
        {
            public int instanceId;
            public int x;
            public int y;
            public int rotation;
        }

        public OriginCoreSnapshot Load()
        {
            var snapshot = new OriginCoreSnapshot();
            if (!PlayerPrefs.HasKey(SaveKey)) return snapshot;

            SaveData data;
            try
            {
                data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey));
            }
            catch (ArgumentException e)
            {
                Debug.LogError($"[源核] セーブデータを読めませんでした: {e.Message}");
                return snapshot;
            }
            if (data == null) return snapshot;

            snapshot.NextInstanceId = data.nextInstanceId;
            foreach (var m in data.modules)
                snapshot.Modules.Add(new OwnedModule(m.instanceId, m.moduleId, m.isNew));
            foreach (var p in data.placements)
                snapshot.Placements.Add(new ModulePlacement(p.instanceId, new CoreCell(p.x, p.y), (ModuleRotation)(((p.rotation % 4) + 4) % 4)));
            return snapshot;
        }

        public void Save(OriginCoreSnapshot snapshot)
        {
            var data = new SaveData { nextInstanceId = snapshot.NextInstanceId };
            foreach (var m in snapshot.Modules)
                data.modules.Add(new ModuleData { instanceId = m.InstanceId, moduleId = m.DefinitionId, isNew = m.IsNew });
            foreach (var p in snapshot.Placements)
                data.placements.Add(new PlacementData { instanceId = p.InstanceId, x = p.Origin.X, y = p.Origin.Y, rotation = (int)p.Rotation });
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }

        /// <summary>設定リセット用。源核のセーブデータを消す。</summary>
        public static void DeleteAllSavedData()
        {
            PlayerPrefs.DeleteKey(SaveKey);
        }
    }
}
