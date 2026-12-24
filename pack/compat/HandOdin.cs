// Odin's choice of formatter without run-time generics: Odin looks the strong formatter up by reflection
// (ListFormatter<T> for a List<T>), which AOT code has no instantiation of, so every type gets the untyped formatter
// Odin ships as its fallback. FormatterLocator.CreateFormatter calls this (pack/passes/OdinAot.cs).
using System;
using System.Collections;
using System.Collections.Generic;
using IFormatter = Sirenix.Serialization.IFormatter;
using Sirenix.Serialization;
using UnityEngine;

public static class HandOdin
{
    static readonly Dictionary<Type, int> exact = new Dictionary<Type, int>
    {
        { typeof(DateTime), OdinKinds.Of("DateTimeFormatter") }, { typeof(DateTimeOffset), OdinKinds.Of("DateTimeOffsetFormatter") },
        { typeof(TimeSpan), OdinKinds.Of("TimeSpanFormatter") }, { typeof(Version), OdinKinds.Of("VersionFormatter") },
        { typeof(ArrayList), OdinKinds.Of("ArrayListFormatter") }, { typeof(AnimationCurve), OdinKinds.Of("AnimationCurveFormatter") },
        { typeof(Bounds), OdinKinds.Of("BoundsFormatter") }, { typeof(Color32), OdinKinds.Of("Color32Formatter") },
        { typeof(Color), OdinKinds.Of("ColorFormatter") }, { typeof(Coroutine), OdinKinds.Of("CoroutineFormatter") },
        { typeof(GradientAlphaKey), OdinKinds.Of("GradientAlphaKeyFormatter") }, { typeof(GradientColorKey), OdinKinds.Of("GradientColorKeyFormatter") },
        { typeof(Gradient), OdinKinds.Of("GradientFormatter") }, { typeof(Keyframe), OdinKinds.Of("KeyframeFormatter") },
        { typeof(LayerMask), OdinKinds.Of("LayerMaskFormatter") }, { typeof(Quaternion), OdinKinds.Of("QuaternionFormatter") },
        { typeof(Rect), OdinKinds.Of("RectFormatter") }, { typeof(Vector2), OdinKinds.Of("Vector2Formatter") },
        { typeof(Vector3), OdinKinds.Of("Vector3Formatter") }, { typeof(Vector4), OdinKinds.Of("Vector4Formatter") },
        { typeof(Vector2Int), OdinKinds.Of("Vector2IntFormatter") }, { typeof(Vector3Int), OdinKinds.Of("Vector3IntFormatter") },
    };

    static readonly Dictionary<Type, int> generic = new Dictionary<Type, int>
    {
        { typeof(List<>), OdinKinds.Of("WeakListFormatter") }, { typeof(HashSet<>), OdinKinds.Of("WeakHashSetFormatter") },
        { typeof(Queue<>), OdinKinds.Of("WeakQueueFormatter") }, { typeof(Stack<>), OdinKinds.Of("WeakStackFormatter") },
        { typeof(KeyValuePair<,>), OdinKinds.Of("WeakKeyValuePairFormatter") }, { typeof(Nullable<>), OdinKinds.Of("WeakNullableFormatter") },
    };

    public static int Kind(Type type)
    {
        int kind;
        if (exact.TryGetValue(type, out kind)) return kind;
        if (type.IsArray)
        {
            if (type.GetArrayRank() > 1) return OdinKinds.Of("WeakMultiDimensionalArrayFormatter");
            return OdinKinds.Of(FormatterUtilities.IsPrimitiveArrayType(type.GetElementType()) ? "WeakPrimitiveArrayFormatter" : "WeakArrayFormatter");
        }
        if (type.FullName == "UnityEngine.UI.ColorBlock") return OdinKinds.Of("WeakColorBlockFormatter");
        if (type.IsGenericType && generic.TryGetValue(type.GetGenericTypeDefinition(), out kind)) return kind;
        for (Type t = type; t != null; t = t.BaseType)
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Dictionary<,>)) return OdinKinds.Of("WeakDictionaryFormatter");
        if (typeof(UnityEngine.Events.UnityEventBase).IsAssignableFrom(type)) return OdinKinds.Of("WeakUnityEventFormatter");
        if (typeof(Delegate).IsAssignableFrom(type)) return OdinKinds.Of("WeakDelegateFormatter");
        if (typeof(ISelfFormatter).IsAssignableFrom(type)) return OdinKinds.Of("WeakSelfFormatterFormatter");
        if (typeof(Type).IsAssignableFrom(type)) return OdinKinds.Of("TypeFormatter");
        if (Element(type) != null) return OdinKinds.Of("WeakGenericCollectionFormatter");
        if (typeof(System.Runtime.Serialization.ISerializable).IsAssignableFrom(type)) return OdinKinds.Of("WeakSerializableFormatter");
        return OdinKinds.Reflection;
    }

    // An array's element type, or T of the ICollection<T> a class implements.
    public static Type Element(Type type)
    {
        if (type.IsArray) return type.GetElementType();
        if (type.IsAbstract || type.IsInterface || type.IsGenericTypeDefinition) return null;
        foreach (Type i in type.GetInterfaces())
            if (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ICollection<>)) return i.GetGenericArguments()[0];
        return null;
    }

    // FormatterLocator.GetFormatter<T>'s result: the formatter itself when it is typed, else wrapped.
    public static IFormatter<T> Typed<T>(IFormatter formatter)
    {
        var typed = formatter as IFormatter<T>;
        return typed != null || formatter == null ? typed : new TypedFormatter<T>(formatter);
    }

    sealed class TypedFormatter<T> : IFormatter<T>
    {
        readonly IFormatter inner;
        public TypedFormatter(IFormatter inner) { this.inner = inner; }
        public Type SerializedType { get { return inner.SerializedType; } }
        void IFormatter.Serialize(object value, IDataWriter writer) { inner.Serialize(value, writer); }
        object IFormatter.Deserialize(IDataReader reader) { return inner.Deserialize(reader); }
        public void Serialize(T value, IDataWriter writer) { inner.Serialize(value, writer); }
        public T Deserialize(IDataReader reader)
        {
            object value = inner.Deserialize(reader);
            return value == null ? default(T) : (T)value;
        }
    }
}
