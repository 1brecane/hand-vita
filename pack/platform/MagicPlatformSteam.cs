// HAND's platform layer without Steam: the same class names, which the game's data and code refer to, over local files.
// Replaces MagicPlatformSteam.dll. No cloud, no achievements service.
using System;
using System.Collections;
using System.IO;
using UnityEngine;

public class LoaderSteam : PlatformLoaderBase
{
    public bool isLoaded;   // false: AchievementCheckerSteam and the cloud save then stay off
    public override void OnEnable() { }
    public override void OnDisable() { }
}

public class PlatformManagerSteam : PlatformManager
{
    public static void Init()   // PlatformManagerLoader.Start calls it
    {
        if (!Application.isPlaying || singleton != null) return;
        var host = new GameObject("PlatformManagerSteam");
        host.AddComponent<PlatformManagerSteam>();
        DontDestroyOnLoad(host);
        singleton.Loader = host.AddComponent<LoaderSteam>();
        host.AddComponent<JumpProbe>();
        host.AddComponent<DamageProbe>();
        host.AddComponent<TestHelp>();
    }

    public override SaverBase MakeSaver(GameObject host)
    {
        SaverSteam saver = host.AddComponent<SaverSteam>();
        saver.CloudSaver = host.AddComponent<CloudSaverSteam>();
        SaveManager.singleton.doCloudSave = false;
        return saver;
    }
}

public class CloudSaverSteam : CloudSaverBase
{
    public override void SaveToCloud(object data) { }
    public override DateTime GetCloudSaveDate() { return DateTime.MinValue; }
    public override DateTime GetDefaultCloudSaveDate() { return DateTime.MinValue; }
    public override bool CloudSaveExists() { return false; }
    public override bool LoadFromCloud(Action done) { return false; }
}

// The save file is the container's fields one after the other, each block of data as its bytes. As JSON, which the game's
// JsonSaver writes and this class did at first, 370 KB of data are a string of 2 MB, which the Vita may not have in one
// piece when a level ends. Files in JSON are still read.
public class SaverSteam : SaverBase
{
    public override string RootSavePath { get { return Application.persistentDataPath; } }
    public override bool SaverInitComplet { get { return true; } }
    public override bool IsCloudSaveEnabled() { return false; }
    public override void Init(Action done) { if (done != null) done(); }
    public override bool SaveFileExists(string path) { return File.Exists(path); }
    public override void CreateTempFlag(string path) { File.WriteAllText(path, ""); }

    public override IEnumerator LoadFromFile(string path, AccessToken token)
    {
        if (!File.Exists(path)) yield break;
        try { SaveManager.SetSaveDataContainer(Read(path) ?? JsonUtility.FromJson<SaveDataContainer>(File.ReadAllText(path))); }
        catch (Exception e) { Debug.LogException(e); }
        yield return null;
    }

    public override IEnumerator DeleteSaveFile(string path)
    {
        if (File.Exists(path)) File.Delete(path);
        yield return null;
    }

    public override IEnumerator SaveToFile(string path, object data, bool saveToCloud)
    {
        try
        {
            var container = data as SaveDataContainer;
            if (container != null) Write(path, container);
            else File.WriteAllText(path, JsonUtility.ToJson(data, true));
        }
        catch (Exception e) { Debug.LogException(e); }
        yield return null;
    }

    const int Magic = 0x31534448;   // "HDS1"

    static void Write(string path, SaveDataContainer container)
    {
        using (var w = new BinaryWriter(new FileStream(path, FileMode.Create, FileAccess.Write)))
        {
            w.Write(Magic);
            w.Write(container.version);
            int count = container.dataArray == null ? 0 : container.dataArray.Count;
            w.Write(count);
            for (int i = 0; i < count; i++)
            {
                SaveDataContainer.SaveData d = container.dataArray[i];
                byte[] bytes = d == null || d.data == null ? new byte[0] : d.data;
                w.Write(d == null || d.dataType == null ? "" : d.dataType);
                w.Write(bytes.Length);
                w.Write(bytes);
            }
            w.Write(Magic);     // the file is whole
        }
    }

    // null: not a file Write made.
    static SaveDataContainer Read(string path)
    {
        using (var r = new BinaryReader(new FileStream(path, FileMode.Open, FileAccess.Read)))
        {
            if (r.BaseStream.Length < 16 || r.ReadInt32() != Magic) return null;
            var container = new SaveDataContainer();
            container.version = r.ReadInt32();
            container.dataArray = new System.Collections.Generic.List<SaveDataContainer.SaveData>();
            int count = r.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                var d = new SaveDataContainer.SaveData();
                d.dataType = r.ReadString();
                int length = r.ReadInt32();
                d.data = r.ReadBytes(length);
                if (d.data.Length != length) throw new EndOfStreamException(path);
                container.dataArray.Add(d);
            }
            if (r.ReadInt32() != Magic) throw new EndOfStreamException(path);
            return container;
        }
    }
}
