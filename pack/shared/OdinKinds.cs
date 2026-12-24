// The Odin formatters HandOdin.Kind chooses between, by index. Compiled into both the OdinAot pass, which writes the
// constructor calls, and HandCompat, which makes the choice at run time.
public static class OdinKinds
{
    public const int Reflection = 0;
    // "name": parameterless; "name 1": takes the type; "name 2": the type and its element type.
    public static readonly string[] Names =
    {
        "WeakReflectionFormatter 1", "WeakListFormatter 1", "WeakDictionaryFormatter 1", "WeakHashSetFormatter 1", "WeakQueueFormatter 1",
        "WeakStackFormatter 1", "WeakKeyValuePairFormatter 1", "WeakNullableFormatter 1", "WeakUnityEventFormatter 1", "WeakDelegateFormatter 1",
        "WeakSelfFormatterFormatter 1", "WeakSerializableFormatter 1", "WeakPrimitiveArrayFormatter 2", "WeakArrayFormatter 2",
        "WeakMultiDimensionalArrayFormatter 2", "WeakGenericCollectionFormatter 2", "TypeFormatter", "WeakColorBlockFormatter 1",
        "DateTimeFormatter", "DateTimeOffsetFormatter", "TimeSpanFormatter", "VersionFormatter", "ArrayListFormatter",
        "AnimationCurveFormatter", "BoundsFormatter", "Color32Formatter", "ColorFormatter", "CoroutineFormatter", "GradientAlphaKeyFormatter",
        "GradientColorKeyFormatter", "GradientFormatter", "KeyframeFormatter", "LayerMaskFormatter", "QuaternionFormatter", "RectFormatter",
        "Vector2Formatter", "Vector3Formatter", "Vector4Formatter", "Vector2IntFormatter", "Vector3IntFormatter",
    };

    public static int Of(string name)
    {
        for (int i = 0; i < Names.Length; i++)
            if (Names[i] == name || Names[i].StartsWith(name + " ", System.StringComparison.Ordinal)) return i;
        throw new System.ArgumentException(name);
    }
}
