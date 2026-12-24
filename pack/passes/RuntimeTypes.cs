using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Sends run-time type lookups to pack/compat/HandTypes.cs: the list of loaded assemblies everywhere, and in
// Addressables the operations and providers it makes from a System.Type.
static class RuntimeTypes
{
    const string Tag = "TYPES ";

    static MethodReference Hand(ModuleDefinition module, string name, TypeReference returns, params TypeReference[] parameters)
    {
        AssemblyNameReference compat = module.AssemblyReferences.FirstOrDefault(r => r.Name == "HandCompat");
        if (compat == null) module.AssemblyReferences.Add(compat = new AssemblyNameReference("HandCompat", new Version(0, 0, 0, 0)));
        var m = new MethodReference(name, returns, new TypeReference("", "HandTypes", module, compat));
        foreach (TypeReference p in parameters) m.Parameters.Add(new ParameterDefinition(p));
        return m;
    }

    static IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> types)
    {
        foreach (TypeDefinition t in types) { yield return t; foreach (TypeDefinition n in All(t.NestedTypes)) yield return n; }
    }

    static int Redirect(MethodDefinition m, Func<MethodReference, bool> match, Func<MethodReference, MethodReference> to)
    {
        int n = 0;
        foreach (Instruction i in m.Body.Instructions)
        {
            var callee = i.Operand as MethodReference;
            if (callee == null || !match(callee)) continue;
            i.OpCode = OpCodes.Call;
            i.Operand = to(callee);
            n++;
        }
        return n;
    }

    public static int Run(ModuleDefinition module, List<string> log, List<string> errors)
    {
        int n = 0;
        foreach (MethodDefinition m in All(module.Types).SelectMany(t => t.Methods).Where(m => m.HasBody))
            n += Redirect(m, c => c.Name == "GetAssemblies" && c.DeclaringType.FullName == "System.AppDomain",
                          c => Hand(module, "Assemblies", c.ReturnType, c.DeclaringType));
        if (n > 0) log.Add(Tag + n + " assembly lists");
        if (module.Assembly.Name.Name == "Unity.ResourceManager") n += Addressables(module, log, errors);
        n += Makers(module, log);
        if (n == 0) errors.Add(Tag + "NO MATCH");
        return n;
    }

    // ResourceManager.CreateOperation<T>(typeof(T), ...) makes a T by type: HandTypes.Maker<T>() before each call says how.
    static int Makers(ModuleDefinition module, List<string> log)
    {
        int n = 0;
        foreach (MethodDefinition m in All(module.Types).SelectMany(t => t.Methods).Where(m => m.HasBody))
            foreach (Instruction i in m.Body.Instructions.ToArray())
            {
                var call = i.Operand as GenericInstanceMethod;
                if (call == null || call.Name != "CreateOperation" || !call.DeclaringType.Name.StartsWith("ResourceManager", StringComparison.Ordinal)
                    || call.GenericArguments[0].Name == "IAsyncOperation") continue;
                MethodReference maker = Hand(module, "Maker", module.TypeSystem.Void);
                maker.GenericParameters.Add(new GenericParameter("T", maker));
                var closed = new GenericInstanceMethod(maker);
                closed.GenericArguments.Add(call.GenericArguments[0]);
                m.Body.GetILProcessor().InsertBefore(i, Instruction.Create(OpCodes.Call, closed));
                n++;
            }
        if (n > 0) log.Add(Tag + n + " operation makers");
        return n;
    }

    static int Addressables(ModuleDefinition module, List<string> log, List<string> errors)
    {
        const string RM = "UnityEngine.ResourceManagement.";
        int made = 0;
        foreach (string name in new[] { "Util.DefaultAllocationStrategy::New", "Util.LRUCacheAllocationStrategy::New", "Util.ObjectInitializationData::CreateInstance", "Util.ObjectInitializationData::GetAsyncInitHandle" })
        {
            string[] at = name.Split(new[] { "::" }, StringSplitOptions.None);
            int here = 0;
            foreach (MethodDefinition m in module.GetType(RM + at[0]).Methods.Where(m => m.Name == at[1] && m.HasBody))
                here += Redirect(m, c => c.Name == "CreateInstance" && c.DeclaringType.FullName == "System.Activator" && !(c is GenericInstanceMethod),
                                 c => Hand(module, "Create", c.ReturnType, c.Parameters.Select(p => p.ParameterType).ToArray()));
            if (here == 0) errors.Add(Tag + name + ": NO MATCH");
            made += here;
        }

        TypeDefinition manager = module.GetType(RM + "ResourceManager"), operation = module.GetType(RM + "AsyncOperations.ProviderOperation`1");
        MethodDefinition untyped = manager.Methods.Single(m => m.Name == "ProvideResource" && !m.HasGenericParameters);
        MethodDefinition typed = manager.Methods.Single(m => m.Name == "ProvideResource" && m.HasGenericParameters);
        MethodDefinition ctor = manager.Methods.Single(m => m.IsConstructor && !m.IsStatic);
        int generics = Redirect(untyped, c => c.Name == "MakeGenericType", c => Hand(module, "OperationFor", c.ReturnType, c.DeclaringType, c.Parameters[0].ParameterType));
        if (generics != 1) errors.Add(Tag + "ProvideResource: " + generics + " MakeGenericType, not 1");
        Register(module, typed, operation, typed.GenericParameters[0]);
        Register(module, ctor, operation, module.TypeSystem.Object);
        Register(module, ctor, operation, module.GetType(RM + "ResourceProviders.IAssetBundleResource"));
        log.Add(Tag + "Addressables: " + made + " objects made by type, operations registered");
        return made + generics + 3;
    }

    // Puts HandTypes.Register<asset, ProviderOperation<asset>>() at the start of a method.
    static void Register(ModuleDefinition module, MethodDefinition at, TypeDefinition operation, TypeReference asset)
    {
        MethodReference register = Hand(module, "Register", module.TypeSystem.Void);
        register.GenericParameters.Add(new GenericParameter("TAsset", register));
        register.GenericParameters.Add(new GenericParameter("TOperation", register));
        var closed = new GenericInstanceType(operation);
        closed.GenericArguments.Add(asset);
        var call = new GenericInstanceMethod(register);
        call.GenericArguments.Add(asset);
        call.GenericArguments.Add(closed);
        at.Body.GetILProcessor().InsertBefore(at.Body.Instructions[0], Instruction.Create(OpCodes.Call, call));
    }
}
