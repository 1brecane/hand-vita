using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Puts Odin (Sirenix.Serialization, Sirenix.Utilities) on its reflection paths. The shipped build is the one for
// platforms with a JIT: it writes IL at run time (Reflection.Emit), which an AOT build can't run. The game keeps level
// generation, room data and enemy decisions in Odin's format, so it must read, not be stubbed.
static class OdinAot
{
    const string Tag = "ODIN ";

    public static int Run(ModuleDefinition module, List<string> log, List<string> errors)
    {
        int n = 0;
        bool serialization = module.Assembly.Name.Name == "Sirenix.Serialization";
        string utilities = serialization ? "Sirenix.Serialization.Utilities." : "Sirenix.Utilities.";
        TypeDefinition emit = Type(module, utilities + "EmitUtilities", errors);
        TypeDefinition unity = Type(module, utilities + "UnityExtensions", errors);
        if (emit == null || unity == null) return n;

        // Type.IsSerializable, which .NET has marked obsolete, is TypeAttributes.Serializable.
        foreach (MethodDefinition m in AssemblyRefs.AllTypes(module.Types).SelectMany(t => t.Methods).Where(m => m.HasBody).ToArray())
            foreach (Instruction i in m.Body.Instructions.ToArray())
            {
                var callee = i.Operand as MethodReference;
                if (callee == null || callee.Name != "get_IsSerializable" || callee.DeclaringType.FullName != "System.Type") continue;
                var attributes = new TypeReference("System.Reflection", "TypeAttributes", module, callee.DeclaringType.Scope, true);
                i.Operand = new MethodReference("get_Attributes", attributes, callee.DeclaringType) { HasThis = true };
                ILProcessor il = m.Body.GetILProcessor();
                Instruction at = i;
                foreach (Instruction x in new[] { il.Create(OpCodes.Ldc_I4, 0x2000), il.Create(OpCodes.And), il.Create(OpCodes.Ldc_I4_0), il.Create(OpCodes.Cgt_Un) })
                {
                    il.InsertAfter(at, x);
                    at = x;
                }
                n++;
            }

        // An object is Unity-null when it equals null; Odin read its native pointer through an emitted getter.
        MethodDefinition isNull = Method(unity, "SafeIsUnityNull", errors), start = Method(unity, ".cctor", errors);
        if (isNull != null && start != null)
        {
            TypeReference obj = isNull.Parameters[0].ParameterType;
            var equals = new MethodReference("op_Equality", module.TypeSystem.Boolean, obj);
            equals.Parameters.Add(new ParameterDefinition(obj));
            equals.Parameters.Add(new ParameterDefinition(obj));
            Body(isNull, il => { il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldnull); il.Emit(OpCodes.Call, equals); il.Emit(OpCodes.Ret); });
            Body(start, il => il.Emit(OpCodes.Ret));
            n += 2;
        }

        if (serialization)
        {
            MethodDefinition canEmit = Method(emit, "get_CanEmit", errors);
            if (canEmit != null) { Body(canEmit, il => { il.Emit(OpCodes.Ldc_I4_0); il.Emit(OpCodes.Ret); }); n++; }

            // The alias only tells apart inherited private members of the same name; the member itself reads the same.
            TypeDefinition utility = Type(module, "Sirenix.Serialization.FormatterUtilities", errors);
            MethodDefinition alias = utility == null ? null : Method(utility, "GetPrivateMemberAlias", errors);
            if (alias != null) { Body(alias, il => { il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ret); }); n++; }

