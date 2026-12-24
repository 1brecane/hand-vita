using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;

// Turns every P/Invoke of the module into a managed method that zeroes its out parameters and returns its result
// type's default. HAND's native plugins (FMOD Studio, Steam, Discord, Rewired's Windows input) don't exist on the Vita.
static class NativeStubs
{
    public static int Run(ModuleDefinition module, List<string> log, List<string> errors)
    {
        int n = 0;
        foreach (MethodDefinition m in AssemblyRefs.AllTypes(module.Types).SelectMany(t => t.Methods).ToArray())
        {
            if (!m.IsPInvokeImpl) continue;
            string library = m.PInvokeInfo == null ? "?" : m.PInvokeInfo.Module.Name;
            m.PInvokeInfo = null;      // the setter sets the P/Invoke flag again, so it comes first
            m.IsPInvokeImpl = false;
            m.IsPreserveSig = false;
            m.ImplAttributes = MethodImplAttributes.IL | MethodImplAttributes.Managed;
            foreach (ParameterDefinition p in m.Parameters) p.MarshalInfo = null;
            m.MethodReturnType.MarshalInfo = null;
            m.Body = new Mono.Cecil.Cil.MethodBody(m);
            m.Body.GetILProcessor().Emit(Mono.Cecil.Cil.OpCodes.Ret);
            string why = PlatformStubs.Stub(m);
            if (why != null) { errors.Add("NATIVE " + library + " " + m.FullName + ": " + why); continue; }
            n++;
        }
        module.ModuleReferences.Clear();
        log.Add("NATIVE stubbed " + n + " P/Invokes");
        return n;
    }
}
