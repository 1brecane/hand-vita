// What the game finds by reflection and AOT code has to be told: the loaded assemblies, and how to make the objects
// Addressables creates from a System.Type. Calls to these are put in by pack/passes/RuntimeTypes.cs.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine.ResourceManagement.ResourceProviders;

public static class HandTypes
{
    static Assembly[] assemblies;

    // AppDomain.GetAssemblies(): the assemblies of this build (HandAssemblies.Names, written by tools/make_pack.py).
    public static Assembly[] Assemblies(AppDomain domain)
    {
        if (assemblies == null)
        {
            var found = new List<Assembly>();
            foreach (string name in HandAssemblies.Names)
            {
                try { found.Add(Assembly.Load(name)); }
                catch (Exception e) { UnityEngine.Debug.LogWarning("HandTypes: assembly " + name + " not found: " + e.Message); }
            }
            assemblies = found.ToArray();
        }
        return (Assembly[])assemblies.Clone();
    }

    static readonly Dictionary<Type, Type> operations = new Dictionary<Type, Type>();
    static readonly Dictionary<Type, Func<object>> makers = new Dictionary<Type, Func<object>>
    {
        { typeof(InstanceProvider), () => new InstanceProvider() }, { typeof(SceneProvider), () => new SceneProvider() },
        { typeof(AssetBundleProvider), () => new AssetBundleProvider() }, { typeof(BundledAssetProvider), () => new BundledAssetProvider() },
    };

    // Names Addressables' operation for one asset type. ResourceManager.ProvideResource<T> calls it for its T.
    public static void Register<TAsset, TOperation>() where TOperation : new()
    {
        if (operations.ContainsKey(typeof(TAsset))) return;
        operations[typeof(TAsset)] = typeof(TOperation);
        makers[typeof(TOperation)] = () => new TOperation();
    }

    // Says how to make a T that Create will be asked for by type (put before each ResourceManager.CreateOperation<T>).
    public static void Maker<T>() where T : new()
    {
        if (!makers.ContainsKey(typeof(T))) makers[typeof(T)] = () => new T();
    }

    // typeof(ProviderOperation<>).MakeGenericType(asset type); a type nobody asked for by name loads as an object.
    public static Type OperationFor(Type definition, Type[] arguments)
    {
        Type operation;
        if (operations.TryGetValue(arguments[0], out operation)) return operation;
        UnityEngine.Debug.LogWarning("HandTypes: no operation for " + arguments[0] + ", loaded as an object");
        return operations[typeof(object)];
    }

    public static object Create(Type type)
    {
        Func<object> make;
        return makers.TryGetValue(type, out make) ? make() : Activator.CreateInstance(type);
    }

    public static object Create(Type type, bool nonPublic)
    {
        Func<object> make;
        return makers.TryGetValue(type, out make) ? make() : Activator.CreateInstance(type, nonPublic);
    }
}