            // These two end in a FormatterUtilities.Get/SetMemberValue fallback for members that are neither field nor property.
            TypeDefinition cache = Type(module, "Sirenix.Serialization.UnitySerializationUtility", errors);
            foreach (string name in new[] { "GetCachedUnityMemberGetter", "GetCachedUnityMemberSetter" })
            {
                MethodDefinition m = cache == null ? null : Method(cache, name, errors);
                if (m == null) continue;
                int sites = 0;
                foreach (Instruction i in m.Body.Instructions.ToArray())
                {
                    if (i.OpCode.Code != Code.Brfalse && i.OpCode.Code != Code.Brfalse_S || i.Previous.OpCode.Code != Code.Isinst) continue;
                    m.Body.GetILProcessor().InsertBefore(i, Instruction.Create(OpCodes.Pop));
                    i.OpCode = OpCodes.Br;
                    sites++;
                }
                if (sites != 2) errors.Add(Tag + name + ": " + sites + " member tests, not 2");
                n += sites;
            }
            n += ChooseFormatters(module, log, errors);
            n += PlatformStubs.StubType(module, "Sirenix.Serialization.FormatterEmitter", Tag, null, log, errors);
        }
        else
            foreach (MethodDefinition m in Type(module, "Sirenix.Utilities.DeepReflection", errors).Methods.Where(m => m.HasBody && Emits(m)))
                n += Stub(m, log, errors);
        foreach (MethodDefinition m in emit.Methods.Where(m => m.HasBody && Emits(m))) n += Stub(m, log, errors);
        n += RemoveAliases(module, log, errors);
        log.Add(Tag + n + " sites on the reflection paths");
        return n;
    }

    // FormatterLocator.CreateFormatter makes what HandOdin.Kind says, and GetFormatter<T> wraps it in the typed interface.
    static int ChooseFormatters(ModuleDefinition module, List<string> log, List<string> errors)
    {
        TypeDefinition locator = Type(module, "Sirenix.Serialization.FormatterLocator", errors);
        if (locator == null) return 0;
        MethodDefinition create = Method(locator, "CreateFormatter", errors), start = Method(locator, ".cctor", errors);
        MethodDefinition typed = locator.Methods.SingleOrDefault(m => m.Name == "GetFormatter" && m.HasGenericParameters);
        MethodDefinition get = locator.Methods.SingleOrDefault(m => m.Name == "GetFormatter" && m.Parameters.Count == 3);
        TypeDefinition formatter = Type(module, "Sirenix.Serialization.IFormatter", errors), formatterOf = Type(module, "Sirenix.Serialization.IFormatter`1", errors);
        if (create == null || start == null || typed == null || get == null) { errors.Add(Tag + "FormatterLocator: NO MATCH"); return 0; }

        var compat = new AssemblyNameReference("HandCompat", new Version(0, 0, 0, 0));
        module.AssemblyReferences.Add(compat);
        var odin = new TypeReference("", "HandOdin", module, compat);
        TypeReference type = create.Parameters[0].ParameterType;
        var kind = new MethodReference("Kind", module.TypeSystem.Int32, odin);
        kind.Parameters.Add(new ParameterDefinition(type));
        var element = new MethodReference("Element", type, odin);
        element.Parameters.Add(new ParameterDefinition(type));

        create.Body = new MethodBody(create);
        ILProcessor il = create.Body.GetILProcessor();
        var cases = new Instruction[OdinKinds.Names.Length];
        for (int i = 0; i < cases.Length; i++) cases[i] = il.Create(OpCodes.Nop);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Call, kind);
        il.Emit(OpCodes.Switch, cases);
        il.Emit(OpCodes.Ldnull);
        il.Emit(OpCodes.Ret);
        for (int i = 0; i < cases.Length; i++)
        {
            string[] name = OdinKinds.Names[i].Split(' ');
            int arguments = name.Length == 1 ? 0 : int.Parse(name[1]);
            TypeDefinition made = module.GetType("Sirenix.Serialization." + name[0]);
            MethodDefinition ctor = made == null ? null : made.Methods.SingleOrDefault(m => m.IsConstructor && !m.IsStatic && m.Parameters.Count == arguments);
            if (ctor == null) { errors.Add(Tag + name[0] + ": no constructor with " + arguments + " arguments"); continue; }
            il.Append(cases[i]);
            if (arguments > 0) il.Emit(OpCodes.Ldarg_0);
            if (arguments > 1) { il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Call, element); }
            il.Emit(OpCodes.Newobj, ctor);
            il.Emit(OpCodes.Ret);
        }

        // GetFormatter<T>(policy) => HandOdin.Typed<T>(GetFormatter(typeof(T), policy, true))
        Instruction strong = typed.Body.Instructions.Single(i => i.OpCode.Code == Code.Ldc_I4_0), cast = typed.Body.Instructions.Single(i => i.OpCode.Code == Code.Castclass);
        strong.OpCode = OpCodes.Ldc_I4_1;
        var wrap = new MethodReference("Typed", module.TypeSystem.Void, odin);
        var t = new GenericParameter("T", wrap);
        wrap.GenericParameters.Add(t);
        var result = new GenericInstanceType(formatterOf);
        result.GenericArguments.Add(t);
        wrap.ReturnType = result;
        wrap.Parameters.Add(new ParameterDefinition(formatter));
        var wrapT = new GenericInstanceMethod(wrap);
        wrapT.GenericArguments.Add(typed.GenericParameters[0]);
        cast.OpCode = OpCodes.Call;
        cast.Operand = wrapT;

        // The static constructor filled the registries CreateFormatter searched: it ends before it looks at the assemblies.
        Instruction scan = start.Body.Instructions.SingleOrDefault(i => i.Operand is MethodReference && ((MethodReference)i.Operand).Name == "get_CurrentDomain");
        if (scan == null) { errors.Add(Tag + "FormatterLocator..cctor: no assembly scan"); return 0; }
        while (start.Body.Instructions.Last() != scan) start.Body.Instructions.RemoveAt(start.Body.Instructions.Count - 1);
        start.Body.ExceptionHandlers.Clear();
        scan.OpCode = OpCodes.Ret;
        scan.Operand = null;
        log.Add(Tag + "FormatterLocator chooses between " + cases.Length + " formatters");
        return 3;
    }

    // Subclasses of FieldInfo, PropertyInfo and MethodInfo, which dn2cpp has no constructors for. Nothing makes one now,
    // so a type test for one is never true.
    static int RemoveAliases(ModuleDefinition module, List<string> log, List<string> errors)
    {
        TypeDefinition[] aliases = module.Types.Where(t => t.Name.StartsWith("MemberAlias", StringComparison.Ordinal) && t.Name.EndsWith("Info", StringComparison.Ordinal)).ToArray();
        if (aliases.Length != 3) { errors.Add(Tag + aliases.Length + " member alias types, not 3"); return 0; }
        int n = 0;
        // DeAlias, DeAliasField and the like give back the member an alias stands for: without aliases, the member itself.
        foreach (MethodDefinition m in AssemblyRefs.AllTypes(module.Types).SelectMany(t => t.Methods).Where(m => m.HasBody && m.IsStatic && m.Name.StartsWith("DeAlias", StringComparison.Ordinal)))
        {
            Body(m, il => { il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ret); });
            n++;
        }
        foreach (TypeDefinition t in AssemblyRefs.AllTypes(module.Types).Where(t => !aliases.Contains(t)).ToArray())
            foreach (MethodDefinition m in t.Methods.Where(m => m.HasBody))
                foreach (Instruction i in m.Body.Instructions.ToArray())
                {
                    var member = i.Operand as MemberReference;
                    if (member == null || !aliases.Any(a => a == member || member.DeclaringType == a)) continue;
                    if (i.OpCode.Code != Code.Isinst) { errors.Add(Tag + m.FullName + ": " + i); continue; }
                    m.Body.GetILProcessor().InsertAfter(i, Instruction.Create(OpCodes.Ldnull));
                    i.OpCode = OpCodes.Pop;
                    i.Operand = null;
                    n++;
                }
        foreach (TypeDefinition a in aliases) { module.Types.Remove(a); log.Add(Tag + "removed " + a.FullName); }
        return n + aliases.Length;
    }

    static bool Emits(MethodDefinition m)
    {
        return m.Body.Instructions.Any(i => i.Operand is MethodReference &&
            ((MethodReference)i.Operand).DeclaringType.FullName.StartsWith("System.Reflection.Emit.", StringComparison.Ordinal))
            || m.Parameters.Any(p => p.ParameterType.FullName.StartsWith("System.Reflection.Emit.", StringComparison.Ordinal));
    }

    static int Stub(MethodDefinition m, List<string> log, List<string> errors)
    {
        string why = PlatformStubs.Stub(m);
        if (why != null) { errors.Add(Tag + m.FullName + ": " + why); return 0; }
        log.Add(Tag + "stub " + m.FullName);
        return 1;
    }

    static void Body(MethodDefinition m, Action<ILProcessor> write)
    {
        m.Body = new MethodBody(m);
        write(m.Body.GetILProcessor());
    }

    static TypeDefinition Type(ModuleDefinition module, string name, List<string> errors)
    {
        TypeDefinition t = module.GetType(name);
        if (t == null) errors.Add(Tag + name + ": NO MATCH");
        return t;
    }

    static MethodDefinition Method(TypeDefinition type, string name, List<string> errors)
    {
        MethodDefinition[] found = type.Methods.Where(m => m.Name == name).ToArray();
        if (found.Length == 1) return found[0];
        errors.Add(Tag + type.FullName + "::" + name + ": " + found.Length + " matches");
        return null;
    }
}
