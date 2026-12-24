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

// The save file is the container as JSON, as the game's own JsonSaver writes it (Steam's was DataContract XML).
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
        try { SaveManager.SetSaveDataContainer(JsonUtility.FromJson<SaveDataContainer>(File.ReadAllText(path))); }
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
        try { File.WriteAllText(path, JsonUtility.ToJson(data, true)); }
        catch (Exception e) { Debug.LogException(e); }
        yield return null;
    }
}
