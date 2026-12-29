using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;

// Stubs the methods pack/stubs.txt names (make_pack.py writes StubList.cs from it): code dn2cpp can't translate yet.
// Every entry is a gap to review, not a fix.
static class ListedStubs
{
    public static int Run(ModuleDefinition module, List<string> log, List<string> errors)
    {
        int n = 0;
        string assembly = module.Assembly.Name.Name;
        foreach (string[] entry in StubList.Entries.Where(e => e[0] == assembly))
        {
            var found = AssemblyRefs.AllTypes(module.Types).SelectMany(t => t.Methods)
                .Where(m => m.HasBody && m.DeclaringType.FullName == entry[1] && m.Name == entry[2]).ToArray();
            if (found.Length == 0) errors.Add("LISTED " + entry[1] + "::" + entry[2] + ": NO MATCH");
            foreach (MethodDefinition m in found)
            {
                string why = PlatformStubs.Stub(m);
                if (why != null) { errors.Add("LISTED " + m.FullName + ": " + why); continue; }
                log.Add("LISTED stub " + m.FullName);
                n++;
            }
        }
        return n + CoachTries(module, log) + MouseWhenPresent(module, log) + CoachStops(module, log) + OneLanguage(module, log) + SaveIndex(module, log) + Listeners(module, log)
            + DelayedActions(module, log) + TextScratch(module, log) + UnusedShops(module, log) + OtherSlots(module, log);
    }

    // The tutorial's coach draws a line at random until it finds one he hasn't said, up to 500 times in one frame. Once
    // he has said them all that is two thirds of a second on the Vita, over and over: 12 draws find a new line nearly
    // as surely, and he repeats one otherwise, as he does after 500.
    static int CoachTries(ModuleDefinition module, List<string> log)
    {
        int n = 0;
        foreach (MethodDefinition m in AssemblyRefs.AllTypes(module.Types).SelectMany(t => t.Methods)
            .Where(m => m.HasBody && m.Name == "PickDialog" && m.DeclaringType.FullName == "ProofOfConceptDialogBehaviorData/ExerciceDialog"))
            foreach (var i in m.Body.Instructions.Where(i => i.OpCode == Mono.Cecil.Cil.OpCodes.Ldc_I4 && (int)i.Operand == 500))
            {
                i.Operand = 12;
                log.Add("COACH tries 12 in " + m.FullName);
                n++;
            }
        return n;
    }

