using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// CUDLR, the developers' debug console served over HTTP: every method does nothing, constructors only call their base.
static class DebugServerOut
{
    public static int Run(ModuleDefinition module, List<string> log, List<string> errors)
    {
        int n = 0;
        foreach (TypeDefinition type in AssemblyRefs.AllTypes(module.Types).Where(t => t.FullName.StartsWith("CUDLR.") || t.FullName == "ResponseExtension").ToArray())
            foreach (MethodDefinition m in type.Methods.Where(m => m.HasBody))
            {
                if (m.IsConstructor && !m.IsStatic)
                {
                    Instruction up = m.Body.Instructions.FirstOrDefault(i => i.OpCode.Code == Code.Call && ((MethodReference)i.Operand).Name == ".ctor");
                    if (up == null || ((MethodReference)up.Operand).Parameters.Count != 0) continue;   // passes arguments on: left as it is
                    var target = (MethodReference)up.Operand;
                    m.Body = new MethodBody(m);
                    ILProcessor il = m.Body.GetILProcessor();
                    il.Emit(OpCodes.Ldarg_0);
                    il.Emit(OpCodes.Call, target);
                    il.Emit(OpCodes.Ret);
                    n++;
                    continue;
                }
                string why = PlatformStubs.Stub(m);
                if (why != null) errors.Add("CUDLR " + m.FullName + ": " + why); else n++;
            }
        if (n == 0) errors.Add("CUDLR: NO MATCH");
        log.Add("CUDLR stubbed " + n + " methods");
        return n;
    }
}
