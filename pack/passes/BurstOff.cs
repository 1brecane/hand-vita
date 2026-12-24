using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;

// Burst's direct calls try a natively compiled version first and run the plain C# one (<name>$BurstManaged) when there
// is no function pointer. There is no Burst compiler here, so the pointer is always null.
static class BurstOff
{
    public static int Run(ModuleDefinition module, List<string> log, List<string> errors)
    {
        int n = 0;
        foreach (TypeDefinition type in AssemblyRefs.AllTypes(module.Types).Where(t => t.Name.EndsWith("$BurstDirectCall", StringComparison.Ordinal)).ToArray())
            foreach (MethodDefinition m in type.Methods.Where(m => m.HasBody && (m.Name == "Constructor" || m.Name == "GetFunctionPointerDiscard" || m.Name == "GetFunctionPointer")))
            {
                string why = PlatformStubs.Stub(m);
                if (why != null) errors.Add("BURST " + m.FullName + ": " + why); else n++;
            }
        log.Add("BURST " + n + " direct call lookups off");
        return n;
    }
}