    // The coach's tips come in batches from a list something else may empty meanwhile (leaving a level). The original then
    // reads its first element every frame, and logs an error every frame: 10 ms each on the Vita. The batch ends instead.
    static int CoachStops(ModuleDefinition module, List<string> log)
    {
        TypeDefinition type = AssemblyRefs.AllTypes(module.Types).FirstOrDefault(t => t.FullName == "ContractorInsightManager");
        MethodDefinition m = type == null ? null : type.Methods.FirstOrDefault(x => x.HasBody && x.Name == "DisplayNextInsight");
        if (m == null) return 0;
        FieldDefinition list = type.Fields.First(f => f.Name == "contractorInsightInfos"), going = type.Fields.First(f => f.Name == "batchDisplayInProgress");
        var count = type.Methods.Where(x => x.HasBody).SelectMany(x => x.Body.Instructions).Select(i => i.Operand as MethodReference)
            .First(r => r != null && r.Name == "get_Count" && r.DeclaringType.FullName == list.FieldType.FullName);
        var il = m.Body.GetILProcessor();
        var first = m.Body.Instructions[0];
        foreach (var i in new[] { il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldfld, list),
                                  il.Create(Mono.Cecil.Cil.OpCodes.Callvirt, count), il.Create(Mono.Cecil.Cil.OpCodes.Brtrue, first),
                                  il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_0),
                                  il.Create(Mono.Cecil.Cil.OpCodes.Stfld, going), il.Create(Mono.Cecil.Cil.OpCodes.Ret) })
            il.InsertBefore(first, i);
        log.Add("COACH stops on an empty list in " + m.FullName);
        return 1;
    }

    // Choosing a save takes a thousand quests' listeners off GameRunManager's lists, the oldest first, and each removal
    // copies what comes after it: 90 MB of garbage and 9 to 14 seconds on the Vita. Only these two private lists hold
    // their chains, so an entry goes out of them in place (Radical.Delegates, runtime/bindings/radical.cpp).
    static int Listeners(ModuleDefinition module, List<string> log)
    {
        TypeDefinition type = AssemblyRefs.AllTypes(module.Types).FirstOrDefault(t => t.FullName == "Magic.Gameplay.GameRunEvents.GameRunManager");
        if (type == null) return 0;
        var calls = type.Methods.Where(m => m.HasBody && m.Name.StartsWith("RegisterOnGameRun")).SelectMany(m => m.Body.Instructions)
            .Where(i => i.Operand is GenericInstanceMethod && ((GenericInstanceMethod)i.Operand).Name == "RegisterDelegate").ToList();
        if (calls.Count != 2) throw new InvalidOperationException("GameRunManager: " + calls.Count + " RegisterDelegate calls, not 2");
        TypeReference any = ((GenericInstanceMethod)calls[0].Operand).ElementMethod.Parameters[1].ParameterType;
        var hooks = new TypeDefinition("Radical", "Delegates", TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed
            | TypeAttributes.BeforeFieldInit, module.TypeSystem.Object);
        var remove = new MethodDefinition("RemoveInPlace", MethodAttributes.Assembly | MethodAttributes.Static | MethodAttributes.HideBySig, any)
            { ImplAttributes = MethodImplAttributes.InternalCall };
        remove.Parameters.Add(new ParameterDefinition("list", ParameterAttributes.None, any));
        remove.Parameters.Add(new ParameterDefinition("entry", ParameterAttributes.None, any));
        hooks.Methods.Add(remove);
        module.Types.Add(hooks);
        foreach (var call in calls)
        {
            // static void RadicalRegister(ref X list, Delegate entry, bool on)
            // { if (on) MagicDelegate.RegisterDelegate<X>(ref list, entry, on); else list = (X)Radical.Delegates.RemoveInPlace(list, entry); }
            var original = (GenericInstanceMethod)call.Operand;
            TypeReference x = original.GenericArguments[0];
            var m = new MethodDefinition("RadicalRegister", MethodAttributes.Private | MethodAttributes.Static | MethodAttributes.HideBySig,
                module.TypeSystem.Void);
            m.Parameters.Add(new ParameterDefinition("list", ParameterAttributes.None, new ByReferenceType(x)));
            m.Parameters.Add(new ParameterDefinition("entry", ParameterAttributes.None, any));
            m.Parameters.Add(new ParameterDefinition("on", ParameterAttributes.None, module.TypeSystem.Boolean));
            var il = m.Body.GetILProcessor();
            var off = il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0);
            foreach (var i in new[] {
                il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_2), il.Create(Mono.Cecil.Cil.OpCodes.Brfalse, off),
                il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_1), il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_2),
                il.Create(Mono.Cecil.Cil.OpCodes.Call, original), il.Create(Mono.Cecil.Cil.OpCodes.Ret),
                off, il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldind_Ref), il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_1),
                il.Create(Mono.Cecil.Cil.OpCodes.Call, remove), il.Create(Mono.Cecil.Cil.OpCodes.Castclass, x),
                il.Create(Mono.Cecil.Cil.OpCodes.Stind_Ref), il.Create(Mono.Cecil.Cil.OpCodes.Ret) })
                il.Append(i);
            type.Methods.Add(m);
            call.Operand = m;
            log.Add("LISTENERS removed in place in " + x.FullName);
        }
        return calls.Count;
    }

    // Every text makes itself 13 arrays it needs only while its mesh is made: the stacks of open tags, which GenerateTextMesh,
    // CalculatePreferredValues and PopulateTextProcessingArray reset before use, and the powers of ten, always the same. The
    // game keeps 3,000 texts loaded, nearly all hidden: 1.5 KB each on the Vita and 40,000 objects for the collector to
    // visit. Meshes are made one at a time, on the main thread, so all texts share one set.
    static int TextScratch(ModuleDefinition module, List<string> log)
    {
        TypeDefinition type = module.GetType("TMPro.TMP_Text");
        if (type == null) return 0;
        MethodDefinition ctor = type.Methods.First(m => m.Name == ".ctor" && m.HasBody);
        var shared = new TypeDefinition("Radical", "TextScratch", TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed
            | TypeAttributes.BeforeFieldInit, module.TypeSystem.Object);
        var cctor = new MethodDefinition(".cctor", MethodAttributes.Private | MethodAttributes.Static | MethodAttributes.HideBySig
            | MethodAttributes.SpecialName | MethodAttributes.RTSpecialName, module.TypeSystem.Void);
        var il = cctor.Body.GetILProcessor();
        Func<Mono.Cecil.Cil.Instruction, MethodReference> made = i => i.OpCode == Mono.Cecil.Cil.OpCodes.Newobj ? (MethodReference)i.Operand : null;
        // sizeStack is made by the constructor that takes a length; the one that takes an array is there for the other floats.
        MethodReference single = ctor.Body.Instructions.Select(made).First(r => r != null && r.Parameters.Count == 1 && r.Parameters[0].ParameterType is ArrayType
            && r.DeclaringType.FullName == "TMPro.TMP_TextProcessingStack`1<System.Single>");
        int n = 0;
        foreach (var i in ctor.Body.Instructions.ToList())
        {
            bool sizes = made(i) != null && made(i).DeclaringType.FullName == single.DeclaringType.FullName && made(i).Parameters[0].ParameterType.FullName == "System.Int32";
            if (i.OpCode != Mono.Cecil.Cil.OpCodes.Newarr && !sizes) continue;
            TypeReference of = sizes ? module.TypeSystem.Single : (TypeReference)i.Operand;
            // What a text keeps between frames stays its own.
            if (of.FullName == "UnityEngine.Vector3" || of.FullName == "TMPro.TMP_Text/UnicodeChar") continue;
            int length = Length(i.Previous);
            var field = new FieldDefinition("s" + n, FieldAttributes.Assembly | FieldAttributes.Static, new ArrayType(of));
            shared.Fields.Add(field);
            il.Append(il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4, length));
            il.Append(il.Create(Mono.Cecil.Cil.OpCodes.Newarr, of));
            il.Append(il.Create(Mono.Cecil.Cil.OpCodes.Stsfld, field));
            var from = sizes ? i.Previous : i;
            if (!sizes) { i.Previous.OpCode = Mono.Cecil.Cil.OpCodes.Nop; i.Previous.Operand = null; }
            from.OpCode = Mono.Cecil.Cil.OpCodes.Ldsfld;
            from.Operand = field;
            if (sizes) i.Operand = single;
            n++;
        }
        if (n != 13) throw new InvalidOperationException("TMP_Text: " + n + " scratch arrays, not 13");
        // The stacks themselves too: without them a text takes 1.2 KB, not 1.5, and the collector fits three in a page, not two.
        var stacks = type.Fields.Where(f => !f.IsStatic && (f.Name == "k_Power" || f.Name == "m_TextStyleStacks" || f.Name != "m_FontWeightStack"
            && f.FieldType.FullName.StartsWith("TMPro.TMP_TextProcessingStack`1<") && !(f.FieldType is ArrayType))).ToList();
        if (stacks.Count != 13) throw new InvalidOperationException("TMP_Text: " + stacks.Count + " stacks, not 13");
        foreach (var f in stacks) f.IsStatic = true;
        foreach (MethodDefinition m in AssemblyRefs.AllTypes(module.Types).SelectMany(t => t.Methods).Where(m => m.HasBody))
        {
            Func<Mono.Cecil.Cil.Instruction, bool> uses = i => i.Operand is FieldReference && ((FieldReference)i.Operand).DeclaringType.FullName == type.FullName
                && stacks.Any(x => x.Name == ((FieldReference)i.Operand).Name);
            if (!m.Body.Instructions.Any(uses)) continue;
            LongBranches(m);  // the added instructions may put a target out of a short branch's reach
            foreach (var i in m.Body.Instructions.Where(uses).ToList())
            {
                var f = (FieldReference)i.Operand;
                var ops = m.Body.GetILProcessor();
                if (i.OpCode == Mono.Cecil.Cil.OpCodes.Stfld)
                {
                    // object, value: the value goes to the static field, then the object is dropped
                    ops.InsertAfter(i, ops.Create(Mono.Cecil.Cil.OpCodes.Pop));
                    i.OpCode = Mono.Cecil.Cil.OpCodes.Stsfld;
                }
                else if (i.OpCode == Mono.Cecil.Cil.OpCodes.Ldfld || i.OpCode == Mono.Cecil.Cil.OpCodes.Ldflda)
                {
                    // drop the object here, where branches lead, then load the static field
                    ops.InsertAfter(i, ops.Create(i.OpCode == Mono.Cecil.Cil.OpCodes.Ldfld ? Mono.Cecil.Cil.OpCodes.Ldsfld : Mono.Cecil.Cil.OpCodes.Ldsflda, f));
                    i.OpCode = Mono.Cecil.Cil.OpCodes.Pop;
                    i.Operand = null;
                }
                else throw new InvalidOperationException("TMP_Text: " + i + " in " + m.FullName);
            }
        }
        il.Append(il.Create(Mono.Cecil.Cil.OpCodes.Ret));
        shared.Methods.Add(cctor);
        module.Types.Add(shared);
        log.Add("TEXT scratch shared: " + n + " arrays of " + type.FullName);
        return n;
    }

    static void LongBranches(MethodDefinition m)
    {
        var all = typeof(Mono.Cecil.Cil.OpCodes).GetFields().Select(f => (Mono.Cecil.Cil.OpCode)f.GetValue(null)).ToList();
        foreach (var i in m.Body.Instructions.Where(i => i.OpCode.OperandType == Mono.Cecil.Cil.OperandType.ShortInlineBrTarget))
            i.OpCode = all.First(o => o.OperandType == Mono.Cecil.Cil.OperandType.InlineBrTarget && o.Name + ".s" == i.OpCode.Name);
    }

    static int Length(Mono.Cecil.Cil.Instruction i)
    {
        if (i.OpCode == Mono.Cecil.Cil.OpCodes.Ldc_I4_S) return (sbyte)i.Operand;
        if (i.OpCode == Mono.Cecil.Cil.OpCodes.Ldc_I4) return (int)i.Operand;
        if (i.OpCode.Code >= Mono.Cecil.Cil.Code.Ldc_I4_0 && i.OpCode.Code <= Mono.Cecil.Cil.Code.Ldc_I4_8) return i.OpCode.Code - Mono.Cecil.Cil.Code.Ldc_I4_0;
        throw new InvalidOperationException("no constant length: " + i);
    }

    // DelayableManager keeps every finished action to use again, with what it held, and looks through all of them each time
    // one ends: after a level's loading that is 3,700, and the frame that ends as many stops for 0.2 s on the Vita. It keeps
    // 32 and leaves the rest to the collector.
    static int DelayedActions(ModuleDefinition module, List<string> log)
    {
        TypeDefinition type = AssemblyRefs.AllTypes(module.Types).FirstOrDefault(t => t.FullName == "DelayableManager");
        if (type == null) return 0;
        TypeDefinition data = type.NestedTypes.First(t => t.Name == "DelayableData");
        var adds = type.Methods.Where(m => m.HasBody && (m.Name == "EndOfDeleyable" || m.Name == "RemoveDelayable")).SelectMany(m => m.Body.Instructions)
            .Where(i => i.Operand is MethodReference && ((MethodReference)i.Operand).Name == "Add" && i.Previous.Previous.Operand is FieldReference
                && ((FieldReference)i.Previous.Previous.Operand).Name == "dataPool").ToList();
        if (adds.Count != 3) throw new InvalidOperationException("DelayableManager: " + adds.Count + " returns to the pool, not 3");
        var add = (MethodReference)adds[0].Operand;
        var count = type.Methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions).Select(i => i.Operand as MethodReference)
            .First(r => r != null && r.Name == "get_Count" && r.DeclaringType.FullName == add.DeclaringType.FullName);
        // static void RadicalKeep(List<DelayableData> pool, DelayableData d)
        // { if (pool.Count < 32) pool.Add(d); }
        var keep = new MethodDefinition("RadicalKeep", MethodAttributes.Private | MethodAttributes.Static | MethodAttributes.HideBySig, module.TypeSystem.Void);
        keep.Parameters.Add(new ParameterDefinition("pool", ParameterAttributes.None, add.DeclaringType));
        keep.Parameters.Add(new ParameterDefinition("d", ParameterAttributes.None, data));
        var il = keep.Body.GetILProcessor();
        var end = il.Create(Mono.Cecil.Cil.OpCodes.Ret);
        foreach (var i in new[] {
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Callvirt, count), il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4, 32),
            il.Create(Mono.Cecil.Cil.OpCodes.Bge, end), il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_1),
            il.Create(Mono.Cecil.Cil.OpCodes.Callvirt, add), end })
            il.Append(i);
        type.Methods.Add(keep);
        foreach (var i in adds) { i.OpCode = Mono.Cecil.Cil.OpCodes.Call; i.Operand = keep; }
        log.Add("DELAYED actions: 32 kept in " + type.FullName);
        return adds.Count;
    }

    // The shops' level descriptors list, among what to load before the scene, the prefabs of two whole shops of 13,000 objects
    // each. The scene has its own copy, and nothing in the game's scenes or code names those prefabs: they were for a spawner
    // that is gone. On the Vita entering the shop took 3 s and 26,000 objects more, and ran out of memory. They leave the lists
    // when a descriptor has been read.
    static int UnusedShops(ModuleDefinition module, List<string> log)
    {
        TypeDefinition type = AssemblyRefs.AllTypes(module.Types).FirstOrDefault(t => t.FullName == "LevelDescriptor");
        if (type == null) return 0;
        FieldDefinition pool = type.Fields.First(f => f.Name == "toPrepool"), dynamic = type.Fields.First(f => f.Name == "toLoadDynamic");
        TypeDefinition asset = ((GenericInstanceType)pool.FieldType).GenericArguments[0].Resolve(), instance = ((GenericInstanceType)dynamic.FieldType).GenericArguments[0].Resolve();
        FieldDefinition reference = asset.Fields.First(f => f.Name == "asset"), held = instance.Fields.First(f => f.Name == "asset");
        TypeDefinition odin = type;
        while (odin.FullName != "Sirenix.OdinInspector.SerializedScriptableObject") odin = odin.BaseType.Resolve();
        MethodReference parent = module.ImportReference(odin.Methods.First(x => x.Name == "OnAfterDeserialize" && x.Parameters.Count == 0));
        TypeDefinition address = reference.FieldType.Resolve();
        while (address.Name != "AssetReference") address = address.BaseType.Resolve();
        MethodReference guid = module.ImportReference(address.Methods.First(x => x.Name == "get_AssetGUID"));
        MethodReference equal = new MethodReference("op_Equality", module.TypeSystem.Boolean, module.TypeSystem.String);
        equal.Parameters.Add(new ParameterDefinition(module.TypeSystem.String));
        equal.Parameters.Add(new ParameterDefinition(module.TypeSystem.String));

        // static bool RadicalUnused(MagicAsset a) { return a != null && a.asset != null && (a.asset.AssetGUID == "..." || a.asset.AssetGUID == "..."); }
        var unused = new MethodDefinition("RadicalUnused", MethodAttributes.Private | MethodAttributes.Static | MethodAttributes.HideBySig, module.TypeSystem.Boolean);
        unused.Parameters.Add(new ParameterDefinition("a", ParameterAttributes.None, asset));
        var il = unused.Body.GetILProcessor();
        var no = il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_0);
        var yes = il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_1);
        il.Emit(Mono.Cecil.Cil.OpCodes.Ldarg_0); il.Emit(Mono.Cecil.Cil.OpCodes.Brfalse, no);
        il.Emit(Mono.Cecil.Cil.OpCodes.Ldarg_0); il.Emit(Mono.Cecil.Cil.OpCodes.Ldfld, reference); il.Emit(Mono.Cecil.Cil.OpCodes.Brfalse, no);
        foreach (string id in new[] { "7d6d2a8389b049448aab04766ea3f090", "393c037bfd387724291dd3c707eae77a" })  // InGameShop, InGameShop_V2
        {
            il.Emit(Mono.Cecil.Cil.OpCodes.Ldarg_0); il.Emit(Mono.Cecil.Cil.OpCodes.Ldfld, reference); il.Emit(Mono.Cecil.Cil.OpCodes.Callvirt, guid);
            il.Emit(Mono.Cecil.Cil.OpCodes.Ldstr, id); il.Emit(Mono.Cecil.Cil.OpCodes.Call, equal); il.Emit(Mono.Cecil.Cil.OpCodes.Brtrue, yes);
        }
        il.Append(no); il.Emit(Mono.Cecil.Cil.OpCodes.Ret);
        il.Append(yes); il.Emit(Mono.Cecil.Cil.OpCodes.Ret);
        type.Methods.Add(unused);

        // protected override void OnAfterDeserialize()
        // { base.OnAfterDeserialize(); for each of the two lists: if (list != null) for (int i = list.Count - 1; i >= 0; i--) if (RadicalUnused(list[i])) list.RemoveAt(i); }
        var after = new MethodDefinition("OnAfterDeserialize", MethodAttributes.Family | MethodAttributes.Virtual | MethodAttributes.HideBySig, module.TypeSystem.Void);
        after.Body.InitLocals = true;
        after.Body.Variables.Add(new Mono.Cecil.Cil.VariableDefinition(module.TypeSystem.Int32));
        il = after.Body.GetILProcessor();
        il.Emit(Mono.Cecil.Cil.OpCodes.Ldarg_0); il.Emit(Mono.Cecil.Cil.OpCodes.Call, parent);
        foreach (FieldDefinition list in new[] { pool, dynamic })
        {
            var made = (GenericInstanceType)list.FieldType;
            var count = new MethodReference("get_Count", module.TypeSystem.Int32, made) { HasThis = true };
            var item = new MethodReference("get_Item", made.ElementType.GenericParameters[0], made) { HasThis = true };
            item.Parameters.Add(new ParameterDefinition(module.TypeSystem.Int32));
            var remove = new MethodReference("RemoveAt", module.TypeSystem.Void, made) { HasThis = true };
            remove.Parameters.Add(new ParameterDefinition(module.TypeSystem.Int32));
            var next = il.Create(Mono.Cecil.Cil.OpCodes.Nop);
            var step = il.Create(Mono.Cecil.Cil.OpCodes.Ldloc_0);
            var test = il.Create(Mono.Cecil.Cil.OpCodes.Ldloc_0);
            var body = il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0);
            il.Emit(Mono.Cecil.Cil.OpCodes.Ldarg_0); il.Emit(Mono.Cecil.Cil.OpCodes.Ldfld, list); il.Emit(Mono.Cecil.Cil.OpCodes.Brfalse, next);
            il.Emit(Mono.Cecil.Cil.OpCodes.Ldarg_0); il.Emit(Mono.Cecil.Cil.OpCodes.Ldfld, list); il.Emit(Mono.Cecil.Cil.OpCodes.Callvirt, count);
            il.Emit(Mono.Cecil.Cil.OpCodes.Ldc_I4_1); il.Emit(Mono.Cecil.Cil.OpCodes.Sub); il.Emit(Mono.Cecil.Cil.OpCodes.Stloc_0);
            il.Emit(Mono.Cecil.Cil.OpCodes.Br, test);
            il.Append(body); il.Emit(Mono.Cecil.Cil.OpCodes.Ldfld, list); il.Emit(Mono.Cecil.Cil.OpCodes.Ldloc_0); il.Emit(Mono.Cecil.Cil.OpCodes.Callvirt, item);
            if (list == dynamic)
            {
                var has = il.Create(Mono.Cecil.Cil.OpCodes.Ldfld, held);
                il.Emit(Mono.Cecil.Cil.OpCodes.Dup); il.Emit(Mono.Cecil.Cil.OpCodes.Brtrue, has);
                il.Emit(Mono.Cecil.Cil.OpCodes.Pop); il.Emit(Mono.Cecil.Cil.OpCodes.Br, step);
                il.Append(has);
            }
            il.Emit(Mono.Cecil.Cil.OpCodes.Call, unused); il.Emit(Mono.Cecil.Cil.OpCodes.Brfalse, step);
            il.Emit(Mono.Cecil.Cil.OpCodes.Ldarg_0); il.Emit(Mono.Cecil.Cil.OpCodes.Ldfld, list); il.Emit(Mono.Cecil.Cil.OpCodes.Ldloc_0); il.Emit(Mono.Cecil.Cil.OpCodes.Callvirt, remove);
            il.Append(step); il.Emit(Mono.Cecil.Cil.OpCodes.Ldc_I4_1); il.Emit(Mono.Cecil.Cil.OpCodes.Sub); il.Emit(Mono.Cecil.Cil.OpCodes.Stloc_0);
            il.Append(test); il.Emit(Mono.Cecil.Cil.OpCodes.Ldc_I4_0); il.Emit(Mono.Cecil.Cil.OpCodes.Bge, body);
            il.Append(next);
        }
        il.Emit(Mono.Cecil.Cil.OpCodes.Ret);
        type.Methods.Add(after);
        log.Add("SHOPS unused prefabs left out of " + type.FullName);
        return 1;
    }

    // Puts `code` before `at`, where the branches to `at` made before now lead to it.
    static void InsertAt(MethodDefinition m, Mono.Cecil.Cil.Instruction at, Mono.Cecil.Cil.Instruction[] code)
    {
        foreach (var i in m.Body.Instructions)
            if (i.Operand == (object)at) i.Operand = code[0];
        var il = m.Body.GetILProcessor();
        foreach (var i in code) il.InsertBefore(at, i);
    }

    // A save writes every slot of the player's into memory again, also those not being played, which nothing changes: a
    // sixth of a second each on the Vita, as a level starts. What was last made of such a slot is kept instead. The slot
    // being played is a new object at each save, so it is always written.
    static int OtherSlots(ModuleDefinition module, List<string> log)
    {
        TypeDefinition type = AssemblyRefs.AllTypes(module.Types).FirstOrDefault(t => t.FullName == "SaveDataContainer");
        if (type == null) return 0;
        TypeDefinition entry = type.NestedTypes.First(t => t.Name == "SaveData"), slot = AssemblyRefs.AllTypes(module.Types).First(t => t.FullName == "SaveSlotData");
        FieldDefinition entries = type.Fields.First(f => f.Name == "dataArray"), bytes = entry.Fields.First(f => f.Name == "data");
        MethodReference current = slot.Methods.First(x => x.Name == "get_IsCurrentSlotSave");
        var m = type.Methods.First(x => x.Name == "WriteData");
        var calls = m.Body.Instructions.Select(x => x.Operand as MethodReference).Where(r => r != null).ToList();
        MethodReference count = calls.First(r => r.Name == "get_Count"), item = calls.First(r => r.Name == "get_Item");
        var kept = new FieldDefinition("radicalKept", FieldAttributes.Public | FieldAttributes.NotSerialized, module.TypeSystem.Object);
        entry.Fields.Add(kept);
        LongBranches(m);
        var il = m.Body.GetILProcessor();
        // Once it is written: dataArray[index].radicalKept = o is SaveSlotData && !((SaveSlotData)o).IsCurrentSlotSave ? o : null;
        var after = m.Body.Instructions.Last(x => x.OpCode == Mono.Cecil.Cil.OpCodes.Stfld && ((FieldReference)x.Operand).FullName == bytes.FullName).Next;
        var none = il.Create(Mono.Cecil.Cil.OpCodes.Ldnull);
        var set = il.Create(Mono.Cecil.Cil.OpCodes.Stfld, kept);
        foreach (var i in new[] {
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldfld, entries), il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_1), il.Create(Mono.Cecil.Cil.OpCodes.Callvirt, item),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_2), il.Create(Mono.Cecil.Cil.OpCodes.Isinst, slot), il.Create(Mono.Cecil.Cil.OpCodes.Brfalse, none),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_2), il.Create(Mono.Cecil.Cil.OpCodes.Castclass, slot), il.Create(Mono.Cecil.Cil.OpCodes.Callvirt, current), il.Create(Mono.Cecil.Cil.OpCodes.Brtrue, none),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_2), il.Create(Mono.Cecil.Cil.OpCodes.Br, set), none, set })
            il.InsertBefore(after, i);
        // First: if (index < dataArray.Count && dataArray[index] != null && o != null && dataArray[index].radicalKept == o
        //     && !((SaveSlotData)o).IsCurrentSlotSave) return;
        var first = m.Body.Instructions[0];
        foreach (var i in new[] {
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_2), il.Create(Mono.Cecil.Cil.OpCodes.Brfalse, first),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_1), il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldfld, entries), il.Create(Mono.Cecil.Cil.OpCodes.Callvirt, count), il.Create(Mono.Cecil.Cil.OpCodes.Bge, first),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldfld, entries), il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_1), il.Create(Mono.Cecil.Cil.OpCodes.Callvirt, item), il.Create(Mono.Cecil.Cil.OpCodes.Brfalse, first),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldfld, entries), il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_1), il.Create(Mono.Cecil.Cil.OpCodes.Callvirt, item), il.Create(Mono.Cecil.Cil.OpCodes.Ldfld, kept),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_2), il.Create(Mono.Cecil.Cil.OpCodes.Bne_Un, first),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_2), il.Create(Mono.Cecil.Cil.OpCodes.Castclass, slot), il.Create(Mono.Cecil.Cil.OpCodes.Callvirt, current), il.Create(Mono.Cecil.Cil.OpCodes.Brtrue, first),
            il.Create(Mono.Cecil.Cil.OpCodes.Ret) })
            il.InsertBefore(first, i);
        log.Add("SAVE keeps the slots not being played in " + m.FullName);
        return 1;
    }

    // A save names each quest, dialog and so on by its id, found by going through the whole list of them, asking each for
    // its interface: 85% of the time a save takes (half a second on the Vita, in play), and much of a load. Now
    // a dictionary by id, made again when the list's length changes, is asked first; what it can't tell goes the old way.
    static int SaveIndex(ModuleDefinition module, List<string> log)
    {
        TypeDefinition group = AssemblyRefs.AllTypes(module.Types).FirstOrDefault(t => t.FullName == "ScriptableSaveDatabase/DataBaseGroup");
        if (group == null) return 0;
        FieldDefinition entries = group.Fields.First(f => f.Name == "entries");
        var find = group.Methods.First(x => x.Name == "GetScriptableFromSavableId");
        var id = group.Methods.First(x => x.Name == "GetSavableIdFromScriptable");
        var all = find.Body.Instructions.Concat(id.Body.Instructions).Select(x => x.Operand as MethodReference).Where(r => r != null).ToList();
        MethodReference item = all.First(r => r.Name == "get_Item"), count = all.First(r => r.Name == "get_Count"),
            alive = all.First(r => r.Name == "op_Implicit"), guid = all.First(r => r.Name == "GetGuid"), same = all.First(r => r.Name == "op_Equality"
                && r.DeclaringType.FullName == "System.String");
        TypeReference saved = guid.DeclaringType, scriptable = id.Parameters[0].ParameterType;
        // Dictionary<string, ScriptableObject>, from the module's own references to another Dictionary.
        var other = AssemblyRefs.AllTypes(module.Types).SelectMany(t => t.Methods).Where(x => x.HasBody).SelectMany(x => x.Body.Instructions)
            .Select(x => x.Operand as MethodReference).Where(r => r != null && r.DeclaringType is GenericInstanceType
                && r.DeclaringType.GetElementType().FullName == "System.Collections.Generic.Dictionary`2").ToList();
        var dictionary = new GenericInstanceType(other[0].DeclaringType.GetElementType());
        dictionary.GenericArguments.Add(module.TypeSystem.String);
        dictionary.GenericArguments.Add(scriptable);
        Func<string, int, MethodReference> of = (name, parameters) =>
        {
            var r = other.First(x => x.Name == name && x.Parameters.Count == parameters);
            var made = new MethodReference(r.Name, r.ReturnType, dictionary) { HasThis = r.HasThis, CallingConvention = r.CallingConvention };
            foreach (var x in r.Parameters) made.Parameters.Add(new ParameterDefinition(x.ParameterType));
            return made;
        };
        // The module has none to set_Item: made from TryGetValue(!0, out !1).
        var key0 = of("TryGetValue", 2).Parameters;
        var setItem = new MethodReference("set_Item", module.TypeSystem.Void, dictionary) { HasThis = true };
        setItem.Parameters.Add(new ParameterDefinition(key0[0].ParameterType));
        setItem.Parameters.Add(new ParameterDefinition(((ByReferenceType)key0[1].ParameterType).ElementType));
        var byId = new FieldDefinition("radicalById", FieldAttributes.Private | FieldAttributes.NotSerialized, dictionary);
        var length = new FieldDefinition("radicalLength", FieldAttributes.Private | FieldAttributes.NotSerialized, module.TypeSystem.Int32);
        group.Fields.Add(byId);
        group.Fields.Add(length);

        // ScriptableObject RadicalFind(string id): the live entry of that id, or null when the dictionary can't tell.
        var m = new MethodDefinition("RadicalFind", MethodAttributes.Private | MethodAttributes.HideBySig, scriptable);
        m.Parameters.Add(new ParameterDefinition("id", ParameterAttributes.None, module.TypeSystem.String));
        group.Methods.Add(m);
        m.Body.InitLocals = true;
        Func<TypeReference, Mono.Cecil.Cil.VariableDefinition> local = t =>
        {
            var v = new Mono.Cecil.Cil.VariableDefinition(t);
            m.Body.Variables.Add(v);
            return v;
        };
        var at = local(module.TypeSystem.Int32);
        var entry = local(scriptable);
        var its = local(saved);
        var key = local(module.TypeSystem.String);
        var il = m.Body.GetILProcessor();
        var none = il.Create(Mono.Cecil.Cil.OpCodes.Ldnull);
        var make = il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0);
        var look = il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0);
        var test = il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, at);
        var step = il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, at);
        var body = il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0);
        foreach (var i in new[] {
            // if (id == null) return null;
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_1), il.Create(Mono.Cecil.Cil.OpCodes.Brfalse, none),
            // if (radicalById == null || radicalLength != entries.Count) {
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldfld, byId), il.Create(Mono.Cecil.Cil.OpCodes.Brfalse, make),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldfld, length),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldfld, entries), il.Create(Mono.Cecil.Cil.OpCodes.Callvirt, count),
            il.Create(Mono.Cecil.Cil.OpCodes.Beq, look),
            //     radicalById = new Dictionary<string, ScriptableObject>(); radicalLength = entries.Count;
            make, il.Create(Mono.Cecil.Cil.OpCodes.Newobj, of(".ctor", 0)), il.Create(Mono.Cecil.Cil.OpCodes.Stfld, byId),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldfld, entries),
            il.Create(Mono.Cecil.Cil.OpCodes.Callvirt, count), il.Create(Mono.Cecil.Cil.OpCodes.Stfld, length),
            //     for (int at = 0; at < radicalLength; at++) {
            il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_0), il.Create(Mono.Cecil.Cil.OpCodes.Stloc, at), il.Create(Mono.Cecil.Cil.OpCodes.Br, test),
            //         entry = entries[at]; its = entry as IDatabaseSaved; if (its == null || !entry) continue;
            body, il.Create(Mono.Cecil.Cil.OpCodes.Ldfld, entries), il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, at), il.Create(Mono.Cecil.Cil.OpCodes.Callvirt, item),
            il.Create(Mono.Cecil.Cil.OpCodes.Stloc, entry), il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, entry), il.Create(Mono.Cecil.Cil.OpCodes.Isinst, saved),
            il.Create(Mono.Cecil.Cil.OpCodes.Stloc, its), il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, its), il.Create(Mono.Cecil.Cil.OpCodes.Brfalse, step),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, entry), il.Create(Mono.Cecil.Cil.OpCodes.Call, alive), il.Create(Mono.Cecil.Cil.OpCodes.Brfalse, step),
            //         key = its.GetGuid(); if (key == null || radicalById.ContainsKey(key)) continue;  // the first of an id, as the scan
            il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, its), il.Create(Mono.Cecil.Cil.OpCodes.Callvirt, guid), il.Create(Mono.Cecil.Cil.OpCodes.Stloc, key),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, key), il.Create(Mono.Cecil.Cil.OpCodes.Brfalse, step),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldfld, byId), il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, key),
            il.Create(Mono.Cecil.Cil.OpCodes.Callvirt, of("ContainsKey", 1)), il.Create(Mono.Cecil.Cil.OpCodes.Brtrue, step),
            //         radicalById[key] = entry; } }
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldfld, byId), il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, key),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, entry), il.Create(Mono.Cecil.Cil.OpCodes.Callvirt, setItem),
            step, il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_1), il.Create(Mono.Cecil.Cil.OpCodes.Add), il.Create(Mono.Cecil.Cil.OpCodes.Stloc, at),
            test, il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldfld, length), il.Create(Mono.Cecil.Cil.OpCodes.Blt, body),
            // if (!radicalById.TryGetValue(id, out entry) || !entry || ((IDatabaseSaved)entry).GetGuid() != id) return null;
            look, il.Create(Mono.Cecil.Cil.OpCodes.Ldfld, byId), il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_1), il.Create(Mono.Cecil.Cil.OpCodes.Ldloca, entry),
            il.Create(Mono.Cecil.Cil.OpCodes.Callvirt, of("TryGetValue", 2)), il.Create(Mono.Cecil.Cil.OpCodes.Brfalse, none),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, entry), il.Create(Mono.Cecil.Cil.OpCodes.Call, alive), il.Create(Mono.Cecil.Cil.OpCodes.Brfalse, none),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, entry), il.Create(Mono.Cecil.Cil.OpCodes.Castclass, saved), il.Create(Mono.Cecil.Cil.OpCodes.Callvirt, guid),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_1), il.Create(Mono.Cecil.Cil.OpCodes.Call, same), il.Create(Mono.Cecil.Cil.OpCodes.Brfalse, none),
            // return entry;
            il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, entry), il.Create(Mono.Cecil.Cil.OpCodes.Ret), none, il.Create(Mono.Cecil.Cil.OpCodes.Ret) })
            il.Append(i);

        // GetScriptableFromSavableId, after its test for an empty id: var f = RadicalFind(id); if ((object)f != null) return f;
        il = find.Body.GetILProcessor();
        var scan = find.Body.Instructions.First(x => x.OpCode == Mono.Cecil.Cil.OpCodes.Ret).Next;
        var found = new Mono.Cecil.Cil.VariableDefinition(scriptable);
        find.Body.Variables.Add(found);
        InsertAt(find, scan, new[] {
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_1), il.Create(Mono.Cecil.Cil.OpCodes.Call, m),
            il.Create(Mono.Cecil.Cil.OpCodes.Stloc, found), il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, found), il.Create(Mono.Cecil.Cil.OpCodes.Brfalse, scan),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, found), il.Create(Mono.Cecil.Cil.OpCodes.Ret) });
        // GetSavableIdFromScriptable, once it has the id: if ((object)RadicalFind(id) != null) return id;
        il = id.Body.GetILProcessor();
        scan = id.Body.Instructions.First(x => x.OpCode == Mono.Cecil.Cil.OpCodes.Stloc_0).Next;
        InsertAt(id, scan, new[] {
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldloc_0), il.Create(Mono.Cecil.Cil.OpCodes.Call, m),
            il.Create(Mono.Cecil.Cil.OpCodes.Brfalse, scan), il.Create(Mono.Cecil.Cil.OpCodes.Ldloc_0), il.Create(Mono.Cecil.Cil.OpCodes.Ret) });
        log.Add("SAVE ids by dictionary in " + group.FullName);
        return 2;
    }

    // Every text of the game is in memory in all its languages, 13 MiB, and one is shown. The localization library can keep
    // the others in files and read one when it is chosen, which the game leaves off: on, here. Its files are written once,
    // not at every start (the source's version is in their names).
    static int OneLanguage(ModuleDefinition module, List<string> log)
    {
        TypeDefinition source = AssemblyRefs.AllTypes(module.Types).FirstOrDefault(t => t.FullName == "I2.Loc.LanguageSourceData");
        if (source == null) return 0;
        TypeDefinition storage = AssemblyRefs.AllTypes(module.Types).First(t => t.FullName == "I2.Loc.PersistentStorage");
        var allow = source.Methods.First(x => x.Name == "AllowUnloadingLanguages");
        allow.Body.Instructions.Clear();
        allow.Body.Variables.Clear();
        var il = allow.Body.GetILProcessor();
        il.Append(il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_1));
        il.Append(il.Create(Mono.Cecil.Cil.OpCodes.Ret));

        var name = source.Methods.First(x => x.Name == "GetSavedLanguageFileName");
        var underscore = name.Body.Instructions.First(x => x.OpCode == Mono.Cecil.Cil.OpCodes.Ldstr && (string)x.Operand == "_");
        il = name.Body.GetILProcessor();
        il.InsertBefore(underscore, il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0));
        underscore.OpCode = Mono.Cecil.Cil.OpCodes.Ldfld;
        underscore.Operand = source.Fields.First(f => f.Name == "Google_LastUpdatedVersion");

        // Once every language has its file (the marker says so) the engine leaves the texts out of what it reads, so that
        // they never take memory (runtime/assets/managed_fields.cpp), and the language in use comes from its file:
        //   if (HasFile(Temporary, marker, false)) {
        //       for (int i = 0; i < mLanguages.Count; i++)
        //           if (IsCurrentLanguage(i)) {
        //               if (HasFile(Temporary, GetSavedLanguageFileName(i), false)) LoadLanguage(i, true, true, true, true);
        //               else DeleteFile(Temporary, marker, false);  // of other data: written again at the next start
        //           }
        //       return;
        //   }
        //   ... the original: a file for each language, then only the one in use stays ...
        //   if (HasFile(Temporary, GetSavedLanguageFileName(mLanguages.Count - 1), false)) SaveFile(Temporary, marker, "1", false);
        const string marker = "LangSource_ready";
        var save = source.Methods.First(x => x.Name == "SaveLanguages");
        var code = save.Body.Instructions;
        var languages = source.Fields.First(f => f.Name == "mLanguages");
        var count = code.Select(x => x.Operand as MethodReference).First(r => r != null && r.Name == "get_Count"
            && r.DeclaringType.FullName == languages.FieldType.FullName);
        var hasFile = storage.Methods.First(x => x.Name == "HasFile");
        var isCurrent = source.Methods.First(x => x.Name == "IsCurrentLanguage");
        var load = source.Methods.First(x => x.Name == "LoadLanguage" && x.Parameters.Count == 5);
        il = save.Body.GetILProcessor();
        var original = code.Where(x => x.OpCode == Mono.Cecil.Cil.OpCodes.Ret).ElementAt(1).Next;
        var last = code.Last();
        var n = new Mono.Cecil.Cil.VariableDefinition(module.TypeSystem.Int32);
        save.Body.Variables.Add(n);
        var test = il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, n);
        var step = il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, n);
        var body = il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0);
        var gone = il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_2);
        var start = new[] {
            il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_2), il.Create(Mono.Cecil.Cil.OpCodes.Ldstr, marker), il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_0),
            il.Create(Mono.Cecil.Cil.OpCodes.Call, hasFile), il.Create(Mono.Cecil.Cil.OpCodes.Brfalse, original),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_0), il.Create(Mono.Cecil.Cil.OpCodes.Stloc, n), il.Create(Mono.Cecil.Cil.OpCodes.Br, test),
            body, il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, n), il.Create(Mono.Cecil.Cil.OpCodes.Call, isCurrent),
            il.Create(Mono.Cecil.Cil.OpCodes.Brfalse, step),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_2), il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, n),
            il.Create(Mono.Cecil.Cil.OpCodes.Call, name), il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_0), il.Create(Mono.Cecil.Cil.OpCodes.Call, hasFile),
            il.Create(Mono.Cecil.Cil.OpCodes.Brfalse, gone),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldloc, n), il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_1),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_1), il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_1), il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_1),
            il.Create(Mono.Cecil.Cil.OpCodes.Call, load), il.Create(Mono.Cecil.Cil.OpCodes.Br, step),
            gone, il.Create(Mono.Cecil.Cil.OpCodes.Ldstr, marker), il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_0),
            il.Create(Mono.Cecil.Cil.OpCodes.Call, storage.Methods.First(x => x.Name == "DeleteFile")), il.Create(Mono.Cecil.Cil.OpCodes.Pop),
            step, il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_1), il.Create(Mono.Cecil.Cil.OpCodes.Add), il.Create(Mono.Cecil.Cil.OpCodes.Stloc, n),
            test, il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldfld, languages),
            il.Create(Mono.Cecil.Cil.OpCodes.Callvirt, count), il.Create(Mono.Cecil.Cil.OpCodes.Blt, body), il.Create(Mono.Cecil.Cil.OpCodes.Ret) };
        InsertAt(save, original, start);
        last.OpCode = Mono.Cecil.Cil.OpCodes.Nop;
        var end = il.Create(Mono.Cecil.Cil.OpCodes.Ret);
        foreach (var i in new[] {
            il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_2), il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0), il.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldfld, languages), il.Create(Mono.Cecil.Cil.OpCodes.Callvirt, count), il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_1),
            il.Create(Mono.Cecil.Cil.OpCodes.Sub), il.Create(Mono.Cecil.Cil.OpCodes.Call, name), il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_0),
            il.Create(Mono.Cecil.Cil.OpCodes.Call, hasFile), il.Create(Mono.Cecil.Cil.OpCodes.Brfalse, end),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_2), il.Create(Mono.Cecil.Cil.OpCodes.Ldstr, marker), il.Create(Mono.Cecil.Cil.OpCodes.Ldstr, "1"),
            il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_0), il.Create(Mono.Cecil.Cil.OpCodes.Call, storage.Methods.First(x => x.Name == "SaveFile")),
            il.Create(Mono.Cecil.Cil.OpCodes.Pop), end })
            il.Append(i);
        log.Add("LANGUAGE one in memory: " + source.FullName);
        return 3;
    }

    // The menus look for what is under the mouse every frame, through every panel, whether there is a mouse or not:
    // only when Input.mousePresent, false on the Vita (its touch screen goes through ProcessTouchEvents).
    static int MouseWhenPresent(ModuleDefinition module, List<string> log)
    {
        MethodDefinition m = AssemblyRefs.AllTypes(module.Types).Where(t => t.FullName == "Rewired.Integration.UnityUI.RewiredStandaloneInputModule")
            .SelectMany(t => t.Methods).FirstOrDefault(x => x.HasBody && x.Name == "get_isMouseSupported");
        if (m == null) return 0;
        // Some method of the module calls UnityEngine.Input: its reference names the right assembly.
        var input = AssemblyRefs.AllTypes(module.Types).SelectMany(t => t.Methods).Where(x => x.HasBody).SelectMany(x => x.Body.Instructions)
            .Select(i => i.Operand as MethodReference).First(r => r != null && r.DeclaringType.FullName == "UnityEngine.Input").DeclaringType;
        var present = new MethodReference("get_mousePresent", module.TypeSystem.Boolean, input);
        var il = m.Body.GetILProcessor();
        var first = m.Body.Instructions[0];
        il.InsertBefore(first, il.Create(Mono.Cecil.Cil.OpCodes.Call, present));
        il.InsertBefore(first, il.Create(Mono.Cecil.Cil.OpCodes.Brtrue, first));
        il.InsertBefore(first, il.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_0));
        il.InsertBefore(first, il.Create(Mono.Cecil.Cil.OpCodes.Ret));
        log.Add("MOUSE only when present in " + m.FullName);
        return 1;
    }
}
